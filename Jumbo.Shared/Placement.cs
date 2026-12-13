namespace Jumbo.Shared;

// The level test ("CEFR"): see Cefr.cs for the test and how a score becomes a stage. This file keeps what a stage is called.

// What the learner is told at the end. Stage: starter | a1 | a1plus | a2 | a2plus | b1 | b1plus | b2 | b2plus (the texts of the page are by stage).
public record PlacementResult(string Stage, string Level, int RecommendedBook);

public static class PlacementScoring
{
    // A short label of a stage that needs no translation: Pre-A1, A1, A1+, A2, A2+ ... B2+ (what a teacher sees next to a pupil).
    public static string Label(string? stage) => stage switch
    {
        "starter" => "Pre-A1",
        "a1" => "A1", "a1plus" => "A1+", "a2" => "A2", "a2plus" => "A2+",
        "b1" => "B1", "b1plus" => "B1+", "b2" => "B2", "b2plus" => "B2+",
        _ => string.Empty
    };
}
