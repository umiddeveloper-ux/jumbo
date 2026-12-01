using Jumbo.Controls;
using Jumbo.Services;
using Jumbo.Shared.Dtos;
using Microsoft.Maui.Controls.Shapes;

namespace Jumbo.Pages;

/// <summary>
/// The "welcome back" window (see WelcomeService): Jumbo waving, hello with the first name, the language, a ring with the percent of the course
/// and "N of M words", the book the learner is in (level, bar, topics passed), the streak and the button "Close". The same numbers and texts as
/// the website's dialog. Shown as a modal page; <see cref="Result"/> is done when it is closed (by the button or the Back key).
/// </summary>
public class WelcomeBackPage : ContentPage
{
    private readonly TaskCompletionSource _closed = new();
    public Task Result => _closed.Task;

    private static string T(string key) => LocalizationManager.Get(key);

    public WelcomeBackPage(LearningSummaryDto s, string firstName)
    {
        BackgroundColor = Color.FromArgb("#CC081426");
        Shell.SetNavBarIsVisible(this, false);

        var stack = new VerticalStackLayout { Spacing = 12, HorizontalOptions = LayoutOptions.Fill };
        stack.Children.Add(new TigerView { Size = 96, Mood = "wave", HorizontalOptions = LayoutOptions.Center });
        stack.Children.Add(new Label
        {
            Text = string.IsNullOrWhiteSpace(firstName) ? T("WB_Title") : LocalizationManager.Format("WB_Hello", firstName),
            FontFamily = "NunitoBlack", FontSize = 24, HorizontalTextAlignment = TextAlignment.Center
        });
        var learning = new Label { Text = LocalizationManager.Format("WB_Learning", LanguageName(s.StudyLanguageCode)), FontSize = 15, HorizontalTextAlignment = TextAlignment.Center };
        learning.SetAppThemeColor(Label.TextColorProperty, (Color)Application.Current.Resources["MutedLight"], (Color)Application.Current.Resources["MutedDark"]);
        stack.Children.Add(learning);

        // the course: the ring with the percent and "N of M words"
        var ring = new Grid { WidthRequest = 84, HeightRequest = 84, VerticalOptions = LayoutOptions.Center };
        ring.Children.Add(new PercentRing { Percent = s.CoursePercent });
        ring.Children.Add(new Label
        {
            Text = s.CoursePercent + "%", FontFamily = "NunitoBlack", FontSize = 20, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center
        });
        var courseText = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        var courseLabel = new Label { Text = T("WB_Course"), FontSize = 13 };
        courseLabel.SetAppThemeColor(Label.TextColorProperty, (Color)Application.Current.Resources["MutedLight"], (Color)Application.Current.Resources["MutedDark"]);
        courseText.Children.Add(courseLabel);
        courseText.Children.Add(new Label
        {
            Text = LocalizationManager.Format("WB_Words", s.LearnedWords.ToString("N0"), s.TotalWords.ToString("N0")),
            FontFamily = "NunitoExtraBold", FontSize = 17
        });
        var course = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 16, Margin = new Thickness(0, 4, 0, 0) };
        course.Add(ring, 0);
        course.Add(courseText, 1);
        stack.Children.Add(course);

        // the book the learner is in
        if (s.CurrentBook > 0)
        {
            var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
            head.Add(new Label { Text = LocalizationManager.Format("WB_Book", s.CurrentBook, s.Level), FontFamily = "NunitoExtraBold", FontSize = 15 }, 0);
            var pct = new Label { Text = s.BookPercent + "%", FontFamily = "NunitoBlack", FontSize = 15 };
            pct.SetDynamicResource(Label.TextColorProperty, "PrimaryText");
            head.Add(pct, 1);

            var track = new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 5 }, HeightRequest = 10, Padding = 0, HorizontalOptions = LayoutOptions.Fill };
            track.SetAppThemeColor(BackgroundColorProperty, Color.FromArgb("#DDE1E8"), Color.FromArgb("#3A3A44"));
            var bar = new Grid { ColumnSpacing = 0, ColumnDefinitions = { new ColumnDefinition(new GridLength(Math.Max(0, s.BookPercent), GridUnitType.Star)), new ColumnDefinition(new GridLength(Math.Max(0, 100 - s.BookPercent), GridUnitType.Star)) } };
            var fill = new BoxView { CornerRadius = 5, HeightRequest = 10 };
            fill.SetDynamicResource(BoxView.ColorProperty, "Primary");
            bar.Add(fill, 0);
            track.Content = bar;

            var book = new VerticalStackLayout { Spacing = 6, Margin = new Thickness(0, 4, 0, 0) };
            book.Children.Add(head);
            book.Children.Add(track);
            if (s.BookTopics > 0)
            {
                var sub = new Label { Text = LocalizationManager.Format("WB_Topics", s.BookTopicsPassed, s.BookTopics), FontSize = 13 };
                sub.SetAppThemeColor(Label.TextColorProperty, (Color)Application.Current.Resources["MutedLight"], (Color)Application.Current.Resources["MutedDark"]);
                book.Children.Add(sub);
            }
            stack.Children.Add(book);
        }

        if (s.Streak > 0)
            stack.Children.Add(new Label { Text = "🔥 " + LocalizationManager.Format("WB_Streak", s.Streak), FontFamily = "NunitoExtraBold", FontSize = 16, HorizontalTextAlignment = TextAlignment.Center });

        var close = new ChunkyButton { Text = T("WB_Close"), Margin = new Thickness(0, 8, 0, 0) };
        close.Clicked += (_, _) => _closed.TrySetResult();
        stack.Children.Add(close);

        var card = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 28 }, StrokeThickness = 2, Padding = new Thickness(22, 20),
            WidthRequest = 330, MaximumWidthRequest = 360, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center,
            Content = stack
        };
        card.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush((Color)Application.Current.Resources["BorderLight"]), new SolidColorBrush((Color)Application.Current.Resources["BorderDark"]));
        card.SetAppThemeColor(BackgroundColorProperty, (Color)Application.Current.Resources["SurfaceLight"], (Color)Application.Current.Resources["SurfaceDark"]);

        Content = new ScrollView { Content = new Grid { Children = { card }, Padding = new Thickness(0, 16) }, VerticalOptions = LayoutOptions.Fill };
    }

    private static string LanguageName(string code) => code switch
    {
        "ru" => T("WB_LangRu"),
        "uz" or "uzn" => T("WB_LangUz"),
        "tr" => T("WB_LangTr"),
        _ => T("WB_LangEn"),
    };

    protected override bool OnBackButtonPressed()
    {
        _closed.TrySetResult();
        return true;
    }
}
