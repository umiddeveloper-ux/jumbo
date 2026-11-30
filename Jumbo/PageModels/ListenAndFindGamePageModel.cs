using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jumbo.ApiClient;
using Jumbo.Services;
using Jumbo.Utilities;
using Microsoft.Maui.Media;
using System.Collections.ObjectModel;

namespace Jumbo.PageModels;

[QueryProperty(nameof(SubjectId), "subjectId")]
[QueryProperty(nameof(GateBook), "gate")]
public partial class ListenAndFindGamePageModel : ObservableObject
{
    private const int TotalSteps = 15;   // one step for each of the 15 words of a topic
    private static readonly int LpReward = Jumbo.Shared.GameRewards.Of("ListenAndFind");

    private readonly LpApiClient _apiClient;
    private readonly ModalErrorHandler _errorHandler;
    private readonly BookGateService _gate;
    private readonly GameProgressService _progress;

    public LivesService LivesService { get; }

    /// <summary>Jumbo the coach: cheers right answers, comforts after wrong ones (bind to a TigerCoach).</summary>
    public GameCoach Coach { get; } = new();

    public string RewardText => GateBook > 0 ? string.Empty : LocalizationManager.Format("Common_LpEarned", LpReward);

    private record WordData(int WordId, int SvgImageId, string EnglishWord, string TranslationWord, string SvgHtml, int Number = 0, string Level = "");

    private List<WordData> _allWords = [];
    private List<WordData> _stepTargets = [];
    private int _currentStepIndex = -1;
    private int _currentUserId;
    private WordData? _currentTarget;
    private CancellationTokenSource? _ttsCts;

    [ObservableProperty] private int _subjectId;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isInteractive;
    [ObservableProperty] private bool _isDeafMode;
    [ObservableProperty] private bool _isGameWon;
    [ObservableProperty] private bool _isGameOver;
    [ObservableProperty] private bool _hasNoData;

