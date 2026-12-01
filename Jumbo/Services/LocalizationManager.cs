using System.ComponentModel;
using Jumbo.Resources.Strings;

namespace Jumbo.Services;

/// <summary>
/// Live string lookup for XAML: <c>{u:Tr Key=Home_Continue}</c> binds to the indexer, so a language change
/// (see <see cref="LocalizationService.SetLanguage"/>) refreshes every visible text without reopening pages.
/// The strings come from the same resx files as the typed <see cref="AppResources"/> class (kept in sync with the
/// website's strings by tools/sync-mobile-strings.mjs).
/// </summary>
public sealed class LocalizationManager : INotifyPropertyChanged
{
    public static LocalizationManager Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => Get(key);

    /// <summary>Uzbek in the new alphabet is on: the strings of the Uzbek resx are converted (o‘ → ö, g‘ → ğ, sh → ş, ch → ç) when they are read.</summary>
    public static bool NewAlphabet { get; set; }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Converted = new();

    public static string Get(string key)
    {
        var text = AppResources.ResourceManager.GetString(key, AppResources.Culture) ?? key;
        return NewAlphabet ? Converted.GetOrAdd(text, Jumbo.Shared.UzbekAlphabet.ToNew) : text;
    }

    public static string Format(string key, params object[] args) => string.Format(Get(key), args);

    // The name of a topic for the learner (the books keep one English name; Turkish has its own: for a Turkish interface and for a learner of Turkish).
    public static string Topic(Jumbo.Shared.Entities.Subject s) =>
        Jumbo.Shared.TopicNames.ForLearner(LocalizationService.CurrentCode, UserLanguagePrefs.StudyLangId, s.BookId, s.SequenceNumber, s.SubjectName);

    // An empty property name means "everything changed": MAUI re-reads every [key] indexer binding
    // (naming "Item[]" is not enough on Android, so most captions kept the old language).
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
