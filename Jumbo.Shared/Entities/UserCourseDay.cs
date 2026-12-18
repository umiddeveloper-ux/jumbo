namespace Jumbo.Shared.Entities;

// The words a learner practised on one app-time day in ONE course (study language): the weekly leaderboard of a language counts these.
// UserDailyProgress stays the sum of all courses (the daily goal and the streak do not care which language was played).
public class UserCourseDay : IPerCourse
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public DateOnly Date { get; set; }

    // The course (see Languages.Course).
    public int StudyLanguageId { get; set; } = Languages.English;

    public int WordsCount { get; set; }
}
