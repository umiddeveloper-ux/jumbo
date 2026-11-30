using Jumbo.PageModels;
using Jumbo.Services;

namespace Jumbo.Pages
{
    public partial class MainPage : ContentPage
    {
        private readonly DashboardPageModel _model;

        public MainPage(DashboardPageModel model)
        {
            InitializeComponent();
            BindingContext = _model = model;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _ = FirstStepAsync();
        }

        // The first start of a learner who has learned nothing yet: the spotlight on Book 1 ("start here"). Once: it does not come back.
        private async Task FirstStepAsync()
        {
            if (!CoachMarks.ShouldShow("home", CoachMarks.Once) || !await FirstSteps.IsNewLearnerAsync()) return;
            int index = Math.Max(1, _model.Books.ToList().FindIndex(b => b.Number == 1));
            await CoachMarks.RunAsync(this, "home", false, () => _model.Books.Count > 1,
                new CoachStep(() => BooksStrip, "Hint_HomeBook", Interactive: true, ChildIndex: index));
        }
    }
}