    [ObservableProperty] private string _targetWordText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressValue), nameof(ProgressText))]
    private int _step = 0;

    public double ProgressValue => (double)_step / TotalSteps;
    public string ProgressText => $"{_step} / {TotalSteps}";

    public ObservableCollection<ListenCardViewModel> AllCards { get; } = [];

    /// <summary>Where the card of the word that was said stands in the list (the spotlight hint lights only that card), or -1.</summary>
    public int HintIndex { get { for (int i = 0; i < AllCards.Count; i++) if (AllCards[i].IsTarget) return i; return -1; } }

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

    public ListenAndFindGamePageModel(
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
        if (value > 0) _ = LoadGameAsync();
    }

    private async Task LoadGameAsync()
    {
        try
        {
            IsBusy = true;
            IsInteractive = false;
            IsGameWon = false;
            IsGameOver = false;
            HasNoData = false;
            IsDeafMode = false;
            Step = 0;
            _currentStepIndex = -1;
            _allWords.Clear();
            _stepTargets.Clear();
            AllCards.Clear();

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
            foreach (var enWord in enWords) _allWords.Add(await BuildWordAsync(enWord, transLangId));

            var pool = _allWords.OrderBy(_ => Random.Shared.Next()).ToList();
            for (int i = 0; i < TotalSteps; i++)
                _stepTargets.Add(pool[i % pool.Count]);

            IsBusy = false;
            await LoadStepAsync(0);
        }
        catch (Exception ex)
        {
            _errorHandler.HandleError(ex);
            IsBusy = false;
        }
    }

    private async Task<WordData> BuildWordAsync(Jumbo.Shared.Entities.Word enWord, int transLangId)
    {
        var ruWord = await _apiClient.GetWordBySvgAndLanguageAsync(enWord.SvgImageId, transLangId);
        var svg = await _apiClient.GetPictureSourceAsync(enWord.SvgImageId);
        return new WordData(enWord.WordId, enWord.SvgImageId, enWord.WordName, ruWord?.WordName ?? enWord.WordName,
            SvgHtmlWrapper.Wrap(svg), enWord.WordNumber, enWord.Level ?? string.Empty);
    }

    // The saved game of this topic, if there is one that still fits: offered ("Continue" / "Start over"). true = the game was resumed.
    private async Task<bool> TryResumeAsync(List<Jumbo.Shared.Entities.Word> topicWords, int studyLangId, int transLangId)
    {
        var saved = await _progress.LoadAsync(Jumbo.Shared.GameProgressRules.Listen, SubjectId);
        if (saved is null) return false;

        // the words must still be the topic's words in the language that is studied, else the saved game is stale: start a new one
        var state = Jumbo.Shared.GameStates.Read<Jumbo.Shared.ListenState>(saved.State);
        var all = topicWords.GroupBy(w => w.WordId).ToDictionary(g => g.Key, g => g.First());
        if (state is null || state.Lang != studyLangId || state.Words.Count == 0 || state.Words.Distinct().Count() != state.Words.Count
            || state.Words.Any(id => !all.ContainsKey(id)) || state.Steps.Count != TotalSteps || state.Steps.Any(id => !state.Words.Contains(id))
            || state.Step < 0 || state.Step >= TotalSteps)
        {
            await _progress.DeleteAsync(Jumbo.Shared.GameProgressRules.Listen, SubjectId);
            return false;
        }

        if (!await _progress.AskAsync(saved))
        {
            await _progress.DeleteAsync(Jumbo.Shared.GameProgressRules.Listen, SubjectId);
            return false;
        }

        // "Continue": the same words and steps, the step the learner was at. The lives and LP that mistakes cost were taken by the server when
        // they were made: nothing is charged again.
        var words = state.Words.Select(id => all[id]).ToList();
        await _apiClient.PrefetchWordsAsync(words, transLangId);
        foreach (var w in words) _allWords.Add(await BuildWordAsync(w, transLangId));
        foreach (var id in state.Steps) _stepTargets.Add(_allWords.First(w => w.WordId == id));
        Step = state.Step;
        IsBusy = false;
        await LoadStepAsync(Step);
        return true;
    }

    // After every right answer: the step the learner is at now (best effort, never in the check that opens a book).
    private void SaveProgress()
    {
        if (GateBook > 0 || IsGameWon || IsGameOver || _stepTargets.Count == 0) return;
        _progress.Save(Jumbo.Shared.GameProgressRules.Listen, SubjectId, new Jumbo.Shared.ListenState
        {
            Lang = UserLanguagePrefs.StudyLangId,
            Words = _allWords.Select(w => w.WordId).ToList(),
            Steps = _stepTargets.Select(w => w.WordId).ToList(),
            Step = Step
        }, Step, TotalSteps);
    }

    private async Task LoadStepAsync(int stepIndex)
    {
        _currentStepIndex = stepIndex;
        _currentTarget = _stepTargets[stepIndex];
        TargetWordText = _currentTarget.EnglishWord;

        var distractors = _allWords
            .Where(w => w.SvgImageId != _currentTarget.SvgImageId && !Jumbo.Shared.WordMatch.SameMeaning(w.TranslationWord, _currentTarget.TranslationWord))
            .OrderBy(_ => Random.Shared.Next())
            .Take(3)
            .ToList();

        while (distractors.Count < 3)
            distractors.Add(_allWords.First(w => w != _currentTarget));

        var cards = new List<ListenCardViewModel>
        {
            CreateCard(_currentTarget, isTarget: true),
            CreateCard(distractors[0], isTarget: false),
            CreateCard(distractors[1], isTarget: false),
            CreateCard(distractors[2], isTarget: false)
        };
        var shuffled = cards.OrderBy(_ => Random.Shared.Next()).ToList();

        AllCards.Clear();
        foreach (var c in shuffled)
            AllCards.Add(c);

        IsInteractive = true;
        await SpeakTargetAsync();
    }

    private static ListenCardViewModel CreateCard(WordData w, bool isTarget) => new()
    {
        SvgImageId = w.SvgImageId,
        TranslationWord = w.TranslationWord,
        SvgHtml = w.SvgHtml,
        Number = w.Number,
        Level = w.Level,
        IsTarget = isTarget
    };

    private async Task SpeakTargetAsync()
    {
        if (_currentTarget is null) return;

        _ttsCts?.Cancel();
        _ttsCts = new CancellationTokenSource();
        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            var locale = locales.FirstOrDefault(l => l.Language.StartsWith(Jumbo.Shared.SpeechLanguages.Prefix(UserLanguagePrefs.StudyLangId), StringComparison.OrdinalIgnoreCase));

            await TextToSpeech.Default.SpeakAsync(_currentTarget.EnglishWord, new SpeechOptions
            {
                Locale = locale,
                Pitch = 1.0f,
                Volume = 1.0f
            }, _ttsCts.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _errorHandler.HandleError(ex); }
    }

    [RelayCommand]
    private async Task SelectCard(ListenCardViewModel card)
    {
        if (!IsInteractive || card is null) return;
        IsInteractive = false;

        if (card.IsTarget || (_currentTarget is not null && Jumbo.Shared.WordMatch.SameMeaning(card.TranslationWord, _currentTarget.TranslationWord)))
        {
            Coach.Cheer();
            if (_currentTarget is not null) _attempts.Record(_currentTarget.WordId, "ListenAndFind", true);
            card.ResultState = ListenCardResultState.Correct;
            await Task.Delay(900);

            Step++;
            if (Step >= TotalSteps)
            {
                IsGameWon = true;
                if (GateBook > 0) _gate.Pass(GateBook, 2);
                else
                {
                    await _apiClient.EnsureWordsExistAsync(_allWords.Select(w => w.WordId).ToList());
                    LivesService.Apply(await _apiClient.MarkGameWonAsync(SubjectId, "ListenAndFind"));      // the server gives the LP (LpReward is only what is shown)
                    _topicDone = await _apiClient.GetBookIfTopicDoneAsync(SubjectId) is not null;      // all three games won: "Continue" goes to the snake
                }
            }
            else
            {
                SaveProgress();         // a learner who leaves now goes on from the next step
                AllCards.Clear();
                await LoadStepAsync(_currentStepIndex + 1);
            }
        }
        else
        {
            Coach.Oops();
            if (_currentTarget is not null) _attempts.Record(_currentTarget.WordId, "ListenAndFind", false);
            card.ResultState = ListenCardResultState.Wrong;

            bool canPlay = await HitAsync();
            await Task.Delay(600);
            card.ResultState = ListenCardResultState.None;

            if (!canPlay)
            {
                IsGameOver = true;
                if (GateBook == 0) _ = _progress.DeleteAsync(Jumbo.Shared.GameProgressRules.Listen, SubjectId);        // the game is lost: a new one starts next time
            }
            else
            {
                IsInteractive = true;
            }
        }
    }

    [RelayCommand]
    private async Task SpeakWord() => await SpeakTargetAsync();

    [RelayCommand]
    private void ToggleDeafMode() => IsDeafMode = !IsDeafMode;

    [RelayCommand]
    private async Task RestartGame()
    {
        _ttsCts?.Cancel();
        await LivesService.CheckRegenAsync();
        if (IsLocked) return;
        await LoadGameAsync();
    }

    private bool _topicDone;      // this win finished the topic

    [RelayCommand]
    private async Task GoBack()
    {
        _ttsCts?.Cancel();
        await Shell.Current.GoToAsync(IsGameWon && _topicDone ? "../.." : "..");      // "../..": past the topic page to the snake
    }

    [RelayCommand] private void NavigatedTo() { }
    [RelayCommand] private void NavigatedFrom() => _ttsCts?.Cancel();

    [RelayCommand]
    private async Task Appearing()
    {
        if (SubjectId > 0 && !IsBusy && _allWords.Count == 0)
            await LoadGameAsync();
    }

}

public enum ListenCardResultState { None, Correct, Wrong }

public partial class ListenCardViewModel : ObservableObject
{
    public int SvgImageId { get; set; }
    public string TranslationWord { get; set; } = string.Empty;
    public string SvgHtml { get; set; } = string.Empty;
    public int Number { get; set; }
    public string Level { get; set; } = string.Empty;
    public bool IsTarget { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCorrect), nameof(IsWrong))]
    private ListenCardResultState _resultState = ListenCardResultState.None;

    public bool IsCorrect => ResultState == ListenCardResultState.Correct;
    public bool IsWrong => ResultState == ListenCardResultState.Wrong;
}
