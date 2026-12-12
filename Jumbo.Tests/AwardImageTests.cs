using System.Net.Http.Json;
using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// The picture of an award as a file of the site: "Book N: Completed" (the awards 1..14 of the seed order) gets the frame of the book with its number,
// a level (15..19: A1 A2 B1 B2 C1) gets its badge. The first award of the seed (the star "You started learning") is withdrawn.
public class AwardImageTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData(1, "/frames/award-01.svg")]
    [InlineData(3, "/frames/award-03.svg")]
    [InlineData(10, "/frames/award-10.svg")]
    [InlineData(14, "/frames/award-14.svg")]
    public void A_book_award_has_the_picture_of_its_book(int index, string url)
        => Assert.Equal(url, AwardService.ImageUrlOf(index));

    [Theory]
    [InlineData(15, "/frames/level-a1.svg")]
    [InlineData(16, "/frames/level-a2.svg")]
    [InlineData(17, "/frames/level-b1.svg")]
    [InlineData(18, "/frames/level-b2.svg")]
    [InlineData(19, "/frames/level-c1.svg")]
    public void A_level_award_has_the_badge_of_its_level(int index, string url)
        => Assert.Equal(url, AwardService.ImageUrlOf(index));

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]          // the withdrawn star
    [InlineData(20)]
    [InlineData(100)]
    public void The_other_awards_have_no_picture_file(int index)
        => Assert.Null(AwardService.ImageUrlOf(index));

    [Fact]
    public void Every_picture_file_an_award_names_exists_on_the_site_and_in_the_app()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "JumboWeb"))) root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        for (var index = 1; index <= 19; index++)
        {
            var file = AwardService.ImageUrlOf(index)!.TrimStart('/');
            Assert.True(File.Exists(Path.Combine(root!, "JumboWeb", "JumboWeb", "wwwroot", file)), "site: " + file);
            Assert.True(File.Exists(Path.Combine(root!, "Jumbo", "Resources", "Raw", file)), "app: " + file);
        }
    }

    [Fact]
    public async Task The_first_award_the_star_is_not_given_and_not_listed()
    {
        var (client, userId, _, _) = await api.NewUserAsync();
        var all = await client.GetFromJsonAsync<List<AwardItem>>("/api/awards?languageId=1");
        Assert.NotNull(all);
        Assert.DoesNotContain(all!, a => a.Title == "You started learning!");
        Assert.Empty(await client.GetFromJsonAsync<List<AwardItem>>("/api/awards/new?languageId=1") ?? []);

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = db.Awards.Where(a => a.LanguageId == 1).OrderBy(a => a.AwardId).Select(a => a.AwardId).FirstOrDefault();
        if (first != 0) Assert.DoesNotContain(db.UserAwards.Where(ua => ua.UserId == userId), ua => ua.AwardsId == first);
    }

    [Fact]
    public async Task The_place_of_an_award_is_found_by_its_picture_in_every_language()
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync();      // never committed: the shared test database stays as it was

        var svgs = new List<SvgImage>();
        for (var i = 0; i < 4; i++) svgs.Add(new SvgImage { SVG = $"<svg id='t{i}'/>" });
        db.SvgImages.AddRange(svgs);
        await db.SaveChangesAsync();

        // the seed order: three rows (en, ru, uz) per award, in one picture
        foreach (var s in svgs)
            foreach (var lang in new[] { 1, 2, 3 })
                db.Awards.Add(new Award { LanguageId = lang, SvgImageId = s.SvgImageId, AwardName = $"t{s.SvgImageId}-{lang}" });
        await db.SaveChangesAsync();

        var map = await new AwardService(db).IndexBySvgAsync();
        var order = map.Where(kv => svgs.Any(s => s.SvgImageId == kv.Key)).OrderBy(kv => kv.Value).Select(kv => kv.Key).ToList();
        Assert.Equal(svgs.Select(s => s.SvgImageId), order);                   // the order of the seed
        Assert.All(svgs, s => Assert.True(map.ContainsKey(s.SvgImageId)));
        // the index is one per picture, not per language row
        Assert.Equal(map.Count, map.Values.Distinct().Count());

        await tx.RollbackAsync();
    }
}
