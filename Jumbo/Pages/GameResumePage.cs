using Jumbo.Controls;
using Jumbo.Services;
using Microsoft.Maui.Controls.Shapes;

namespace Jumbo.Pages;

/// <summary>
/// "Continue the game? You stopped at 4 of 15": Jumbo, a bar and two buttons (Continue / Start over). Shown as a modal page by
/// <see cref="GameProgressService.AskAsync"/>; <see cref="Result"/> is true for Continue and false for Start over. The Back key means
/// Continue: a stray key must not throw the saved game away.
/// </summary>
public class GameResumePage : ContentPage
{
    private readonly TaskCompletionSource<bool> _result = new();
    public Task<bool> Result => _result.Task;

    private static string T(string key) => LocalizationManager.Get(key);

    public GameResumePage(int done, int total)
    {
        BackgroundColor = Color.FromArgb("#CC081426");
        Shell.SetNavBarIsVisible(this, false);

        var stack = new VerticalStackLayout { Spacing = 10, HorizontalOptions = LayoutOptions.Fill };
        stack.Children.Add(new TigerView { Size = 110, Mood = "idle", HorizontalOptions = LayoutOptions.Center });
        stack.Children.Add(new Label { Text = T("GP_ResumeTitle"), FontFamily = "NunitoBlack", FontSize = 24, HorizontalTextAlignment = TextAlignment.Center });
        var sub = new Label { Text = LocalizationManager.Format("GP_ResumeSub", done, total), FontSize = 15, HorizontalTextAlignment = TextAlignment.Center };
        sub.SetAppThemeColor(Label.TextColorProperty, (Color)Application.Current!.Resources["MutedLight"], (Color)Application.Current.Resources["MutedDark"]);
        stack.Children.Add(sub);

        // the bar: how far the learner got
        int pct = total <= 0 ? 0 : Math.Clamp(done * 100 / total, 0, 100);
        var track = new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 5 }, HeightRequest = 10, Padding = 0, Margin = new Thickness(0, 2, 0, 8) };
        track.SetAppThemeColor(BackgroundColorProperty, Color.FromArgb("#DDE1E8"), Color.FromArgb("#3A3A44"));
        var bar = new Grid { ColumnSpacing = 0, ColumnDefinitions = { new ColumnDefinition(new GridLength(Math.Max(0, pct), GridUnitType.Star)), new ColumnDefinition(new GridLength(Math.Max(0, 100 - pct), GridUnitType.Star)) } };
        var fill = new BoxView { CornerRadius = 5, HeightRequest = 10 };
        fill.SetDynamicResource(BoxView.ColorProperty, "Primary");
        bar.Add(fill, 0);
        track.Content = bar;
        stack.Children.Add(track);

        var go = new ChunkyButton { Text = "▶ " + T("GP_Continue") };
        go.Clicked += (_, _) => _result.TrySetResult(true);
        var again = new ChunkyButton { Text = "↺ " + T("GP_StartOver"), Kind = "outline" };
        again.Clicked += (_, _) => _result.TrySetResult(false);
        stack.Children.Add(go);
        stack.Children.Add(again);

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

    protected override bool OnBackButtonPressed()
    {
        _result.TrySetResult(true);       // Back keeps the saved game and goes on with it
        return true;
    }
}
