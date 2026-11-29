using Jumbo.Services;
using Microsoft.Maui.Graphics;

namespace Jumbo.Controls;

/// <summary>A round progress ring (a pale track and an arc in the brand colour from the top, clockwise); the percent is written over it by the page.</summary>
public class PercentRing : GraphicsView
{
    public static readonly BindableProperty PercentProperty = BindableProperty.Create(nameof(Percent), typeof(int), typeof(PercentRing), 0, propertyChanged: (b, _, _) => ((PercentRing)b).Invalidate());

    public int Percent { get => (int)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }

    public PercentRing()
    {
        Drawable = new RingDrawable(this);
        InputTransparent = true;
        ThemePalette.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(Invalidate);
    }

    private sealed class RingDrawable(PercentRing owner) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF rect)
        {
            float thick = Math.Max(5f, Math.Min(rect.Width, rect.Height) * 0.11f);
            float d = Math.Min(rect.Width, rect.Height) - thick;
            float x = rect.Center.X - d / 2f, y = rect.Center.Y - d / 2f;
            bool dark = Application.Current?.RequestedTheme == AppTheme.Dark;
            canvas.StrokeSize = thick;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeColor = dark ? Color.FromArgb("#3A3A44") : Color.FromArgb("#DDE1E8");
            canvas.DrawEllipse(x, y, d, d);
            int p = Math.Clamp(owner.Percent, 0, 100);
            if (p <= 0) return;
            canvas.StrokeColor = ThemePalette.Primary;
            if (p >= 100) { canvas.DrawEllipse(x, y, d, d); return; }
            canvas.DrawArc(x, y, d, d, 90f, 90f - 360f * p / 100f, true, false);       // from the top, clockwise
        }
    }
}
