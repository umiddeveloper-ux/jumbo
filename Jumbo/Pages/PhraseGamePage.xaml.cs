using Jumbo.Services;

namespace Jumbo.Pages;

public partial class PhraseGamePage : ContentPage, IHasHints
{
    private readonly PhraseGamePageModel _model;
    private bool _hinted;

    public PhraseGamePage(PhraseGamePageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Hints(false);
    }

    public void ShowHints() => Hints(true);

    // The first three times: the words to tap in order (look), then the check button (tap).
    private void Hints(bool force)
    {
        if (_hinted && !force) return;
        _hinted = true;
        _ = CoachMarks.RunRoundsAsync(this, "phrase", force, () => _model.IsPlaying && !_model.IsBusy && !_model.IsGameWon && !_model.IsGameOver && _model.Bank.Count > 0, () => _model.Word,
            new CoachStep(() => BankArea, "Hint_PhraseWords", Pick: () => _model.HintIndex),
            new CoachStep(() => CheckButton, "Hint_PhraseCheck", Interactive: true));
    }
}
