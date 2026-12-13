using Jumbo.Shared;

namespace Jumbo.Tests;

// The window that explains the JO at the first game: which addresses it belongs to, which games and numbers it lists, and that every text exists in all four languages.
public class JoIntroTests
{
    [Theory]
    [InlineData("little-polyglot/games/findme/12", true)]
    [InlineData("little-polyglot/games/listen/3?gate=2", true)]
    [InlineData("/little-polyglot/games/Phrase/7/", true)]
    [InlineData("little-polyglot/games/sequence/40#x", true)]
    [InlineData("little-polyglot/games/steps/1", true)]
    [InlineData("little-polyglot/games", false)]                 // the list of games is not a game
    [InlineData("little-polyglot/games/chess/1", false)]
    [InlineData("little-polyglot", false)]
    [InlineData("little-polyglot/book/1", false)]
    [InlineData("rating", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_the_address_of_a_game_counts(string? path, bool expected) => Assert.Equal(expected, JoIntro.IsGamePath(path));

    [Fact]
    public void Every_game_of_the_site_is_listed_once_with_its_reward()
    {
        Assert.Equal(3, JoIntro.Games.Count);
        Assert.Equal(JoIntro.Games.Count, JoIntro.Games.Select(g => g.GameType).Distinct().Count());
        foreach (var (_, gameType) in JoIntro.Games) Assert.True(GameRewards.Of(gameType) > 0, gameType);
        // the window lists the games of the topics; the other two (the Games page) are shown on their own cards
        Assert.Equal(new[] { GameRewards.FindMe, GameRewards.ListenAndFind, GameRewards.Phrase }.OrderBy(k => k), JoIntro.Games.Select(g => g.GameType).OrderBy(k => k));
        Assert.Equal(GameRewards.ByGameType.Keys.OrderBy(k => k),
            JoIntro.Games.Select(g => g.GameType).Concat([GameRewards.Sequence, GameRewards.Steps]).OrderBy(k => k));     // no game of the table is forgotten
    }

    public static IEnumerable<object[]> Files() => [["AppResources.resx"], ["AppResources.ru.resx"], ["AppResources.uz.resx"], ["AppResources.tr.resx"]];

    private static string ResourcesDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "JumboWeb", "JumboWeb", "Resources", "AppResources.resx"))) dir = dir.Parent;
        return dir is null ? throw new FileNotFoundException("AppResources.resx") : Path.Combine(dir.FullName, "JumboWeb", "JumboWeb", "Resources");
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void The_texts_of_the_window_exist_in_every_language(string file)
    {
        var texts = System.Xml.Linq.XDocument.Load(Path.Combine(ResourcesDir(), file)).Root!.Elements("data")
            .ToDictionary(e => (string)e.Attribute("name")!, e => (string)e.Element("value")!);
        var keys = new[] { "JoIntro_Title", "JoIntro_Intro", "JoIntro_Line", "JoIntro_Spend", "JoIntro_Lives", "Hint_Ok" }.Concat(JoIntro.Games.Select(g => g.TitleKey));
        foreach (var key in keys) Assert.True(texts.TryGetValue(key, out var t) && t.Length > 0, $"{file}: {key}");

        // the line and the lives sentence take the numbers that the clients give them
        Assert.Contains("{0}", texts["JoIntro_Line"]);
        Assert.Contains("{1}", texts["JoIntro_Line"]);
        Assert.Contains("5", string.Format(texts["JoIntro_Line"], "Find me", 5));
        var lives = string.Format(texts["JoIntro_Lives"], LifeLimits.MaxLives, LifeLimits.BlockHours);
        Assert.Contains("24", lives);
        Assert.Contains("3", lives);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void The_tariff_texts_say_that_lives_end_in_waiting_not_in_spending_JO(string file)
    {
        var texts = System.Xml.Linq.XDocument.Load(Path.Combine(ResourcesDir(), file)).Root!.Elements("data")
            .ToDictionary(e => (string)e.Attribute("name")!, e => (string)e.Element("value")!);
        Assert.Contains("24", texts["PP_B2"]);
        Assert.Contains("3", texts["PP_B2"]);
        Assert.DoesNotContain("5", texts["PP_B2"]);
    }
}
