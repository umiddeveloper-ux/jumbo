using Jumbo.Api.Auth;
using Jumbo.Api.Services;
using Jumbo.Shared.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Jumbo.Api.Controllers;

/// <summary>The promo code of a teacher (see <see cref="Jumbo.Shared.Entities.PromoCode"/>): the pupil types it and gets a month of Silver.</summary>
[ApiController]
[Route("api/promo")]
public class PromoController(PromoCodeService promo, ICurrentUserService currentUser) : ControllerBase
{
    /// <summary>
    /// Uses a code. Errors (400 unless noted): INVALID (no such code), USED, EXPIRED, NOT_LEARNER (a teacher cannot use it), TOO_MANY (429: too many wrong
    /// codes, wait), HIGHER_ACTIVE (409: Gold is in force, the code stays free).
    /// </summary>
    [HttpPost("redeem")]
    [RequireAccessToken]
    public async Task<ActionResult<RedeemPromoResponse>> Redeem(RedeemPromoRequest request)
    {
        var userId = (await currentUser.GetUserIdAsync())!.Value;
        Response.Headers.CacheControl = "no-store";
        var result = await promo.RedeemAsync(userId, request.Code);
        return result.Status switch
        {
            PromoRedeemStatus.Ok => new RedeemPromoResponse { Plan = result.Plan!, PlanUntil = result.PlanUntil!.Value },
            PromoRedeemStatus.Blocked => StatusCode(429, new { error = "TOO_MANY", minutes = result.BlockedMinutes }),
            PromoRedeemStatus.HigherActive => Conflict(new { error = "HIGHER_ACTIVE" }),
            PromoRedeemStatus.Used => BadRequest(new { error = "USED" }),
            PromoRedeemStatus.Expired => BadRequest(new { error = "EXPIRED" }),
            PromoRedeemStatus.NotLearner => BadRequest(new { error = "NOT_LEARNER" }),
            _ => BadRequest(new { error = "INVALID" })
        };
    }
}
