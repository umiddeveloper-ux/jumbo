using System.Globalization;

namespace Jumbo.Controls;

/// <summary>One place of the rating podium (see PodiumSlotView.xaml); its BindingContext is a RatingRow.</summary>
public partial class PodiumSlotView : ContentView
{
    public PodiumSlotView() => InitializeComponent();

    /// <summary>The avatar box is a little bigger than the ring (the ornament of the frame grows beyond it): the height that is kept free for it.</summary>
    public static readonly IValueConverter BoxHeight = new BoxHeightConverter();

    private sealed class BoxHeightConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is double size ? Math.Round(size / 0.72) : 80d;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
