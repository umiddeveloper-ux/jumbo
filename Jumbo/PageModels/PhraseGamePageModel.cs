using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jumbo.ApiClient;
using Jumbo.Services;
using Jumbo.Utilities;
using System.Collections.ObjectModel;

namespace Jumbo.PageModels;

/// <summary>A word of the phrase: it sits in the bank below, or in a cell above.</summary>
public partial class PhraseTile : ObservableObject
{
    public int Id { get; init; }
    public string Text { get; init; } = string.Empty;

    [ObservableProperty] private bool _isPlaced;
}

/// <summary>A cell of the phrase: empty, filled, or (after a check) right / wrong.</summary>
public partial class PhraseSlot : ObservableObject
{
    public int Index { get; init; }
    public PhraseTile? Tile { get; init; }
    public string Text => Tile?.Text ?? string.Empty;
    public string State { get; init; } = "empty";           // empty | filled | right | wrong
    public bool HasTile => Tile is not null;
}

/// <summary>
/// "Build the phrase" (same game as on the website, inside a topic): a picture and its word, the example in the learner's own
/// language, empty cells and the words of the English phrase mixed up below. A tap on a word puts it in the first free cell; a tap on
/// a word in a cell sends it back. The Next button checks the phrase: right -> the next one; wrong -> a life is lost and the words
/// stay, so they can be moved around.
/// </summary>
[QueryProperty(nameof(SubjectId), "subjectId")]
[QueryProperty(nameof(GateBook), "gate")]
public partial class PhraseGamePageModel : ObservableObject
{
    private const int MaxRounds = 15;
    private static readonly int LpReward = Jumbo.Shared.GameRewards.Of("Phrase");

    private readonly LpApiClient _apiClient;
    private readonly ModalErrorHandler _errorHandler;
    private readonly GameProgressService _progressService;
    private readonly BookGateService _gate;
    private CancellationTokenSource? _ttsCts;

    public LivesService LivesService { get; }
    public GameCoach Coach { get; } = new();
    public string RewardText => GateBook > 0 ? string.Empty : LocalizationManager.Format("Common_LpEarned", LpReward);

    private record Round(int WordId, string SvgHtml, string Word, string WordTranslation, string Phrase, string Prompt, int Number = 0, string Level = "");

    private List<Round> _rounds = [];
    private List<string> _target = [];
    private List<PhraseTile> _placed = [];            // the cells hold these, from the left, without gaps
    private int _stepIndex;
    private string _verdict = string.Empty;           // "" | right | wrong

    [ObservableProperty] private int _subjectId;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _isInteractive;
    [ObservableProperty] private bool _isGameWon;
    [ObservableProperty] private bool _isGameOver;
    [ObservableProperty] private bool _hasNoData;
    [ObservableProperty] private bool _canCheck;

    [ObservableProperty] private string _svgHtml = string.Empty;
    [ObservableProperty] private string _word = string.Empty;
    [ObservableProperty] private string _wordTranslation = string.Empty;
    [ObservableProperty] private int _wordNumber;
    [ObservableProperty] private string _wordLevel = string.Empty;
    [ObservableProperty] private string _prompt = string.Empty;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _stepText = string.Empty;

    public ObservableCollection<PhraseSlot> Slots { get; } = [];
    public ObservableCollection<PhraseTile> Bank { get; } = [];

    /// <summary>Where the word that comes next in the phrase stands in the bank (the spotlight hint lights only it), or -1.</summary>
    public int HintIndex { get { if (_placed.Count >= _target.Count) return -1; var next = _target[_placed.Count]; for (int i = 0; i < Bank.Count; i++) if (Bank[i].Text == next) return i; return -1; } }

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

