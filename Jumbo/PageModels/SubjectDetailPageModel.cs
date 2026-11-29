using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Maui.Views;
using CommunityToolkit.Mvvm.Input;
using Jumbo.ApiClient;
using System.Collections.ObjectModel;

namespace Jumbo.PageModels;

[QueryProperty(nameof(SubjectId), "subjectId")]
public partial class SubjectDetailPageModel : ObservableObject
{
    private readonly LpApiClient _apiClient;
    private readonly ModalErrorHandler _errorHandler;
    private readonly Jumbo.Services.GameProgressService _gameProgress;
    private List<Jumbo.Shared.Dtos.GameProgressSummaryDto> _left = [];        // the games of this topic that were left half way
    private bool _isNavigatedTo;
    private bool _dataLoaded;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private int _subjectId;

    [ObservableProperty]
    private string _subjectName = string.Empty;

    // The number of the topic in the three-part ring (one part per won game), as on the website's topic page.
    [ObservableProperty]
    private int _topicNumber;

    [ObservableProperty]
    private int _parts;

    // The video of the topic (a file on our server); a topic that has none shows no player.
    [ObservableProperty]
    private bool _hasVideo;

    [ObservableProperty]
    private MediaSource? _videoSource;

    private static readonly HttpClient Probe = new() { Timeout = TimeSpan.FromSeconds(8) };

    [ObservableProperty]
    private ObservableCollection<LessonItemViewModel> _lessons = [];

    // the accessibility name of the icon with the words of the topic
    public string WordsTitle => LocalizationManager.Get("Game_WordsTitle");

    public SubjectDetailPageModel(LpApiClient apiClient, ModalErrorHandler errorHandler, Jumbo.Services.GameProgressService gameProgress)
    {
        _apiClient = apiClient;
        _gameProgress = gameProgress;
        _errorHandler = errorHandler;
    }

