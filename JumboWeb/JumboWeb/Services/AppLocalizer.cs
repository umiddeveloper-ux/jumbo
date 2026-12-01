using System.Globalization;
using Microsoft.Extensions.Localization;

namespace JumboWeb.Services;

/// <summary>
/// Per-user localizer. Reads strings from AppResources.*.resx
/// based on the current user's AppLangId (1=en, 2=ru, 3=uz).
/// Register as Scoped so it shares the same UserPreferencesService instance.
/// </summary>
public class AppLocalizer
{
    // the converted texts (the strings are a few thousand and never change while the site runs)
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> NewAlphabet = new();

    private readonly IStringLocalizer<AppResources> _loc;
    private readonly UserPreferencesService _prefs;

    public AppLocalizer(IStringLocalizer<AppResources> loc, UserPreferencesService prefs)
    {
        _loc = loc;
        _prefs = prefs;
    }

    public string this[string key]
    {
        get
        {
            var newAlphabet = _prefs.AppLangId == Jumbo.Shared.Languages.UzbekNew;      // Uzbek in the new alphabet: the strings of the Uzbek resx, converted by the table
            var langCode = _prefs.AppLangId switch { 2 => "ru", 3 or 5 => "uz", 4 => "tr", _ => "en" };
            var saved = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(langCode);
                var result = _loc[key];
                if (result.ResourceNotFound) return key;
                return newAlphabet ? NewAlphabet.GetOrAdd(result.Value, Jumbo.Shared.UzbekAlphabet.ToNew) : result.Value;
            }
            finally
            {
                CultureInfo.CurrentUICulture = saved;
            }
        }
    }

    public string Format(string key, params object[] args) => string.Format(this[key], args);

    // The name of a topic for the user (the books keep one English name; Turkish has its own: for a Turkish interface and for a learner of Turkish).
    public string Topic(Jumbo.Shared.Entities.Subject s) => Jumbo.Shared.TopicNames.ForLearner(_prefs.AppLangId, _prefs.StudyLangId, s.BookId, s.SequenceNumber, s.SubjectName);
}
