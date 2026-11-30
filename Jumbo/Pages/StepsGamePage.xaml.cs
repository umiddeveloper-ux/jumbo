using Jumbo.Services;

namespace Jumbo.Pages;

public partial class StepsGamePage : ContentPage, IHasHints
{
    private readonly StepsGamePageModel _model;
    private bool _hinted;

    public StepsGamePage(StepsGamePageModel model)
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

    // The first three times: the two helps (look), then the answers (tap one).
    private void Hints(bool force)
    {
        if (_hinted && !force) return;
        _hinted = true;
        _ = CoachMarks.RunRoundsAsync(this, "steps", force, () => _model.IsInteractive && !_model.IsBusy && !_model.IsGameWon && !_model.IsGameOver && _model.Answers.Count > 0, () => _model.CurrentTranslation,
            new CoachStep(() => HelpColumn, "Hint_StepsHelp"),
            new CoachStep(() => AnswersBox, "Hint_StepsAnswers", Interactive: true, Pick: () => _model.HintIndex));
    }
}
