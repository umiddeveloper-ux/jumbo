namespace Jumbo.Shared.Entities;

// Another word that is a right answer for a card in the exam with typed answers: the card says "big", "large" is the same ("большой").
// The admin keeps the list (menu "Synonyms"); the text is in the language of the card (the study language), compared without the case.
public class WordSynonym
{
    public int WordSynonymId { get; set; }

    public int WordId { get; set; }

    public string Text { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
