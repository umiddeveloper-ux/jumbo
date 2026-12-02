using Jumbo.Controls;
using Jumbo.Services;
using Jumbo.Shared;
using Microsoft.Maui.Controls.Shapes;

namespace Jumbo.Pages;

/// <summary>
/// The window that explains the JO (Jumbo olmoslari) the first time a learner enters a game (see JoIntroService): what they are, how many each game gives
/// (the table of GameRewards), what they are for and, for the free version, how the lives work. The same texts as the website's window. A modal page;
/// <see cref="Result"/> is done when it is closed (by the button or the Back key).
/// </summary>
public class JoIntroPage : ContentPage
{
    private readonly TaskCompletionSource _closed = new();
    public Task Result => _closed.Task;

    private static string T(string key) => LocalizationManager.Get(key);

    private static void Muted(Label l) =>
        l.SetAppThemeColor(Label.TextColorProperty, (Color)Application.Current!.Resources["MutedLight"], (Color)Application.Current.Resources["MutedDark"]);

    public JoIntroPage(bool showLives)
    {
        BackgroundColor = Color.FromArgb("#CC081426");
        Shell.SetNavBarIsVisible(this, false);

        var stack = new VerticalStackLayout { Spacing = 12, HorizontalOptions = LayoutOptions.Fill };
        stack.Children.Add(new TigerView { Size = 84, Mood = "cheer", HorizontalOptions = LayoutOptions.Center });
        stack.Children.Add(new Label { Text = "💎 " + T("JoIntro_Title"), FontFamily = "NunitoBlack", FontSize = 22, HorizontalTextAlignment = TextAlignment.Center });
        stack.Children.Add(new Label { Text = T("JoIntro_Intro"), FontFamily = "NunitoExtraBold", FontSize = 15 });

        // the games with the JO of each: the table of GameRewards
        var rows = new VerticalStackLayout { Spacing = 0 };
        foreach (var (titleKey, gameType) in JoIntro.Games)
        {
            var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, Padding = new Thickness(0, 7) };
            row.Add(new Label { Text = T(titleKey), FontFamily = "NunitoExtraBold", FontSize = 15, VerticalOptions = LayoutOptions.Center }, 0);
            var jo = new Label { Text = $"+{GameRewards.Of(gameType)} JO", FontFamily = "NunitoBlack", FontSize = 15, VerticalOptions = LayoutOptions.Center };
            jo.SetDynamicResource(Label.TextColorProperty, "PrimaryText");
            row.Add(jo, 1);
            rows.Children.Add(row);
        }
        var list = new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 18 }, Padding = new Thickness(14, 6), Content = rows };
        list.SetDynamicResource(BackgroundColorProperty, "PrimarySoft");
        stack.Children.Add(list);

        var spend = new Label { Text = T("JoIntro_Spend"), FontSize = 14 };
        Muted(spend);
        stack.Children.Add(spend);

        if (showLives)
        {
            var lives = new Label { Text = "❤️ " + LocalizationManager.Format("JoIntro_Lives", LifeLimits.MaxLives, LifeLimits.BlockHours), FontSize = 14 };
            Muted(lives);
            stack.Children.Add(lives);
        }

        var close = new ChunkyButton { Text = T("Hint_Ok"), Margin = new Thickness(0, 6, 0, 0) };
        close.Clicked += (_, _) => _closed.TrySetResult();
        stack.Children.Add(close);

        var card = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 28 }, StrokeThickness = 2, Padding = new Thickness(22, 18),
            WidthRequest = 330, MaximumWidthRequest = 380, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center,
            Content = stack
        };
        card.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush((Color)Application.Current!.Resources["BorderLight"]), new SolidColorBrush((Color)Application.Current.Resources["BorderDark"]));
        card.SetAppThemeColor(BackgroundColorProperty, (Color)Application.Current.Resources["SurfaceLight"], (Color)Application.Current.Resources["SurfaceDark"]);

        Content = new ScrollView { Content = new Grid { Children = { card }, Padding = new Thickness(0, 16) }, VerticalOptions = LayoutOptions.Fill };
    }

    protected override bool OnBackButtonPressed()
    {
        _closed.TrySetResult();
        return true;
    }
}
