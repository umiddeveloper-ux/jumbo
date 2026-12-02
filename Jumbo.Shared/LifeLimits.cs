namespace Jumbo.Shared;

/// <summary>
/// The two numbers of lives, in ONE place for the server, the site and the app (they were copied into five files and drifted apart):
/// how many lives a learner has, and for how many hours the game waits when the lives (and the JO points) are gone.
/// </summary>
public static class LifeLimits
{
    /// <summary>The lives of a learner of the free version (silver and gold do not lose any).</summary>
    public const int MaxLives = 3;

    /// <summary>When the lives and the JO points are gone (in a check: only the lives), they come back after this many hours.</summary>
    public const int BlockHours = 24;
}
