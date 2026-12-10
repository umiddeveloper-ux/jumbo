namespace Jumbo.Shared;

/// <summary>
/// The languages of the Languages table (the numbers are the ones the database gives when the languages are seeded, in this order) and the short codes
/// the clients use. 5 = Uzbek in the NEW alphabet (o‘ → ö, g‘ → ğ, sh → ş, ch → ç): it lives next to the old Uzbek (3) until the old one is removed.
/// </summary>
public static class Languages
{
    public const int English = 1;
    public const int Russian = 2;
    public const int Uzbek = 3;
    public const int Turkish = 4;
    public const int UzbekNew = 5;

    public const string UzbekNewShortName = "uzn";

    /// <summary>Both Uzbek languages (the old and the new alphabet): what is the same for them (the voice, the videos, the numbers).</summary>
    public static bool IsUzbek(int id) => id is Uzbek or UzbekNew;

    /// <summary>The short code of a language (the interface language code of the site and the app).</summary>
    public static string Code(int id) => id switch { Russian => "ru", Uzbek => "uz", Turkish => "tr", UzbekNew => UzbekNewShortName, _ => "en" };

    /// <summary>The name of a language in that language (for a tooltip and a screen reader); empty for an unknown id.</summary>
    public static string Autonym(int id) => id switch { English => "English", Russian => "Русский", Uzbek => "O'zbekcha", UzbekNew => "Özbekça", Turkish => "Türkçe", _ => string.Empty };

    /// <summary>The id of a short code (English when the code is unknown).</summary>
    public static int Id(string? code) => code?.ToLowerInvariant() switch { "ru" => Russian, "uz" => Uzbek, "tr" => Turkish, UzbekNewShortName => UzbekNew, _ => English };

    /// <summary>Texts in the new alphabet are made from the old Uzbek texts: the id of the language whose strings are converted (the old Uzbek), or the same id.</summary>
    public static int TextSource(int id) => id == UzbekNew ? Uzbek : id;

    /// <summary>
    /// The language of a COURSE: what the progress (topics won, books opened, games left half way) is counted by. Every study language has its own progress; both
    /// Uzbek alphabets are one course (a learner who changes the alphabet keeps the progress), so the new alphabet counts as the old Uzbek.
    /// </summary>
    public static int Course(int id) => id == UzbekNew ? Uzbek : id;
}
