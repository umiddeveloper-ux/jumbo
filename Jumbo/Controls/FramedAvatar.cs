using Jumbo.Shared;
using Microsoft.Maui.Controls.Shapes;

namespace Jumbo.Controls;

/// <summary>
/// The avatar of a player the way the website draws it (UserAvatar): the frame of the book the player is in (frame-NN.svg, or the plain ring-NN.svg up
/// to 48 px), the picture in its clear circle and the star of the version in the top-left corner. Size is the outer edge of the ring, so a list does
/// not change its height; the ornament of the big frame grows a little beyond it. Without a book (a hidden name, a teacher) the avatar is drawn as
/// it always was; a frame bought in the market REPLACES the frame of the book (here a plain ring in its colour: bronze, silver, gold, diamond).
/// The frame files are in the app itself (Resources/Raw/frames: the same files as the website's wwwroot/frames).
/// </summary>
public class FramedAvatar : Grid
{
    public static readonly BindableProperty AvatarProperty = BindableProperty.Create(nameof(Avatar), typeof(string), typeof(FramedAvatar), null, propertyChanged: (b, _, _) => ((FramedAvatar)b).Rebuild());
    public static readonly BindableProperty InitialProperty = BindableProperty.Create(nameof(Initial), typeof(string), typeof(FramedAvatar), string.Empty, propertyChanged: (b, _, _) => ((FramedAvatar)b).Rebuild());
    public static readonly BindableProperty SizeProperty = BindableProperty.Create(nameof(Size), typeof(double), typeof(FramedAvatar), 44d, propertyChanged: (b, _, _) => ((FramedAvatar)b).Rebuild());
    public static readonly BindableProperty BookProperty = BindableProperty.Create(nameof(Book), typeof(int), typeof(FramedAvatar), 0, propertyChanged: (b, _, _) => ((FramedAvatar)b).Rebuild());
    public static readonly BindableProperty PlanProperty = BindableProperty.Create(nameof(Plan), typeof(string), typeof(FramedAvatar), null, propertyChanged: (b, _, _) => ((FramedAvatar)b).Rebuild());
    public static readonly BindableProperty FrameKeyProperty = BindableProperty.Create(nameof(FrameKey), typeof(string), typeof(FramedAvatar), null, propertyChanged: (b, _, _) => ((FramedAvatar)b).Rebuild());

    /// <summary>An svg text of a preset avatar or a data: url of a photo (as AvatarView).</summary>
    public string? Avatar { get => (string?)GetValue(AvatarProperty); set => SetValue(AvatarProperty, value); }
    public string Initial { get => (string)GetValue(InitialProperty); set => SetValue(InitialProperty, value); }
    /// <summary>The outer edge of the ring (or of the avatar when it has no frame).</summary>
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    /// <summary>The last "Book N: Completed" award the player has earned (1..14): the frame of that book. 0: no award yet, no frame.</summary>
    public int Book { get => (int)GetValue(BookProperty); set => SetValue(BookProperty, value); }
    /// <summary>bronze / silver / gold: a coin with a star in the corner. Null: no coin (other people show it too when the server tells the version).</summary>
    public string? Plan { get => (string?)GetValue(PlanProperty); set => SetValue(PlanProperty, value); }
    /// <summary>The frame bought in the market, e.g. "frame_gold".</summary>
    public string? FrameKey { get => (string?)GetValue(FrameKeyProperty); set => SetValue(FrameKeyProperty, value); }

    // The ring of the frame files lies at 62..72 of 100 round the clear circle of 62: Size is the outer edge of the ring (72), so the box of the file
    // is Size / 0.72 and the picture of the avatar is 60 % of the box (a small clear gap to the ring). Up to 48 px the plain ring is used.
    private const int RingMax = 48;