    public PhraseGamePageModel(LpApiClient apiClient, LivesService livesService, ModalErrorHandler errorHandler, GameProgressService progressService, Jumbo.ApiClient.AttemptLog attempts, BookGateService gate)
    {
        _gate = gate;
        _apiClient = apiClient;
        _attempts = attempts;
        _progressService = progressService;
        LivesService = livesService;
        _errorHandler = errorHandler;
        LivesService.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(LivesService.Lives) or nameof(LivesService.LpPoints)) MainThread.BeginInvokeOnMainThread(OnLivesChanged);
        };
    }

    // >0: played as a step of the check that opens this book (see BookGateService)
    [ObservableProperty] private int _gateBook;

    partial void OnGateBookChanged(int value)
    {
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(RewardText));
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
            IsGameWon = IsGameOver = HasNoData = IsPlaying = false;
            Coach.Reset();
            _rounds = [];
            _stepIndex = 0;

            await LivesService.CheckRegenAsync();
            if (IsLocked) return;

            int studyLangId = UserLanguagePrefs.StudyLangId;
            int transLangId = UserLanguagePrefs.TransLangId;

            // Only words that have an example sentence (in the language being studied) can make a round.
            // the check that opens a book: phrases from ALL topics of the previous book
            var words = GateBook > 0
                ? await _apiClient.GetWordsByBookAsync(GateBook - 1, studyLangId, 60, withExample: true)
                : await _apiClient.GetAllWordsBySubjectAndLanguageAsync(SubjectId, studyLangId);
            var withExample = words
                .Where(w => !string.IsNullOrWhiteSpace(w.Example) && w.Example!.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2)
                .OrderBy(_ => Random.Shared.Next()).Take(MaxRounds).ToList();
            if (withExample.Count == 0) { HasNoData = true; return; }

            // A game the learner left half way: "Continue" / "Start over".
            if (GateBook == 0 && await TryResumeAsync(words, studyLangId, transLangId)) return;

            await _apiClient.PrefetchWordsAsync(withExample, transLangId);        // all pictures and translations at once
            foreach (var w in withExample) _rounds.Add(await BuildRoundAsync(w, transLangId));

            IsPlaying = true;
            await StartRoundAsync(0);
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

    // Only words that have an example sentence (in the language being studied) can make a round.
    private static bool HasExample(Jumbo.Shared.Entities.Word w) =>
        !string.IsNullOrWhiteSpace(w.Example) && w.Example!.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2;

    private async Task<Round> BuildRoundAsync(Jumbo.Shared.Entities.Word w, int transLangId)
    {
        var trans = await _apiClient.GetWordBySvgAndLanguageAsync(w.SvgImageId, transLangId);
        var svg = await _apiClient.GetPictureSourceAsync(w.SvgImageId);
        return new Round(w.WordId, SvgHtmlWrapper.Wrap(svg), w.WordName, trans?.WordName ?? string.Empty,
            w.Example!.Trim(), string.IsNullOrWhiteSpace(trans?.Example) ? w.Example.Trim() : trans!.Example!.Trim(), w.WordNumber, w.Level ?? string.Empty);
    }

    // The saved game of this topic, if there is one that still fits: offered ("Continue" / "Start over"). true = the game was resumed.
    // The words must still be the topic's words (with their example sentences) in the language that is studied, else the saved game is stale.
    private async Task<bool> TryResumeAsync(List<Jumbo.Shared.Entities.Word> topicWords, int studyLangId, int transLangId)
    {
        var saved = await _progressService.LoadAsync(Jumbo.Shared.GameProgressRules.Phrase, SubjectId);
        if (saved is null) return false;

        var state = Jumbo.Shared.GameStates.Read<Jumbo.Shared.PhraseState>(saved.State);
        var all = topicWords.GroupBy(w => w.WordId).ToDictionary(g => g.Key, g => g.First());
        if (state is null || state.Lang != studyLangId || state.Rounds.Count is < 1 or > MaxRounds || state.Rounds.Distinct().Count() != state.Rounds.Count
            || state.Rounds.Any(id => !all.TryGetValue(id, out var w) || !HasExample(w)) || state.Step < 0 || state.Step >= state.Rounds.Count)
        {
            await _progressService.DeleteAsync(Jumbo.Shared.GameProgressRules.Phrase, SubjectId);
            return false;
        }

        if (!await _progressService.AskAsync(saved))
        {
            await _progressService.DeleteAsync(Jumbo.Shared.GameProgressRules.Phrase, SubjectId);
            return false;
        }

        // "Continue": the same phrases, from the round the learner was at. The lives and LP that mistakes cost were taken by the server when they
        // were made: nothing is charged again.
        var words = state.Rounds.Select(id => all[id]).ToList();
        await _apiClient.PrefetchWordsAsync(words, transLangId);
        foreach (var w in words) _rounds.Add(await BuildRoundAsync(w, transLangId));
        _stepIndex = state.Step;
        IsPlaying = true;
        await StartRoundAsync(_stepIndex);
        return true;
    }

    // After every right phrase: the round the learner is at now (best effort).
    private void SaveProgress()
    {
        if (GateBook > 0 || IsGameWon || IsGameOver || _rounds.Count == 0) return;
        _progressService.Save(Jumbo.Shared.GameProgressRules.Phrase, SubjectId, new Jumbo.Shared.PhraseState
        {
            Lang = UserLanguagePrefs.StudyLangId,
            Rounds = _rounds.Select(r => r.WordId).ToList(),
            Step = _stepIndex
        }, _stepIndex, _rounds.Count);
    }

    private async Task StartRoundAsync(int index)
    {
        var round = _rounds[index];
        _target = round.Phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();

        var tiles = _target.Select((t, i) => new PhraseTile { Id = i, Text = t }).ToList();
        // Mixed up, and never already in the right order.
        List<PhraseTile> mixed;
        var tries = 0;
        do { mixed = tiles.OrderBy(_ => Random.Shared.Next()).ToList(); tries++; }
        while (tries < 10 && mixed.Select(t => t.Text).SequenceEqual(_target));

        Word = round.Word;
        WordTranslation = round.WordTranslation;
        WordNumber = round.Number;
        WordLevel = round.Level;
        SvgHtml = round.SvgHtml;
        Prompt = round.Prompt;
        Progress = (double)index / _rounds.Count;
        StepText = $"{index + 1} / {_rounds.Count}";

        Bank.Clear();
        foreach (var t in mixed) Bank.Add(t);
        _placed = [];
        _verdict = string.Empty;
        IsInteractive = true;
        RebuildSlots();
        await SpeakAsync(round.Word);
    }

    private void RebuildSlots()
    {
        Slots.Clear();
        for (int i = 0; i < _target.Count; i++)
        {
            var tile = i < _placed.Count ? _placed[i] : null;
            var state = tile is null ? "empty" : _verdict switch
            {
                "right" => "right",
                "wrong" => tile.Text == _target[i] ? "right" : "wrong",
                _ => "filled"
            };
            Slots.Add(new PhraseSlot { Index = i, Tile = tile, State = state });
        }
        CanCheck = _target.Count > 0 && _placed.Count == _target.Count && IsInteractive;
    }

    partial void OnIsInteractiveChanged(bool value) => CanCheck = value && _target.Count > 0 && _placed.Count == _target.Count;

    // A tap on a word below: it goes to the first free cell.
    [RelayCommand]
    private void Append(PhraseTile? tile)
    {
        if (!IsInteractive || tile is null || tile.IsPlaced) return;
        tile.IsPlaced = true;
        _placed.Add(tile);
        _verdict = string.Empty;
        RebuildSlots();
    }

    // A tap on a word in a cell: it goes back below, the words after it move one cell to the left.
    [RelayCommand]
    private void ReturnToBank(PhraseSlot? slot)
    {
        if (!IsInteractive || slot is null || slot.Index >= _placed.Count) return;
        _placed[slot.Index].IsPlaced = false;
        _placed.RemoveAt(slot.Index);
        _verdict = string.Empty;
        RebuildSlots();
    }

    [RelayCommand]
    private async Task Check()
    {
        if (!IsInteractive || !CanCheck) return;
        IsInteractive = false;
        var ok = _placed.Select(t => t.Text).SequenceEqual(_target);
        _verdict = ok ? "right" : "wrong";
        RebuildSlots();

        if (ok)
        {
            Coach.Cheer();
            _attempts.Record(_rounds[_stepIndex].WordId, "Phrase", true);
            await SpeakAsync(_rounds[_stepIndex].Phrase);
            await Task.Delay(1800);

            _stepIndex++;
            if (_stepIndex >= _rounds.Count)
            {
                Progress = 1;
                IsGameWon = true;
                IsPlaying = false;
                if (GateBook > 0) _gate.Pass(GateBook, 3);
                else
                {
                    await _apiClient.EnsureWordsExistAsync(_rounds.Select(r => r.WordId).ToList());
                    LivesService.Apply(await _apiClient.MarkGameWonAsync(SubjectId, "Phrase"));      // the server gives the LP (LpReward is only what is shown)
                    _topicDone = await _apiClient.GetBookIfTopicDoneAsync(SubjectId) is not null;      // all three games won: "Continue" goes to the snake
                }
            }
            else
            {
                SaveProgress();         // a learner who leaves now goes on from the next phrase
                await StartRoundAsync(_stepIndex);
            }
        }
        else
        {
            Coach.Oops();
            _attempts.Record(_rounds[_stepIndex].WordId, "Phrase", false);
            bool canPlay = await HitAsync();
            await Task.Delay(500);
            if (!canPlay)
            {
                IsGameOver = true; IsPlaying = false;
                if (GateBook == 0) _ = _progressService.DeleteAsync(Jumbo.Shared.GameProgressRules.Phrase, SubjectId);        // the game is lost: a new one starts next time
                return;
            }
            IsInteractive = true;          // the red / green marks stay until the next move
            RebuildSlots();
        }
    }

    [RelayCommand]
    private async Task SpeakWord() => await SpeakAsync(Word);

    private async Task SpeakAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        _ttsCts?.Cancel();
        _ttsCts = new CancellationTokenSource();
        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            var locale = locales.FirstOrDefault(l => l.Language.StartsWith(Jumbo.Shared.SpeechLanguages.Prefix(UserLanguagePrefs.StudyLangId), StringComparison.OrdinalIgnoreCase));
            await TextToSpeech.Default.SpeakAsync(text, new SpeechOptions { Locale = locale, Pitch = 1.0f, Volume = 1.0f }, _ttsCts.Token);
        }
        catch (OperationCanceledException) { }
        catch { /* the voice is a bonus: never break the game */ }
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
    private async Task GoBack()
    {
        _ttsCts?.Cancel();
        await Shell.Current.GoToAsync(IsGameWon && _topicDone ? "../.." : "..");      // "../..": past the topic page to the snake
    }

    [RelayCommand] private void NavigatedFrom() => _ttsCts?.Cancel();
}
