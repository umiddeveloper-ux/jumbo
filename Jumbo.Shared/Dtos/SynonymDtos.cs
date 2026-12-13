namespace Jumbo.Shared.Dtos;

public class SynonymItemDto
{
    public int Id { get; set; }
    public string Text { get; set; } = null!;
}

// A card of the vocabulary with the synonyms that are accepted for it.
public class SynonymWordDto
{
    public int WordId { get; set; }
    public string Word { get; set; } = null!;
    public string? Translation { get; set; }
    public int Book { get; set; }
    public List<SynonymItemDto> Synonyms { get; set; } = new();
}

public class SynonymListDto
{
    public List<SynonymWordDto> Words { get; set; } = new();

    // More cards match than were returned (narrow the search).
    public bool HasMore { get; set; }

    // In the whole vocabulary of the language: how many cards have synonyms and how many synonyms there are.
    public int WordsWithSynonyms { get; set; }
    public int TotalSynonyms { get; set; }
}

public class AddSynonymRequest
{
    public int WordId { get; set; }
    public string Text { get; set; } = null!;
}

// What loading the prepared list did.
public class SynonymImportResultDto
{
    public int Added { get; set; }
    public int AlreadyThere { get; set; }
    public int WordsNotFound { get; set; }
}
