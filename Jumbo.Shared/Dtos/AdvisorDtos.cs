namespace Jumbo.Shared.Dtos;

// The adviser of the Gold version. The server decides WHAT to say (a code and a few numbers); the texts are written in the four languages by the
// clients (the Advisor_* strings), so the words always match the language of the app.
public class AdviceDto
{
    /// <summary>One of <see cref="AdvisorCodes"/>.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>The numbers of the sentence (the code says which is which, see <see cref="AdvisorCodes"/>).</summary>
    public int N { get; set; }
    public int N2 { get; set; }

    /// <summary>The words of the study language the advice is about (repeat_words).</summary>
    public List<string> Words { get; set; } = [];

    /// <summary>The topic the advice sends the learner to (next_topic): its number in the book and its id.</summary>
    public int SubjectNumber { get; set; }
    public int SubjectId { get; set; }
}

public class AdvisorAdviceDto
{
    /// <summary>The most useful advice first (at most three).</summary>
    public List<AdviceDto> Items { get; set; } = [];
}

public class AdvisorAskRequest
{
    /// <summary>What the learner typed (at most <see cref="AdvisorCodes.MaxQuestionLength"/> characters).</summary>
    public string Text { get; set; } = string.Empty;
}

public class AdvisorAnswerDto
{
    /// <summary>The intent the question was understood as (one of <see cref="AdvisorIntents"/>), or "unknown".</summary>
    public string Intent { get; set; } = AdvisorIntents.Unknown;

    public List<AdviceDto> Items { get; set; } = [];

    /// <summary>The questions that can be asked next (intents), shown as buttons.</summary>
    public List<string> Suggestions { get; set; } = [];
}

/// <summary>What the learner can ask. The same names are the buttons of the chat.</summary>
public static class AdvisorIntents
{
    public const string Unknown = "unknown";
    public const string Greeting = "greeting";
    public const string Thanks = "thanks";
    public const string Plan = "plan";              // what to do today
    public const string Repeat = "repeat";          // what to repeat
    public const string Progress = "progress";      // how am I doing
    public const string Streak = "streak";          // the streak of days
    public const string Next = "next";              // the next topic
    public const string Tips = "tips";              // how to learn better

    /// <summary>The buttons shown when the question was not understood and at the start of the chat.</summary>
    public static readonly string[] Buttons = [Plan, Repeat, Progress, Next, Tips];

    public static readonly string[] All = [Greeting, Thanks, Plan, Repeat, Progress, Streak, Next, Tips];
}

/// <summary>The codes of the advice. The comment says what N, N2 and the other fields mean in each.</summary>
public static class AdvisorCodes
{
    public const int MaxQuestionLength = 200;

    public const string Welcome = "welcome";            // nothing learned yet: start with the first topic (SubjectNumber/SubjectId when known)
    public const string GoalDone = "goal_done";         // today's goal is met: N = the streak
    public const string GoalClose = "goal_close";       // N = words left for the goal today
    public const string GoalStart = "goal_start";       // nothing learned today yet: N = the goal
    public const string StreakRisk = "streak_risk";     // the streak (N days) ends today when nothing is learned
    public const string Comeback = "comeback";          // away for N days
    public const string RepeatWords = "repeat_words";   // Words = the words practised least, N = how many
    public const string MistakeWords = "mistake_words"; // Words = the words the learner got wrong most often lately, N = how many
    public const string NextTopic = "next_topic";       // N = the book, SubjectNumber / SubjectId = the topic
    public const string BookAlmost = "book_almost";     // N = percent of the book done, N2 = the book
    public const string WeekUp = "week_up";             // N = words this week, N2 = words the week before
    public const string WeekDown = "week_down";         // the same
    public const string RaiseGoal = "raise_goal";       // the goal was met on N of the last 7 days: N2 = the bigger goal to try
    public const string LevelTest = "level_test";       // the level test was never taken
    public const string PlacementBook = "placement_book"; // the level test says book N, the learner is in book N2 (a lower one)
    public const string Praise = "praise";              // nothing to fix: N = learned words
    public const string Progress = "progress";          // N = learned words, N2 = percent of the course
    public const string Streak = "streak";              // N = days in a row, N2 = freezes the learner has
    public const string Tip = "tip";                    // N = 1..4, a general tip on how to learn (picked by the day)
}
