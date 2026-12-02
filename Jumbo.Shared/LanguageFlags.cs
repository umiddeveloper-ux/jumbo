using System.Globalization;
using System.Text;

namespace Jumbo.Shared;

/// <summary>
/// The flag of a language, as SVG text (the same picture for the website and the app): English - the United Kingdom, Russian - Russia, Uzbek (the old
/// and the new alphabet) - Uzbekistan, Turkish - Turkey. Drawn here, not taken from emoji: the emoji flags of Windows browsers show as two letters ("GB").
/// The flag is 3:2 with rounded corners (a clip), 36 x 24 units.
/// </summary>
public static class LanguageFlags
{
    private const string Head = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 36 24\" width=\"36\" height=\"24\">" +
                                "<clipPath id=\"fl-r\"><rect width=\"36\" height=\"24\" rx=\"3.5\"/></clipPath><g clip-path=\"url(#fl-r)\">";
    private const string Tail = "</g></svg>";

    /// <summary>The flag of the language (an id of <see cref="Languages"/>), or an empty text for a language that has none.</summary>
    public static string Svg(int languageId) => languageId switch
    {
        Languages.English => Head + UnitedKingdom() + Tail,
        Languages.Russian => Head + Russia() + Tail,
        Languages.Uzbek or Languages.UzbekNew => Head + Uzbekistan() + Tail,
        Languages.Turkish => Head + Turkey() + Tail,
        _ => string.Empty,
    };

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    // the points of a star with the given centre, outer and inner radius; rotation 0 = a point to the right
    private static string Star(double cx, double cy, double outer, double inner, double rotationDegrees, int points = 5)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < points * 2; i++)
        {
            var r = i % 2 == 0 ? outer : inner;
            var angle = (rotationDegrees + i * 180.0 / points) * Math.PI / 180.0;
            sb.Append(F(cx + r * Math.Cos(angle))).Append(',').Append(F(cy + r * Math.Sin(angle))).Append(' ');
        }
        return sb.ToString().TrimEnd();
    }

    private static string Russia() =>
        "<rect width=\"36\" height=\"8\" fill=\"#FFFFFF\"/><rect y=\"8\" width=\"36\" height=\"8\" fill=\"#0039A6\"/><rect y=\"16\" width=\"36\" height=\"8\" fill=\"#D52B1E\"/>";

    private static string Turkey() =>
        "<rect width=\"36\" height=\"24\" fill=\"#E30A17\"/>" +
        "<circle cx=\"13.4\" cy=\"12\" r=\"6\" fill=\"#FFFFFF\"/><circle cx=\"14.9\" cy=\"12\" r=\"4.8\" fill=\"#E30A17\"/>" +
        $"<polygon points=\"{Star(20.2, 12, 3.1, 1.25, 0)}\" fill=\"#FFFFFF\"/>";

    private static string Uzbekistan()
    {
        var sb = new StringBuilder();
        sb.Append("<rect width=\"36\" height=\"7.6\" fill=\"#0099B5\"/>");
        sb.Append("<rect y=\"7.6\" width=\"36\" height=\"0.6\" fill=\"#CE1126\"/>");
        sb.Append("<rect y=\"8.2\" width=\"36\" height=\"7.6\" fill=\"#FFFFFF\"/>");
        sb.Append("<rect y=\"15.8\" width=\"36\" height=\"0.6\" fill=\"#CE1126\"/>");
        sb.Append("<rect y=\"16.4\" width=\"36\" height=\"7.6\" fill=\"#1EB53A\"/>");
        // the crescent and the twelve stars (3 + 4 + 5) on the blue band
        sb.Append("<circle cx=\"6.2\" cy=\"3.8\" r=\"2.7\" fill=\"#FFFFFF\"/><circle cx=\"7.1\" cy=\"3.8\" r=\"2.3\" fill=\"#0099B5\"/>");
        var rows = new (double Y, double[] Xs)[]
        {
            (1.6, [11.6, 13.6, 15.6]),
            (3.6, [10.6, 12.6, 14.6, 16.6]),
            (5.6, [9.6, 11.6, 13.6, 15.6, 17.6]),
        };
        foreach (var (y, xs) in rows)
            foreach (var x in xs)
                sb.Append($"<polygon points=\"{Star(x, y, 0.62, 0.25, -90)}\" fill=\"#FFFFFF\"/>");
        return sb.ToString();
    }

    // the Union Jack (the usual drawing of 60 x 30, stretched to 3:2)
    private static string UnitedKingdom() =>
        "<svg x=\"0\" y=\"0\" width=\"36\" height=\"24\" viewBox=\"0 0 60 30\" preserveAspectRatio=\"none\">" +
        "<clipPath id=\"fl-ub\"><path d=\"M30 15h30v15zv15H0zH0V0zV0h30z\"/></clipPath>" +
        "<path d=\"M0 0v30h60V0z\" fill=\"#012169\"/>" +
        "<path d=\"M0 0l60 30m0-30L0 30\" stroke=\"#FFFFFF\" stroke-width=\"6\"/>" +
        "<path d=\"M0 0l60 30m0-30L0 30\" clip-path=\"url(#fl-ub)\" stroke=\"#C8102E\" stroke-width=\"4\"/>" +
        "<path d=\"M30 0v30M0 15h60\" stroke=\"#FFFFFF\" stroke-width=\"10\"/>" +
        "<path d=\"M30 0v30M0 15h60\" stroke=\"#C8102E\" stroke-width=\"6\"/>" +
        "</svg>";
}
