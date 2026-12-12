using Jumbo.Api.Auth;
using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Controllers;

[ApiController]
[Route("api/awards")]
[RequireAccessToken]
public class AwardsController(AppDbContext db, ICurrentUserService currentUser, AwardService awardService) : ControllerBase
{
    /// <summary>The awards the learner has earned since they last asked (each is returned once): for the pop-up "you got an award".</summary>
    [HttpGet("new")]
    public async Task<ActionResult<List<AwardItem>>> New([FromQuery] int languageId)
    {
        var userId = (await currentUser.GetUserIdAsync())!.Value;
        return await awardService.TakeNewAsync(userId, languageId);
    }

    /// <summary>The frame of the learner's avatar: the number of the last "Book N: Completed" award earned (0 = none yet, no frame).</summary>
    [HttpGet("frame-book")]
    public async Task<ActionResult<int>> FrameBook()
    {
        var userId = (await currentUser.GetUserIdAsync())!.Value;
        return (await awardService.FrameBooksAsync([userId])).GetValueOrDefault(userId);          // only what is already written down: the frame follows the award (the pop-up), not the other way round
    }

    [HttpGet]
    public async Task<ActionResult<List<AwardItem>>> GetAll([FromQuery] int languageId)
    {
        var userId = (await currentUser.GetUserIdAsync())!.Value;

        await awardService.EvaluateAsync(userId);

        // An award is stored once (on the English row); the other languages have rows with the same picture.
        var achievedSet = (await (from ua in db.UserAwards.AsNoTracking()
                                  where ua.UserId == userId
                                  join a in db.Awards.AsNoTracking() on ua.AwardsId equals a.AwardId
                                  select a.SvgImageId).ToListAsync()).ToHashSet();

        var awards = await db.Awards.AsNoTracking().Where(a => a.LanguageId == languageId).OrderBy(a => a.AwardId).ToListAsync();
        var withdrawn = await awardService.WithdrawnSvgIdAsync();                    // the first award (the star) is no longer shown
        awards = awards.Where(a => a.SvgImageId != withdrawn).ToList();
        var indexBySvg = await awardService.IndexBySvgAsync();
        var svgIds = awards.Select(a => a.SvgImageId).ToList();
        var svgLookup = await db.SvgImages.AsNoTracking()
            .Where(s => svgIds.Contains(s.SvgImageId))
            .ToDictionaryAsync(s => s.SvgImageId, s => s.SVG);

        return awards.Select(a => new AwardItem
        {
            Title = a.AwardName,
            SvgImage = svgLookup.GetValueOrDefault(a.SvgImageId, string.Empty),
            IsAchieved = achievedSet.Contains(a.SvgImageId),
            ImageUrl = AwardService.ImageUrlOf(indexBySvg.GetValueOrDefault(a.SvgImageId, -1))
        }).ToList();
    }
}
