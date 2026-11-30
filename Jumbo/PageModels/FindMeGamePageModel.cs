using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jumbo.ApiClient;
using Jumbo.Services;
using Jumbo.Utilities;
using System.Collections.ObjectModel;

namespace Jumbo.PageModels;

[QueryProperty(nameof(SubjectId), "subjectId")]
[QueryProperty(nameof(GateBook), "gate")]
public partial class FindMeGamePageModel : ObservableObject
{
    private static readonly int LpReward = Jumbo.Shared.GameRewards.Of("FindMe");

    private readonly LpApiClient _apiClient;
    private readonly ModalErrorHandler _errorHandler;
    private readonly BookGateService _gate;
    private readonly GameProgressService _progress;

    public LivesService LivesService { get; }

    /// <summary>Jumbo the coach: cheers right answers, comforts after wrong ones (bind to a TigerCoach).</summary>
    public GameCoach Coach { get; } = new();

    public string RewardText => GateBook > 0 ? string.Empty : LocalizationManager.Format("Common_LpEarned", LpReward);

    // Only SlotCount cards are on the screen: a found word is replaced by the next one until all the words of the topic have come,
    // and the last cards turn into ticks one by one (same game as on a phone's website).
    private const int SlotCount = 6;

    private List<GameCardViewModel> _wordSequence = [];     // all the words of this round
    private Queue<GameCardViewModel> _unseen = new();       // words that have not come on the screen yet
    private GameCardViewModel? _target;
    private int _foundCount;
    private List<int> _allWordIds = [];                     // all the words of the game, also the found ones (they are put in the learner's words at the win)
    private int _totalWords;
    private int _currentWordIndex = -1;
    private int _currentUserId;

