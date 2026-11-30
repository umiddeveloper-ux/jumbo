using Jumbo.Services;
using Microsoft.Maui.Controls.Shapes;
using System.Windows.Input;

namespace Jumbo.Controls;

/// <summary>The line icons of the rating page (the same drawings as the website's rating: a calendar with a 7, a calendar with the infinity sign, a team, a school, a map pin, a globe), with the colour written into the svg.</summary>
public static class RatingIcons
{
    private const string Head = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='{0}' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>";
    private const string CalendarBody = "<rect x='3.5' y='5' width='17' height='15.5' rx='3.5'/><path d='M8 3v4M16 3v4M3.5 10h17'/>";

    public static string Hex(Color c) => $"#{(int)Math.Round(c.Red * 255):X2}{(int)Math.Round(c.Green * 255):X2}{(int)Math.Round(c.Blue * 255):X2}";

    private static string Wrap(string color, string body) => string.Format(Head, color) + body + "</svg>";

    /// <summary>"week": a calendar with a 7 (the last seven days); "all": a calendar with the infinity sign (every day there has ever been).</summary>
    public static string Period(string kind, string color) => Wrap(color, CalendarBody + (kind == "week"
        ? "<path d='M9.4 13.4h5.2l-2.9 5.4' stroke-width='2'/>"      // the 7 is a stroke, not a letter: no font needed
        : "<path d='M12 15.2c-.9-1.2-1.6-1.9-2.6-1.9a1.9 1.9 0 0 0 0 3.8c1 0 1.7-.7 2.6-1.9s1.6-1.9 2.6-1.9a1.9 1.9 0 0 1 0 3.8c-1 0-1.7-.7-2.6-1.9' stroke-width='1.8'/>"));

    public static string Scope(string kind, string color) => kind switch
    {
        "team" => Wrap(color, "<circle cx='9' cy='8.5' r='3'/><path d='M3.5 19c0-3 2.5-5 5.5-5s5.5 2 5.5 5'/><circle cx='17' cy='9.5' r='2.4'/><path d='M16.5 14.2c2.6-.2 4.5 1.6 4.5 4.3'/>"),
        "school" => Wrap(color, "<path d='M3 20h18M5 20V10l7-5 7 5v10'/><path d='M10 20v-5h4v5'/>"),
        "region" => Wrap(color, "<path d='M12 21s6.5-5.6 6.5-11a6.5 6.5 0 1 0-13 0c0 5.4 6.5 11 6.5 11z'/><circle cx='12' cy='10' r='2.4'/>"),
        _ => Wrap(color, "<circle cx='12' cy='12' r='8.5'/><path d='M3.5 12h17M12 3.5c2.4 2.6 3.6 5.4 3.6 8.5S14.4 17.9 12 20.5C9.6 17.9 8.4 15.1 8.4 12S9.6 6.1 12 3.5z'/>"),
    };

    public static string Chevron(string color) => Wrap(color, "<path d='M6 9l6 6 6-6'/>");
}

/// <summary>The period of the rating as two icons in one frame (a calendar with 7 / a calendar with the infinity sign). Two-way <see cref="SelectedKey"/>: "week" or "all". The names are the hints for a screen reader.</summary>
public class PeriodToggle : Border
{
    public static readonly BindableProperty SelectedKeyProperty = BindableProperty.Create(
        nameof(SelectedKey), typeof(string), typeof(PeriodToggle), "week", BindingMode.TwoWay, propertyChanged: (b, _, _) => ((PeriodToggle)b).Render());

    public string SelectedKey { get => (string)GetValue(SelectedKeyProperty); set => SetValue(SelectedKeyProperty, value); }

    private readonly HorizontalStackLayout _row = new() { Spacing = 4 };

    public PeriodToggle()
    {
        Padding = 4;
        StrokeThickness = 2;
        StrokeShape = new RoundRectangle { CornerRadius = 16 };
        HorizontalOptions = LayoutOptions.Start;
        Content = _row;
        Render();
        ThemePalette.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(Render);
        LocalizationManager.Instance.PropertyChanged += (_, _) => MainThread.BeginInvokeOnMainThread(Render);
    }

