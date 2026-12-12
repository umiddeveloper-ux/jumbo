using Jumbo.ApiClient;
using Jumbo.Shared;

namespace JumboWeb.Services;

// What the strip under the top bar shows besides lives and LP: the book the learner is in, the level that follows it, the streak.
public class PlayerStatsService(LpApiClient apiClient)
{
    public int CurrentBook { get; private set; } = 1;

    // The frame of the own avatar: the last "Book N: Completed" award earned (0 = none yet, no frame).
    public int FrameBook { get; private set; }

    public int Streak { get; private set; }

    // Streak freezes the learner has bought and not used yet.
    public int FreezeCount { get; private set; }

    public string Level => LanguageLevels.ForBook(CurrentBook);

    // True once the book has been read from the server (the avatar frame follows the book, so it waits for the real number).
    public bool Loaded { get; private set; }

    // Raised after every refresh: what shows the book (the strip, the frame of the own avatar) draws itself again.
    public event Action? Changed;

    public async Task RefreshAsync()
    {
        try
        {
            CurrentBook = Math.Max(1, await apiClient.GetCurrentBookAsync());
            FrameBook = Math.Max(0, await apiClient.GetFrameBookAsync());
            var daily = await apiClient.GetDailyProgressAsync();
            Streak = daily?.Streak ?? 0;
            FreezeCount = daily?.FreezeCount ?? 0;
            Loaded = true;
        }
        catch
        {
            // decorative: a failed read keeps the last numbers
        }
        Changed?.Invoke();
    }
}