    private async Task LoadSubjectDetailsAsync()
    {
        try
        {
            // The progress the learner had here last time is shown at once; the network only brings the news (a page opened for the second
            // time does not make a child wait). The topic comes from the cache of the client.
            bool seenBefore;
            Shared.Entities.UserSubjectProgress? last;
            lock (LastProgress) seenBefore = LastProgress.TryGetValue(ProgressKey, out last);
            IsBusy = Lessons.Count == 0 && !seenBefore;

            var subjectTask = _apiClient.GetSubjectByIdAsync(SubjectId);
            var progressTask = _apiClient.GetUserSubjectProgressAsync(SubjectId);        // at the same time
            var leftTask = _gameProgress.UnfinishedAsync();
            var subject = await subjectTask;
            if (subject != null)
            {
                SubjectName = LocalizationManager.Topic(subject);
                TopicNumber = subject.SequenceNumber;
                _ = PrepareVideoAsync(subject.BookId, subject.SequenceNumber);     // does not hold the page back
            }
            if (seenBefore) { ShowLessons(last); IsBusy = false; }

            if (subject != null && await RedirectIfLockedAsync(subject)) return;

            var progress = await progressTask;
            lock (LastProgress) LastProgress[ProgressKey] = progress;
            _left = (await leftTask).Where(u => u.SubjectId == SubjectId).ToList();
            ShowLessons(progress);
        }
        catch (Exception ex)
        {
            _errorHandler.HandleError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // what each learner (the key has the login token) had in each topic the last time: shown at once when the topic is opened again
    private static readonly Dictionary<string, Shared.Entities.UserSubjectProgress?> LastProgress = new();
    private string ProgressKey => (UserSession.AccessToken ?? string.Empty) + ":" + SubjectId;

    private void ShowLessons(Shared.Entities.UserSubjectProgress? progress)
    {
        Parts = progress?.PartsDone ?? 0;
        Lessons = new ObservableCollection<LessonItemViewModel>(
        [
            new() { Type = "FindMe",       Name = LocalizationManager.Get("Game_FindMeTitle"), Desc = LocalizationManager.Get("Game_FindMeDesc"), SvgIcon = "lesson_findme.png", IsPassed = progress?.FindMeWon  ?? false, Left = LeftOf("findme") },
            new() { Type = "ListenAndFind",Name = LocalizationManager.Get("Game_ListenTitle"), Desc = LocalizationManager.Get("Game_ListenDesc"), SvgIcon = "lesson_listen.png", IsPassed = progress?.ListenWon   ?? false, Left = LeftOf("listen") },
            new() { Type = "Phrase",       Name = LocalizationManager.Get("Game_PhraseTitle"), Desc = LocalizationManager.Get("Game_PhraseDesc"), SvgIcon = "lesson_phrase.png", IsPassed = progress?.PhraseWon   ?? false, Left = LeftOf("phrase") }
        ]);
    }

    // "4/15" when this game was left half way (the chip on the tile), else empty
    private string LeftOf(string game) => _left.FirstOrDefault(u => u.Game == game) is { } l ? $"{l.Done}/{l.Total}" : string.Empty;

    // A topic opens only after the topic before it is passed: otherwise the learner is told so and sent back (or to the topic to pass).
    private async Task<bool> RedirectIfLockedAsync(Shared.Entities.Subject subject)
    {
        try
        {
            var progress = (await _apiClient.GetUserSubjectProgressAsync()).ToDictionary(p => p.SubjectId);
            bool Done(Shared.Entities.Subject t) => progress.TryGetValue(t.SubjectId, out var p) && p.PartsDone >= Shared.Entities.UserSubjectProgress.Parts;
            var book = (await _apiClient.GetSubjectsByBookAsync(subject.BookId)).OrderBy(t => t.SequenceNumber).ToList();
            var cur = book.FirstOrDefault(t => !Done(t));
            if (cur is null || Done(subject)) return false;
            if (book.FindIndex(t => t.SubjectId == subject.SubjectId) <= book.FindIndex(t => t.SubjectId == cur.SubjectId)) return false;

            IsBusy = false;
            bool go = await Shell.Current.DisplayAlertAsync(
                "🔒 " + LocalizationManager.Get("Topic_LockedTitle"),
                LocalizationManager.Format("Topic_LockedText", LocalizationManager.Topic(cur)),
                LocalizationManager.Get("Topic_Go"),
                LocalizationManager.Get("Topic_Understood"));
            await Shell.Current.GoToAsync("..");
            if (go) await Shell.Current.GoToAsync($"SubjectDetailPage?subjectId={cur.SubjectId}");
            return true;
        }
        catch (Exception) { return false; }      // the check is a guard: never break the page
    }

    // The file is /videos/{lang}/book-NN/MM.mp4 on the server: the player is shown only if the file is there.
    private static readonly Dictionary<string, bool> VideoKnown = new();

    private async Task PrepareVideoAsync(int bookId, int sequence)
    {
        // /videos/{language the learner studies}/book-NN/MM.mp4
        var url = ApiConfig.VideoBaseUrl.TrimEnd('/') + Jumbo.Shared.TopicVideoPaths.Url(Jumbo.Shared.TopicVideoPaths.LanguageCode(UserLanguagePrefs.StudyLangId), bookId, sequence);
        bool known;
        lock (VideoKnown) known = VideoKnown.TryGetValue(url, out var has) && has;
        if (known)
        {
            if (!HasVideo) { VideoSource = MediaSource.FromUri(url); HasVideo = true; }      // the same page again: the player stays as it is
            return;
        }
        lock (VideoKnown) if (VideoKnown.ContainsKey(url)) { HasVideo = false; VideoSource = null; return; }      // asked before: no video

        HasVideo = false;
        VideoSource = null;
        try
        {
            using var head = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await Probe.SendAsync(head, HttpCompletionOption.ResponseHeadersRead);
            bool ok = response.IsSuccessStatusCode;
            lock (VideoKnown) VideoKnown[url] = ok;
            if (!ok) return;
            VideoSource = MediaSource.FromUri(url);
            HasVideo = true;
        }
        catch { /* no network: no player now, asked again next time */ }
    }

    // The words of the topic are not a game to pass: a reference one tap away (the icon in the top right corner).
    [RelayCommand]
    private async Task OpenWords() => await Shell.Current.GoToAsync($"SubjectWordsPage?subjectId={SubjectId}");

    [RelayCommand]
    private async Task OpenLesson(LessonItemViewModel lesson)
    {
        if (lesson == null) return;

        string route = lesson.Type switch
        {
            "Words"        => "SubjectWordsPage",
            "FindMe"       => "FindMeGamePage",
            "Sequence"     => "SequenceGamePage",
            "ListenAndFind"=> "ListenGamePage",
            "Steps"        => "StepsGamePage",
            "Phrase"       => "PhraseGamePage",
            _              => string.Empty
        };

        if (!string.IsNullOrEmpty(route))
            await Shell.Current.GoToAsync($"{route}?subjectId={SubjectId}");
    }

    partial void OnSubjectIdChanged(int value)
    {
        if (value > 0)
            _dataLoaded = false;
    }

    [RelayCommand]
    private void NavigatedTo() => _isNavigatedTo = true;

    [RelayCommand]
    private void NavigatedFrom() => _isNavigatedTo = false;

    [RelayCommand]
    private async Task Appearing()
    {
        if (!_dataLoaded)
            _dataLoaded = true;
        await LoadSubjectDetailsAsync();
    }
}

public partial class LessonItemViewModel : ObservableObject
{
    public string Type { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Desc { get; set; } = string.Empty;
    public string SvgIcon { get; set; } = string.Empty;

    // The JO a won game gives (the shared table: the same numbers the server gives): the chip in the top right corner of the tile.
    public int Reward => Jumbo.Shared.GameRewards.Of(Type);
    public string RewardText => "+" + Reward;
    public string RewardDescription => LocalizationManager.Format("GR_WinReward", Reward);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLeft))]
    private bool _isPassed;

    // a game left half way: where the learner stopped (the game offers to continue); a passed game shows its check mark instead
    public string Left { get; set; } = string.Empty;
    public bool ShowLeft => !IsPassed && Left.Length > 0;
    public string LeftDescription => LocalizationManager.Format("GP_Badge", Left.Split('/')[0], Left.Contains('/') ? Left.Split('/')[1] : string.Empty);
}
