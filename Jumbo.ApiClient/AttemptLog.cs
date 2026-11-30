using Jumbo.Shared;
using Jumbo.Shared.Dtos;

namespace Jumbo.ApiClient;

/// <summary>
/// The answer log of the games, on the side of a client (site or app): the games say "this word, this game, right or wrong" and the answers go to
/// the server in small batches (every few seconds, or at once when many have gathered), so a game never waits for the network and never fails
/// because of it. A game can also call <see cref="FlushAsync"/> when it ends. Everything here is silent: a lost answer costs nothing.
/// </summary>
public sealed class AttemptLog(LpApiClient api) : IDisposable
{
    private const int FlushAt = 15;
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(5);

    private readonly object _gate = new();
    private readonly List<AttemptItem> _buffer = [];
    private Timer? _timer;

    public void Record(int wordId, string game, bool correct)
    {
        if (wordId <= 0 || !AttemptRules.IsGame(game)) return;
        var flushNow = false;
        lock (_gate)
        {
            _buffer.Add(new AttemptItem { WordId = wordId, Game = game, Correct = correct });
            if (_buffer.Count >= FlushAt) flushNow = true;
            else _timer ??= new Timer(_ => _ = FlushAsync(), null, Delay, Timeout.InfiniteTimeSpan);
        }
        if (flushNow) _ = FlushAsync();
    }

    public async Task FlushAsync()
    {
        List<AttemptItem> batch;
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
            if (_buffer.Count == 0) return;
            batch = [.. _buffer];
            _buffer.Clear();
        }
        try { await api.LogAttemptsAsync(batch); } catch (Exception) { }
    }

    public void Dispose() => _ = FlushAsync();
}
