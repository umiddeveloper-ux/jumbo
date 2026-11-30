using Jumbo.Shared.Dtos;

namespace Jumbo.Shared;

/// <summary>The limits of the answer log (api/progress/attempts). The clients send answers in small batches; the server keeps them for a while.</summary>
public static class AttemptRules
{
    public const int MaxPerRequest = 100;
    public const int MaxPerDay = 3000;
    public const int KeepDays = 120;

    /// <summary>The names of the games, the same as in the call that records a won game.</summary>
    public static readonly IReadOnlyList<string> Games = ["FindMe", "ListenAndFind", "Phrase", "Sequence", "Steps"];

    public static bool IsGame(string? game) => game is not null && Games.Contains(game);
}
