using System.Xml.Linq;
using Jumbo.Shared;

namespace Jumbo.Tests;

// The flag of the studied language in the top bar of the site and the app: one drawing for both (Jumbo.Shared/LanguageFlags).
public class LanguageFlagsTests
{
    [Theory]
    [InlineData(Languages.English, "#C8102E")]            // the red of the Union Jack
    [InlineData(Languages.Russian, "#D52B1E")]            // the red stripe
    [InlineData(Languages.Uzbek, "#1EB53A")]              // the green band
    [InlineData(Languages.UzbekNew, "#1EB53A")]
    [InlineData(Languages.Turkish, "#E30A17")]            // the red field
    public void Every_language_has_a_flag_that_is_valid_svg(int languageId, string colour)
    {
        var svg = LanguageFlags.Svg(languageId);
        var doc = XDocument.Parse(svg);                    // a well-formed picture
        Assert.Equal("svg", doc.Root!.Name.LocalName);
        Assert.Equal("0 0 36 24", (string?)doc.Root.Attribute("viewBox"));
        Assert.Contains(colour, svg);
    }

    [Fact]
    public void Both_alphabets_of_uzbek_show_the_flag_of_uzbekistan_and_an_unknown_language_none()
    {
        Assert.Equal(LanguageFlags.Svg(Languages.Uzbek), LanguageFlags.Svg(Languages.UzbekNew));
        Assert.Equal(string.Empty, LanguageFlags.Svg(0));
        Assert.Equal(string.Empty, LanguageFlags.Svg(99));
    }

    [Fact]
    public void The_flags_are_all_different()
    {
        var all = new[] { Languages.English, Languages.Russian, Languages.Uzbek, Languages.Turkish }.Select(LanguageFlags.Svg).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Fact]
    public void The_stars_are_drawn_with_a_decimal_point_whatever_the_culture_of_the_machine()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");       // a decimal COMMA in this culture
            var doc = XDocument.Parse(LanguageFlags.Svg(Languages.Turkish));
            var star = doc.Descendants().Single(e => e.Name.LocalName == "polygon");
            var pairs = ((string)star.Attribute("points")!).Split(' ');
            Assert.Equal(10, pairs.Length);                                                                          // 5 points, 5 dents
            foreach (var pair in pairs)
            {
                var xy = pair.Split(',');
                Assert.Equal(2, xy.Length);                                                                          // "x,y": a comma inside a number would make three parts
                Assert.True(double.TryParse(xy[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _));
                Assert.True(double.TryParse(xy[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _));
            }
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = old; }
    }

    [Theory]
    [InlineData(Languages.English, "English")]
    [InlineData(Languages.Russian, "Русский")]
    [InlineData(Languages.Uzbek, "O'zbekcha")]
    [InlineData(Languages.UzbekNew, "Özbekça")]
    [InlineData(Languages.Turkish, "Türkçe")]
    [InlineData(0, "")]
    public void The_name_of_a_language_in_that_language(int languageId, string expected) => Assert.Equal(expected, Languages.Autonym(languageId));
}
