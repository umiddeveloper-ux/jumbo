using Jumbo.Shared.Dtos;

namespace Jumbo.Shared;

/// <summary>
/// The sentence of a piece of advice. The server sends a code and numbers; the site and the app both turn them into a sentence with the
/// same rule, from their own resource files (the Advisor_* strings), so the wording is the same everywhere and always in the learner's language.
/// The sentences avoid words that change with a number ("1 word / 2 words"): the number stands after a colon or a plain "days" abbreviation.
/// </summary>
public static class AdvisorTexts
{
    /// <summary>The sentence of <paramref name="advice"/>; <paramref name="get"/> returns the text of a resource key.</summary>
    public static string Format(AdviceDto advice, Func<string, string> get)
    {
        string F(string key, params object[] args) => string.Format(get(key), args);
        var a = advice;
        return a.Code switch
        {
            AdvisorCodes.Welcome => a.SubjectNumber > 0 ? F("Advisor_welcome_topic", a.N, a.SubjectNumber) : F("Advisor_welcome"),
            AdvisorCodes.GoalDone => a.N > 0 ? F("Advisor_goal_done_streak", a.N) : F("Advisor_goal_done"),
            AdvisorCodes.GoalClose => F("Advisor_goal_close", a.N),
            AdvisorCodes.GoalStart => F("Advisor_goal_start", a.N),
            AdvisorCodes.StreakRisk => F("Advisor_streak_risk", a.N),
            AdvisorCodes.Comeback => F("Advisor_comeback", a.N),
            AdvisorCodes.RepeatWords => F("Advisor_repeat_words", string.Join(", ", a.Words)),
            AdvisorCodes.MistakeWords => F("Advisor_mistake_words", string.Join(", ", a.Words)),
            AdvisorCodes.NextTopic => F("Advisor_next_topic", a.N, a.SubjectNumber),
            AdvisorCodes.BookAlmost => F("Advisor_book_almost", a.N, a.N2),
            AdvisorCodes.WeekUp => F("Advisor_week_up", a.N, a.N2),
            AdvisorCodes.WeekDown => F("Advisor_week_down", a.N, a.N2),
            AdvisorCodes.RaiseGoal => F("Advisor_raise_goal", a.N, a.N2),
            AdvisorCodes.LevelTest => F("Advisor_level_test"),
            AdvisorCodes.PlacementBook => F("Advisor_placement_book", a.N, a.N2),
            AdvisorCodes.Praise => F("Advisor_praise", a.N),
            AdvisorCodes.Progress => F("Advisor_progress", a.N, a.N2),
            AdvisorCodes.Streak => F("Advisor_streak", a.N),
            AdvisorCodes.Tip => F($"Advisor_tip_{Math.Clamp(a.N, 1, AdvisorRules.TipCount)}"),
            _ => string.Empty,
        };
    }

    /// <summary>The resource key of the label of a chat button (an intent of <see cref="AdvisorIntents"/>).</summary>
    public static string IntentKey(string intent) => "Advisor_Intent_" + intent;

    /// <summary>The first line of an answer to a question (or of the welcome): what Jumbo says before the advice.</summary>
    public static string? Lead(string intent) => intent switch
    {
        AdvisorIntents.Greeting => "Advisor_Greeting",
        AdvisorIntents.Thanks => "Advisor_Thanks",
        AdvisorIntents.Unknown => "Advisor_Unknown",
        _ => null,
    };
}
