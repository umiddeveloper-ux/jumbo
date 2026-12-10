namespace Jumbo.Shared.Entities;

// A book the learner opened by passing the 3-step check over the previous book. Book 1 is always open, and so is any book the
// learner has already played in (or a lower one): those need no row.
public class UserBookUnlock : IPerCourse
{
    public int UserBookUnlockId { get; set; }

    public int UserId { get; set; }

    public int BookNumber { get; set; }

    // The course the book was opened in (see Languages.Course): a book opened in English stays closed in Russian.
    public int StudyLanguageId { get; set; } = Languages.English;

    public DateTime UnlockedAt { get; set; } = DateTime.UtcNow;
}
