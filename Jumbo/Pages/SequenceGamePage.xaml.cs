using Jumbo.Services;

namespace Jumbo.Pages;

public partial class SequenceGamePage : ContentPage, IHasHints
{
    private readonly SequenceGamePageModel _model;
    private bool _hinted;

    public SequenceGamePage(SequenceGamePageModel model)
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

    // The first three times: the black box where the words are shown (look), then the cards once they have come (tap them in the same order). Not in the check that opens a book.
    private void Hints(bool force)
    {
        if (_model.GateBook > 0 || (_hinted && !force)) return;
        _hinted = true;
        _ = CoachMarks.RunRoundsAsync(this, "sequence", force, () => !_model.IsBusy && _model.IsTopAreaVisible && !_model.IsGameWon && !_model.IsGameOver, () => _model.CurrentRound,
            new CoachStep(() => ShowBox, "Hint_SeqWatch"),
            new CoachStep(() => CardsList, "Hint_SeqCards", Interactive: true, Ready: () => _model.IsSelecting, Pick: () => _model.HintIndex));
    }
}
