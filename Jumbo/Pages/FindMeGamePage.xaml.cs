using Jumbo.Services;

namespace Jumbo.Pages;

public partial class FindMeGamePage : ContentPage, IHasHints
{
    private readonly FindMeGamePageModel _model;
    private bool _hinted;

    public FindMeGamePage(FindMeGamePageModel model)
    {
        InitializeComponent();
        BindingContext = _model = model;
    }

    // Six cards: two rows of three. The width of a card follows the width of the page (15 on each side, 4 on each side of a card, and 4 more spare: the flex layout took the exact sum for too much and pushed the first column 4 px out to the left, where it was cut off).
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width > 0 && BindingContext is FindMeGamePageModel m) m.CardWidth = Math.Floor((width - 30 - 24 - 4) / 3);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Hints(false);
    }

    public void ShowHints() => Hints(true);

    // The first three questions: the word to find (look), then the cards (tap one). Not in the check that opens a book.
    private void Hints(bool force)
    {
        if (_model.GateBook > 0 || (_hinted && !force)) return;
        _hinted = true;
        _ = CoachMarks.RunRoundsAsync(this, "findme", force, () => _model.IsPlaying && !_model.IsBusy && !_model.IsGameWon && !_model.IsGameOver, () => _model.CurrentWord,
            new CoachStep(() => WordBanner, "Hint_FindMeWord"),
            new CoachStep(() => CardsFlex, "Hint_FindMeCards", Interactive: true, Pick: () => _model.HintIndex));
    }
}
