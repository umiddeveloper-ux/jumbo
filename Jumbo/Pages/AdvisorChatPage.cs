using Jumbo.ApiClient;
using Jumbo.Controls;
using Jumbo.Services;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Microsoft.Maui.Controls.Shapes;

namespace Jumbo.Pages;

/// <summary>
/// The chat with Jumbo (Gold version), a modal page like the website's dialog: the learner taps a button or types a question, the server understands
/// it (api/advisor/ask: rules + a small ML.NET model on our server) and answers with advice that is put into sentences here
/// (Jumbo.Shared.AdvisorTexts, the same rule as the site). The messages live only while the page is open.
/// </summary>
public class AdvisorChatPage : ContentPage
{
    private readonly LpApiClient _api;
    private readonly VerticalStackLayout _messages = new() { Spacing = 10, Padding = new Thickness(14, 14, 14, 6) };
    private readonly ScrollView _scroll;
    private readonly FlexLayout _chips = new() { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, Margin = new Thickness(10, 4, 10, 0) };
    private readonly Entry _entry;
    private readonly ChunkyButton _send;
    private bool _busy;

    private static string T(string key) => LocalizationManager.Get(key);

    public AdvisorChatPage(LpApiClient api)
    {
        _api = api;
        Shell.SetNavBarIsVisible(this, false);
        this.SetAppThemeColor(BackgroundColorProperty, (Color)Application.Current!.Resources["SurfaceLight"], (Color)Application.Current.Resources["SurfaceDark"]);

        // the header: Jumbo, the title, the close button
        var title = new Label { Text = T("Advisor_Title"), FontFamily = "NunitoBlack", FontSize = 18, VerticalOptions = LayoutOptions.Center };
        var close = new Label { Text = "×", FontSize = 32, WidthRequest = 44, HeightRequest = 44, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center };
        close.SetAppThemeColor(Label.TextColorProperty, (Color)Application.Current.Resources["DarkOnLightBackground"], (Color)Application.Current.Resources["LightOnDarkBackground"]);
        SemanticProperties.SetDescription(close, T("Advisor_Close"));
        close.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await CloseAsync()) });
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10, Padding = new Thickness(14, 10, 8, 10) };
        header.Add(new TigerView { Head = true, Size = 44, Mood = "wave", VerticalOptions = LayoutOptions.Center }, 0);
        header.Add(title, 1);
        header.Add(close, 2);

        var line = new BoxView { HeightRequest = 1.5 };
        line.SetAppThemeColor(BoxView.ColorProperty, (Color)Application.Current.Resources["BorderLight"], (Color)Application.Current.Resources["BorderDark"]);

        _scroll = new ScrollView { Content = _messages };

        // the input row
        _entry = new Entry { Placeholder = T("Advisor_Placeholder"), MaxLength = AdvisorCodes.MaxQuestionLength, ReturnType = ReturnType.Send, VerticalOptions = LayoutOptions.Center };
        _entry.Completed += async (_, _) => await SendTypedAsync();
        _send = new ChunkyButton { Text = T("Advisor_Send"), FontSize = 14, WidthRequest = 104, VerticalOptions = LayoutOptions.Center };
        _send.Clicked += async (_, _) => await SendTypedAsync();
        _entry.BackgroundColor = Colors.Transparent;
        var field = new Border { StrokeThickness = 1.5, StrokeShape = new RoundRectangle { CornerRadius = 16 }, Padding = new Thickness(12, 0), VerticalOptions = LayoutOptions.Center, Content = _entry };
        field.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush((Color)Application.Current.Resources["BorderLight"]), new SolidColorBrush((Color)Application.Current.Resources["BorderDark"]));
        var input = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8, Padding = new Thickness(12, 6, 12, 10) };
        input.Add(field, 0);
        input.Add(_send, 1);

        var root = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) } };
        root.Add(header, 0, 0);
        root.Add(line, 0, 1);
        root.Add(_scroll, 0, 2);
        root.Add(_chips, 0, 3);
        root.Add(input, 0, 4);
        Content = new Grid { Children = { root }, MaximumWidthRequest = 560, HorizontalOptions = LayoutOptions.Fill };

        ShowChips([.. AdvisorIntents.Buttons]);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_messages.Children.Count == 0) _ = AskAsync(AdvisorIntents.Greeting, null);
    }

    private Task SendTypedAsync()
    {
        var text = (_entry.Text ?? string.Empty).Trim();
        if (text.Length == 0 || _busy) return Task.CompletedTask;
        _entry.Text = string.Empty;
        return AskAsync(text, text);
    }

    // shown: what the learner sees as his own message (null = nothing: the first greeting)
    private async Task AskAsync(string text, string? shown)
    {
        if (_busy) return;
        _busy = true;
        _chips.IsEnabled = false;
        if (shown is not null) AddBubble(true, [shown]);

        AdvisorAnswerDto? answer = null;
        try { answer = await _api.AskAdvisorAsync(text); } catch { /* an answer is never worth an error */ }

        var lines = new List<string>();
        if (answer is null) lines.Add(T("Advisor_Error"));
        else
        {
            if (AdvisorTexts.Lead(answer.Intent) is { } lead) lines.Add(T(lead));
            lines.AddRange(answer.Items.Select(a => AdvisorTexts.Format(a, LocalizationManager.Get)).Where(s => s.Length > 0));
            if (answer.Suggestions.Count > 0) ShowChips(answer.Suggestions);
        }
        if (lines.Count > 0) AddBubble(false, lines);

        _busy = false;
        _chips.IsEnabled = true;
        await Task.Delay(60);
        await _scroll.ScrollToAsync(0, _messages.Height + 400, false);
    }

    private void AddBubble(bool fromUser, List<string> lines)
    {
        var body = new VerticalStackLayout { Spacing = 6 };
        foreach (var l in lines)
        {
            var label = new Label { Text = l, FontSize = 15, FontFamily = fromUser ? "NunitoExtraBold" : "Nunito" };
            if (fromUser) label.SetDynamicResource(Label.TextColorProperty, "OnPrimary");
            else label.SetAppThemeColor(Label.TextColorProperty, (Color)Application.Current!.Resources["DarkOnLightBackground"], (Color)Application.Current.Resources["LightOnDarkBackground"]);
            body.Children.Add(label);
        }
        var bubble = new Border
        {
            StrokeThickness = 0, Padding = new Thickness(13, 9), MaximumWidthRequest = 300,
            HorizontalOptions = fromUser ? LayoutOptions.End : LayoutOptions.Start,
            StrokeShape = new RoundRectangle { CornerRadius = fromUser ? new CornerRadius(18, 18, 6, 18) : new CornerRadius(18, 18, 18, 6) },
            Content = body
        };
        bubble.SetDynamicResource(BackgroundColorProperty, fromUser ? "Primary" : "PrimarySoft");
        _messages.Children.Add(bubble);
    }

    private void ShowChips(List<string> intents)
    {
        _chips.Children.Clear();
        foreach (var intent in intents)
        {
            var i = intent;
            var label = new Label { Text = T(AdvisorTexts.IntentKey(i)), FontFamily = "NunitoExtraBold", FontSize = 13, VerticalTextAlignment = TextAlignment.Center };
            label.SetAppThemeColor(Label.TextColorProperty, (Color)Application.Current!.Resources["DarkOnLightBackground"], (Color)Application.Current.Resources["LightOnDarkBackground"]);
            var chip = new Border
            {
                StrokeThickness = 1.5, Padding = new Thickness(12, 7), Margin = new Thickness(2),
                StrokeShape = new RoundRectangle { CornerRadius = 18 }, Content = label
            };
            chip.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush((Color)Application.Current.Resources["BorderLight"]), new SolidColorBrush((Color)Application.Current.Resources["BorderDark"]));
            chip.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await AskAsync(i, T(AdvisorTexts.IntentKey(i)))) });
            _chips.Children.Add(chip);
        }
    }

    private async Task CloseAsync()
    {
        try { await Navigation.PopModalAsync(false); } catch { }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }
}
