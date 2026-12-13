namespace Jumbo.Shared;

/// <summary>
/// The window that explains the JO (Jumbo olmoslari) the first time a learner enters a game: how many JO each game gives, and what they are for.
/// The numbers are the table of <see cref="GameRewards"/> (the same as the server gives and the game tiles show); the games are listed here, in the order of the
/// window, with the resource key of their title.
/// </summary>
public static class JoIntro
{
    public static readonly IReadOnlyList<(string TitleKey, string GameType)> Games =
    [
        ("Game_FindMeTitle", GameRewards.FindMe),
        ("Game_ListenTitle", GameRewards.ListenAndFind),
        ("Game_PhraseTitle", GameRewards.Phrase),
    ];     // the games of the topics only: the two games of the Games page (Sequence, Steps) show their JO on their own cards

    private static readonly string[] GameKeys =
        [GameProgressRules.FindMe, GameProgressRules.Listen, GameProgressRules.Phrase, GameProgressRules.Sequence, GameProgressRules.Steps];

    /// <summary>True for the address of a game of the site (little-polyglot/games/{game}/{topic}); the path is relative to the base of the site.</summary>
    public static bool IsGamePath(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)) return false;
        var cut = relativePath.IndexOfAny(['?', '#']);
        if (cut >= 0) relativePath = relativePath[..cut];
        var parts = relativePath.Trim('/').ToLowerInvariant().Split('/');
        return parts.Length >= 3 && parts[0] == "little-polyglot" && parts[1] == "games" && GameKeys.Contains(parts[2]);
    }
}
