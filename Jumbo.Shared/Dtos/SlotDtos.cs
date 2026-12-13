namespace Jumbo.Shared.Dtos;

// ── readiness of a pair of languages (study language + translation language) ──────────────────────────────────────────────────────

// A word of a course that is named in a report.
public class SlotRefDto
{
    public int WordId { get; set; }
    public int Number { get; set; }
    public string Word { get; set; } = null!;
    public int Book { get; set; }
    public int Topic { get; set; }
}

public class PairReadinessDto
{
    public int StudyLanguageId { get; set; }
    public string StudyName { get; set; } = null!;
    public int TranslationLanguageId { get; set; }
    public string TranslationName { get; set; } = null!;

    public int Words { get; set; }
    public int Topics { get; set; }

    // Topics where the language has not exactly 15 words ("Book 3, topic 7: 14 words").
    public List<string> WrongTopics { get; set; } = new();
    // Numbers used by two words of the language.
    public int DuplicateNumbers { get; set; }
    // Words that have no translation in the other language (neither a word with the same picture nor a row of the extra translations).
    public int MissingTranslations { get; set; }
    public List<SlotRefDto> MissingSamples { get; set; } = new();
    // Words whose picture is not the picture of the same slot of the base language (they need their own translations).
    public int OwnPictures { get; set; }

    public bool Ready => WrongTopics.Count == 0 && DuplicateNumbers == 0 && MissingTranslations == 0 && Words > 0;
}

// ── the slots of a topic ─────────────────────────────────────────────────────────────────────────────────────────────────────────

public class SlotSubjectDto
{
    public int SubjectId { get; set; }
    public int Book { get; set; }
    public int Sequence { get; set; }
    public string Name { get; set; } = null!;
}

public class SlotLanguageDto
{
    public int LanguageId { get; set; }
    public string Name { get; set; } = null!;
    public string ShortName { get; set; } = null!;
}

// How a word is told in another language.
public class SlotTranslationDto
{
    public int LanguageId { get; set; }
    // "word": the other language has a word with the same picture (edit that word); "extra": a row of the extra translations; "missing": nothing yet
    public string Kind { get; set; } = "missing";
    public string? Text { get; set; }
    public string? Example { get; set; }
}

public class SlotCellDto
{
    public int LanguageId { get; set; }
    public int WordId { get; set; }
    public string Word { get; set; } = null!;
    public string? Example { get; set; }
    public int SvgImageId { get; set; }
    public string? ImageUrl { get; set; }
    // The picture is not the one the base language has in this slot.
    public bool OwnPicture { get; set; }
    public List<SlotTranslationDto> Translations { get; set; } = new();
    public bool HasMissing => Translations.Any(t => t.Kind == "missing");
}

public class SlotDto
{
    public int Number { get; set; }
    public List<SlotCellDto> Cells { get; set; } = new();
}

public class SlotTopicDto
{
    public SlotSubjectDto Subject { get; set; } = new();
    public List<SlotLanguageDto> Languages { get; set; } = new();
    public List<SlotDto> Slots { get; set; } = new();
}

public class EditSlotWordRequest
{
    public string WordName { get; set; } = null!;
    public string? Example { get; set; }
    // A picture that already exists (the word then has the picture of another word); null keeps the picture.
    public int? SvgImageId { get; set; }
}

public class SetExtraTranslationRequest
{
    public int SvgImageId { get; set; }
    public int LanguageId { get; set; }
    // Empty removes the row.
    public string? WordName { get; set; }
    public string? Example { get; set; }
}
