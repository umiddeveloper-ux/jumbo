namespace Jumbo.Shared.Entities;

// One answer of a learner to a word in a game: right or wrong, and when. It is the memory of the adviser (the words a learner makes
// mistakes in, later a model of what will be forgotten). The word is NOT a foreign key on purpose: a reload of a book deletes and
// recreates its words, and the log must never block that (the adviser simply ignores rows of words that are gone). Rows go with the
// learner (account deletion) and are kept for Jumbo.Shared.AttemptRules.KeepDays days.
public class WordAttempt
{
    public long WordAttemptId { get; set; }

    public int UserId { get; set; }

    public int WordId { get; set; }

    // FindMe | ListenAndFind | Phrase | Sequence | Steps (the names of Jumbo.Shared.AttemptRules.Games)
    public string Game { get; set; } = string.Empty;

    public bool Correct { get; set; }

    public DateTime At { get; set; }
}
