namespace Jumbo.Shared.Dtos;

public class AttemptItem
{
    public int WordId { get; set; }

    /// <summary>One of <see cref="AttemptRules.Games"/>.</summary>
    public string Game { get; set; } = string.Empty;

    public bool Correct { get; set; }
}

public class AttemptsRequest
{
    public List<AttemptItem> Attempts { get; set; } = [];
}
