using Jumbo.Services;

namespace Jumbo.Pages;

public partial class ListenGamePage : ContentPage, IHasHints
{
    private readonly ListenAndFindGamePageModel _model;
    private bool _hinted;

    public ListenGamePage(ListenAndFindGamePageModel model)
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

    // The first three times: the speaker (look), then the cards (tap one). Not in the check that opens a book.
    private void Hints(bool force)
    {
        if (_model.GateBook > 0 || (_hinted && !force)) return;
        _hinted = true;
        _ = CoachMarks.RunRoundsAsync(this, "listen", force, () => !_model.IsBusy && !_model.IsGameWon && !_model.IsGameOver && !_model.IsDeafMode && _model.AllCards.Count > 0, () => _model.TargetWordText,
            new CoachStep(() => SpeakerButton, "Hint_ListenSpeaker"),
            new CoachStep(() => CardsList, "Hint_ListenCards", Interactive: true, Pick: () => _model.HintIndex));
    }
}
