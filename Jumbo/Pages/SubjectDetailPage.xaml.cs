using Jumbo.Services;

namespace Jumbo.Pages;

public partial class SubjectDetailPage : ContentPage
{
	public SubjectDetailPage(SubjectDetailPageModel model)
	{
		InitializeComponent();
		BindingContext = model;
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		_ = FirstStepAsync();
	}

	// A learner who has learned nothing yet: the spotlight on the first game of the topic ("tap a game to start"). Once: it does not come back.
	private async Task FirstStepAsync()
	{
		if (!CoachMarks.ShouldShow("topic", CoachMarks.Once) || !await FirstSteps.IsNewLearnerAsync()) return;
		await CoachMarks.RunAsync(this, "topic", false, () => LessonsList.Children.Count > 0,
			new CoachStep(() => LessonsList.Children.FirstOrDefault() as VisualElement, "Hint_TopicGame", Interactive: true));
	}

	// The video stops when the learner leaves the page, and the player lets go of the device's media resources.
	protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
	{
		base.OnNavigatedFrom(args);
		try { Player.Stop(); } catch { }
	}

	protected override void OnDisappearing()
	{
		base.OnDisappearing();
		try { Player.Pause(); } catch { }
	}
}