    private readonly AvatarView _avatar = new() { VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center };
    private readonly SvgPicture _frame = new() { VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center, IsVisible = false };
    private readonly Border _ring = new() { Padding = 0, BackgroundColor = Colors.Transparent, InputTransparent = true, IsVisible = false, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    private readonly PlanCoin _coin = new() { HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start, IsVisible = false };
    private string _frameFile = string.Empty;

    public FramedAvatar()
    {
        IsClippedToBounds = false;
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Center;
        Children.Add(_avatar);
        Children.Add(_ring);
        Children.Add(_frame);
        Children.Add(_coin);
        Rebuild();
    }

    private void Rebuild()
    {
        double size = Size;
        WidthRequest = HeightRequest = size;
        _avatar.Avatar = Avatar;
        _avatar.Initial = Initial;

        bool market = !string.IsNullOrEmpty(FrameKey);
        bool bookFrame = Book > 0 && !market;

        if (bookFrame)
        {
            int box = (int)Math.Round(size / 0.72);
            int inner = Math.Max(12, (int)Math.Round(box * 0.60));
            _avatar.Circle = true;
            _avatar.Size = inner;
            _ring.IsVisible = false;
            // the big frame is a file wider than the box of the avatar (FrameGeometry); the ring is as wide as the box
            double frameBox = size <= RingMax ? box : box * FrameGeometry.Scale(Book);
            _frame.WidthRequest = _frame.HeightRequest = frameBox;
            _frame.RenderSize = (int)Math.Max(96, frameBox * 2);
            _frame.IsVisible = true;
            ShowFrame(size <= RingMax ? "ring" : "frame", Book);
        }
        else
        {
            _avatar.Circle = false;
            _avatar.Size = size;
            _frame.IsVisible = false;
            _frameFile = string.Empty;
            var color = market ? MarketColor(FrameKey!) : null;
            _ring.IsVisible = color is not null;
            if (color is not null)
            {
                _ring.WidthRequest = _ring.HeightRequest = size + 8;
                _ring.StrokeThickness = 3;
                _ring.Stroke = new SolidColorBrush(color);
                _ring.StrokeShape = new RoundRectangle { CornerRadius = size * 0.24 + 4 };
            }
        }

        // the star of the version (outside the round clip of the picture, in the corner)
        _coin.IsVisible = Plan is { Length: > 0 };
        if (_coin.IsVisible)
        {
            _coin.Plan = Plan!;
            _coin.Size = Math.Max(14, size * 0.42);
            _coin.Margin = new Thickness(-5, -5, 0, 0);
        }
    }

    private static Color? MarketColor(string key) => key switch
    {
        "frame_bronze" => Color.FromArgb("#CD7F32"),
        "frame_silver" => Color.FromArgb("#B9C2CE"),
        "frame_gold" => Color.FromArgb("#FFC800"),
        "frame_diamond" => Color.FromArgb("#5FD3F5"),
        _ => null
    };

    private async void ShowFrame(string kind, int book)
    {
        var name = FrameFiles.Name(kind, book);
        _frameFile = name;
        var text = await FrameFiles.LoadAsync(name);
        if (_frameFile == name && text is not null) _frame.Svg = text;      // the book or the size may have changed while the file was read
    }
}

/// <summary>The frame files of the app (Resources/Raw/frames): read once, kept as text.</summary>
public static class FrameFiles
{
    public const int Books = 14;               // frames exist for the books 1..14 (the books above use the last one)

    private static readonly Dictionary<string, string> Cache = new();

    /// <summary>"frame" (the whole ornament) or "ring" (the plain ring for small avatars) of a book.</summary>
    public static string Name(string kind, int book) => $"frames/{kind}-{Math.Clamp(book, 1, Books):00}.svg";

    public static async Task<string?> LoadAsync(string name)
    {
        lock (Cache) if (Cache.TryGetValue(name, out var cached)) return cached;
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync(name);
            using var reader = new StreamReader(stream);
            var text = await reader.ReadToEndAsync();
            lock (Cache) Cache[name] = text;
            return text;
        }
        catch { return null; }                 // a frame is decoration: the avatar stays without it
    }
}