    private static Color Res(string key) => (Color)Application.Current!.Resources[key];

    private void Render()
    {
        bool dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        BackgroundColor = Res(dark ? "SurfaceDark" : "SurfaceLight");
        Stroke = new SolidColorBrush(Res(dark ? "BorderDark" : "BorderLight"));
        var muted = RatingIcons.Hex(Res(dark ? "MutedDark" : "MutedLight"));

        _row.Children.Clear();
        foreach (var (key, name) in new[] { ("week", "Rating_Week"), ("all", "Rating_AllTime") })
        {
            bool on = key == SelectedKey;
            var icon = new SvgPicture { WidthRequest = 27, HeightRequest = 27, RenderSize = 108, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
                Svg = RatingIcons.Period(key, on ? RatingIcons.Hex(ThemePalette.OnPrimary) : muted) };
            var seg = new Border
            {
                WidthRequest = 46, HeightRequest = 40, Padding = 0, StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 12 },
                BackgroundColor = on ? ThemePalette.Primary : Colors.Transparent,
                Content = icon
            };
            SemanticProperties.SetDescription(seg, LocalizationManager.Get(name));
            var k = key;
            seg.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => SelectedKey = k) });
            _row.Children.Add(seg);
        }
    }
}

/// <summary>The scope of the rating as one list: an icon of the scope, its name and a chevron; a tap runs <see cref="Command"/> (the page opens the list of scopes).</summary>
public class ScopeSelect : Border
{
    public static readonly BindableProperty ScopeKeyProperty = BindableProperty.Create(
        nameof(ScopeKey), typeof(string), typeof(ScopeSelect), "all", propertyChanged: (b, _, _) => ((ScopeSelect)b).Render());
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(ScopeSelect), string.Empty, propertyChanged: (b, _, _) => ((ScopeSelect)b).Render());
    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(ScopeSelect), null);

    public string ScopeKey { get => (string)GetValue(ScopeKeyProperty); set => SetValue(ScopeKeyProperty, value); }
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    private readonly Grid _grid = new() { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };

    public ScopeSelect()
    {
        Padding = new Thickness(12, 0);
        HeightRequest = 52;
        StrokeThickness = 2;
        StrokeShape = new RoundRectangle { CornerRadius = 16 };
        HorizontalOptions = LayoutOptions.End;
        VerticalOptions = LayoutOptions.Center;
        Content = _grid;
        GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => { if (Command?.CanExecute(null) == true) Command.Execute(null); }) });
        Render();
        ThemePalette.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(Render);
    }

    private static Color Res(string key) => (Color)Application.Current!.Resources[key];

    private void Render()
    {
        bool dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        BackgroundColor = Res(dark ? "SurfaceDark" : "SurfaceLight");
        Stroke = new SolidColorBrush(Res(dark ? "BorderDark" : "BorderLight"));
        var accent = RatingIcons.Hex(ThemePalette.PrimaryText);

        _grid.Children.Clear();
        _grid.Add(new SvgPicture { WidthRequest = 24, HeightRequest = 24, RenderSize = 96, VerticalOptions = LayoutOptions.Center, Svg = RatingIcons.Scope(ScopeKey, accent) }, 0);
        var label = new Label { Text = Text, FontFamily = "NunitoExtraBold", FontSize = 15, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1, VerticalOptions = LayoutOptions.Center };
        label.SetAppThemeColor(Label.TextColorProperty, Res("DarkOnLightBackground"), Res("LightOnDarkBackground"));
        _grid.Add(label, 1);
        _grid.Add(new SvgPicture { WidthRequest = 20, HeightRequest = 20, RenderSize = 80, VerticalOptions = LayoutOptions.Center, Svg = RatingIcons.Chevron(accent) }, 2);
        SemanticProperties.SetDescription(this, LocalizationManager.Get("Rating_ScopeLabel") + ": " + Text);
    }
}