    [ObservableProperty] private int _subjectId;
    // The width of a card (the page sets it from its own width: three cards in a row).
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(LabelWidth))] private double _cardWidth = 110;
    public double LabelWidth => Math.Max(40, CardWidth - 12);
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(BannerText))] private string _currentWord = string.Empty;

    // The banner next to Jumbo: the word to find, or (for a moment) what Jumbo says about the answer.
    public string BannerText => Coach.HasText ? Coach.Text : CurrentWord;

    [ObservableProperty] private bool _isGameOver;
    [ObservableProperty] private bool _isGameWon;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _hasNoData;

    public ObservableCollection<GameCardViewModel> Cards { get; } = [];

    /// <summary>Where the card that matches the word stands in the list (the spotlight hint lights only that card), or -1.</summary>
    public int HintIndex => _target is null ? -1 : Cards.IndexOf(_target);

    // No lives and no LP: the 5-hour block (the lock panel with the clock). In the check that opens a book only the lives count.
    public bool IsLocked => LivesService.IsBlocked || (GateBook > 0 && LivesService.Lives <= 0);
    private bool _wasLocked;
    private void OnLivesChanged()
    {
        OnPropertyChanged(nameof(IsLocked));
        if (IsLocked) _wasLocked = true;
        else if (_wasLocked) { _wasLocked = false; _ = LoadGameAsync(); }     // the block is over: the game starts
    }

    // A mistake costs a life; in the check only the lives count, and without them the check is failed (its steps start again).
    private async Task<bool> HitAsync()
    {
        var ok = await LivesService.TakeDamageAsync(livesOnly: GateBook > 0);
        if (!ok && GateBook > 0) _gate.Reset(GateBook);
        return ok;
    }

    // the answers of the game go to the answer log (the memory of the adviser), in batches
    private readonly Jumbo.ApiClient.AttemptLog _attempts;

    public FindMeGamePageModel(
        LpApiClient apiClient,
        LivesService livesService,
        ModalErrorHandler errorHandler,
        BookGateService gate,
        GameProgressService progress,
        Jumbo.ApiClient.AttemptLog attempts)
    {
        _apiClient = apiClient;
        _attempts = attempts;
        _progress = progress;
        LivesService = livesService;
        Coach.PropertyChanged += (_, _) => OnPropertyChanged(nameof(BannerText));      // the banner shows the coach's phrase for a moment
        _errorHandler = errorHandler;
        LivesService.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(LivesService.Lives) or nameof(LivesService.LpPoints)) MainThread.BeginInvokeOnMainThread(OnLivesChanged);
        };
        _gate = gate;
    }

    // >0: played as a step of the check that opens this book (see BookGateService)
    [ObservableProperty] private int _gateBook;

    partial void OnGateBookChanged(int value)
    {
        OnPropertyChanged(nameof(IsLocked));
        if (value > 0) _ = LoadGameAsync();
    }


    partial void OnSubjectIdChanged(int value)
    {
        if (value > 0)
            _ = LoadGameAsync();
    }

    private async Task LoadGameAsync()
    {
        try
        {
            IsBusy = true;
            IsGameOver = false;
            IsGameWon = false;
            IsPlaying = false;
            HasNoData = false;
            Coach.Reset();
            Cards.Clear();
            _wordSequence.Clear();
            _unseen.Clear();
            _target = null;
            _foundCount = 0;
            _currentWordIndex = -1;
            CurrentWord = string.Empty;

            await LivesService.CheckRegenAsync();
            if (IsLocked)
            {
                IsBusy = false;
                return;
            }

            var userWordsTask = _apiClient.GetUserWordsAsync();        // asked at the same time as the learner

            var user = await _apiClient.GetCurrentUserAsync();
            _currentUserId = user?.UserId ?? 0;

            int studyLangId = UserLanguagePrefs.StudyLangId;
            int transLangId = UserLanguagePrefs.TransLangId;

            var allSubjectWords = GateBook > 0
                ? await _apiClient.GetWordsByBookAsync(GateBook - 1, studyLangId, 40)   // the check: words of ALL topics of the previous book
                : await _apiClient.GetAllWordsBySubjectAndLanguageAsync(SubjectId, studyLangId);
            if (allSubjectWords.Count == 0)
            {
                HasNoData = true;
                return;
            }

            // A game the learner left half way (not in the check that opens a book): "Continue" / "Start over".
            if (GateBook == 0 && await TryResumeAsync(allSubjectWords, studyLangId, transLangId)) return;

            var userWords = await userWordsTask;
            var repLookup = userWords.ToDictionary(uw => uw.WordId, uw => uw.RepeatingCount);
            var enWords = allSubjectWords
                .OrderBy(_ => Random.Shared.Next())
                .OrderBy(w => repLookup.TryGetValue(w.WordId, out var cnt) ? cnt : 0)
                .Take(15)
                .ToList();

            await _apiClient.PrefetchWordsAsync(enWords, transLangId);        // all pictures and translations at once
            var cards = new List<GameCardViewModel>();
            foreach (var enWord in enWords) cards.Add(await BuildCardAsync(enWord, transLangId));

            _allWordIds = cards.Select(c => c.WordId).ToList();
            _totalWords = cards.Count;
            _wordSequence = cards.OrderBy(_ => Random.Shared.Next()).ToList();
            foreach (var card in _wordSequence.Take(SlotCount))
                Cards.Add(card);
            _unseen = new Queue<GameCardViewModel>(_wordSequence.Skip(SlotCount));
            PickTarget();
            IsPlaying = true;
#if DEBUG
            // Screenshots: JUMBO_OVERLAY=win|lose shows that end-of-game panel straight away.
            switch (Environment.GetEnvironmentVariable("JUMBO_OVERLAY"))
            {
                case "win": IsGameWon = true; IsPlaying = false; Coach.Cheer(); break;
                case "lose": IsGameOver = true; IsPlaying = false; break;
                case "coach-ok": Coach.Cheer(); break;
                case "coach-no": Coach.Oops(); break;
            }
#endif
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

    private async Task<GameCardViewModel> BuildCardAsync(Jumbo.Shared.Entities.Word enWord, int transLangId)
    {
        var ruWord = await _apiClient.GetWordBySvgAndLanguageAsync(enWord.SvgImageId, transLangId);
        var rawSvg = await _apiClient.GetPictureSourceAsync(enWord.SvgImageId);
        return new GameCardViewModel
        {
            WordId = enWord.WordId,
            SvgImageId = enWord.SvgImageId,
            EnglishWord = enWord.WordName,
            TranslationWord = ruWord?.WordName ?? enWord.WordName,
            SvgHtml = SvgHtmlWrapper.Wrap(rawSvg),
            Number = enWord.WordNumber,
            Level = enWord.Level ?? string.Empty
        };
    }

    // The saved game of this topic, if there is one that still fits: offered ("Continue" / "Start over"). true = the game was resumed.
    // The words must still be the topic's words in the language that is studied, else the saved game is stale and a new one starts.
    private async Task<bool> TryResumeAsync(List<Jumbo.Shared.Entities.Word> topicWords, int studyLangId, int transLangId)
    {
        var saved = await _progress.LoadAsync(Jumbo.Shared.GameProgressRules.FindMe, SubjectId);
        if (saved is null) return false;

        var state = Jumbo.Shared.GameStates.Read<Jumbo.Shared.FindMeState>(saved.State);
        var all = topicWords.GroupBy(w => w.WordId).ToDictionary(g => g.Key, g => g.First());
        var ids = state is null ? [] : state.Shown.Concat(state.Unseen).ToList();
        if (state is null || state.Lang != studyLangId || ids.Count == 0 || ids.Distinct().Count() != ids.Count || ids.Any(id => !all.ContainsKey(id))
            || state.Words.Count < ids.Count || state.Words.Count > 15 || state.Words.Distinct().Count() != state.Words.Count || state.Words.Any(id => !all.ContainsKey(id))
            || ids.Any(id => !state.Words.Contains(id)) || state.Matched.Any(id => !state.Shown.Contains(id)))
        {
            await _progress.DeleteAsync(Jumbo.Shared.GameProgressRules.FindMe, SubjectId);
            return false;
        }

        if (!await _progress.AskAsync(saved))
        {
            await _progress.DeleteAsync(Jumbo.Shared.GameProgressRules.FindMe, SubjectId);
            return false;
        }

        // "Continue": the same cards, in the same places, the same word asked, the found words counted. Nothing is charged again: the lives and LP
        // that the mistakes cost were taken by the server when they were made.
        var shownWords = state.Shown.Select(id => all[id]).ToList();
        var unseenWords = state.Unseen.Select(id => all[id]).ToList();
        await _apiClient.PrefetchWordsAsync(shownWords.Concat(unseenWords).ToList(), transLangId);
        foreach (var w in shownWords) Cards.Add(await BuildCardAsync(w, transLangId));
        _unseen = new Queue<GameCardViewModel>();
        foreach (var w in unseenWords) _unseen.Enqueue(await BuildCardAsync(w, transLangId));
        foreach (var c in Cards.Where(c => state.Matched.Contains(c.WordId))) c.IsMatched = true;

        _wordSequence = Cards.Concat(_unseen).ToList();
        _allWordIds = state.Words.ToList();
        _totalWords = _allWordIds.Count;
        _foundCount = Math.Clamp(state.Found, 0, _totalWords - 1);
        _target = Cards.FirstOrDefault(c => c.WordId == state.Target && !c.IsMatched);
        if (_target is not null) CurrentWord = _target.EnglishWord;
        else PickTarget();
        IsPlaying = true;
        return true;
    }

    // After every found word: where the learner is now (best effort, never in the check that opens a book).
    private void SaveProgress()
    {
        if (GateBook > 0 || IsGameWon || IsGameOver || _totalWords == 0) return;
        _progress.Save(Jumbo.Shared.GameProgressRules.FindMe, SubjectId, new Jumbo.Shared.FindMeState
        {
            Lang = UserLanguagePrefs.StudyLangId,
            Shown = Cards.Select(c => c.WordId).ToList(),
            Unseen = _unseen.Select(c => c.WordId).ToList(),
            Matched = Cards.Where(c => c.IsMatched).Select(c => c.WordId).ToList(),
            Target = _target?.WordId ?? 0,
            Found = _foundCount,
            Words = _allWordIds
        }, _foundCount, _totalWords);
    }

    // The next word to find: any card still on the screen that is not a tick yet.
    private void PickTarget()
    {
        var open = Cards.Where(c => !c.IsMatched).ToList();
        if (open.Count == 0) return;
        _target = open[Random.Shared.Next(open.Count)];
        CurrentWord = _target.EnglishWord;
    }

    [RelayCommand]
    private async Task SelectCard(GameCardViewModel card)
    {
        if (card is null || card.IsMatched || !IsPlaying || _target is null) return;

        // right: the word itself, or any card with the same translation ("bye" / "goodbye" are both "до свидания")
        if (card.SvgImageId == _target.SvgImageId || Jumbo.Shared.WordMatch.SameMeaning(card.TranslationWord, _target.TranslationWord))
        {
            Coach.Cheer();
            _attempts.Record(_target.WordId, "FindMe", true);
            _foundCount++;

            // the found card gives its place to the next word; when there is none left, it turns into a tick
            var at = Cards.IndexOf(card);
            if (_unseen.Count > 0 && at >= 0) Cards[at] = _unseen.Dequeue();
            else card.IsMatched = true;

            if (_foundCount >= _totalWords)
            {
                IsGameWon = true;
                IsPlaying = false;
                CurrentWord = string.Empty;
                if (GateBook > 0) _gate.Pass(GateBook, 1);
                else
                {
                    await _apiClient.EnsureWordsExistAsync(_allWordIds);
                    LivesService.Apply(await _apiClient.MarkGameWonAsync(SubjectId, "FindMe"));      // the server gives the LP (LpReward is only what is shown)
                    _topicDone = await _apiClient.GetBookIfTopicDoneAsync(SubjectId) is not null;      // all three games won: "Continue" goes to the snake
                }
            }
            else
            {
                PickTarget();
                SaveProgress();         // a learner who leaves now goes on from here next time
            }
        }
        else
        {
            Coach.Oops();
            _attempts.Record(_target.WordId, "FindMe", false);
            card.ShowWrong = true;
            Task.Delay(500).ContinueWith(_ =>
            {
                MainThread.BeginInvokeOnMainThread(() => card.ShowWrong = false);
            });

            if (!await HitAsync())
            {
                IsGameOver = true;
                IsPlaying = false;
                if (GateBook == 0) _ = _progress.DeleteAsync(Jumbo.Shared.GameProgressRules.FindMe, SubjectId);        // the game is lost: a new one starts next time
            }
        }
    }

    [RelayCommand]
    private async Task RestartGame()
    {
        await LivesService.CheckRegenAsync();
        if (IsLocked) return;
        await LoadGameAsync();
    }

    private bool _topicDone;      // this win finished the topic

    [RelayCommand]
    private async Task GoBack() => await Shell.Current.GoToAsync(IsGameWon && _topicDone ? "../.." : "..");      // "../..": past the topic page to the snake

    [RelayCommand]
    private void NavigatedTo() { }

    [RelayCommand]
    private void NavigatedFrom() { }

    [RelayCommand]
    private async Task Appearing()
    {
        if (SubjectId > 0 && !IsPlaying && !IsBusy)
            await LoadGameAsync();
    }

}

public partial class GameCardViewModel : ObservableObject
{
    public int WordId { get; set; }
    public int SvgImageId { get; set; }
    public string EnglishWord { get; set; } = string.Empty;
    public string TranslationWord { get; set; } = string.Empty;
    public string SvgHtml { get; set; } = string.Empty;
    public int Number { get; set; }          // the number of the word (on the printed card)
    public string Level { get; set; } = string.Empty;       // A1 ... (on the printed card)

    // A long translation gets a smaller font so that it fits the card in one line (a label of a card did not wrap on Android).
    public double TranslationFontSize => TranslationWord.Length switch { <= 8 => 15, <= 11 => 13, <= 14 => 11.5, _ => 10.5 };

    [ObservableProperty] private bool _isMatched;
    [ObservableProperty] private bool _showWrong;
}
