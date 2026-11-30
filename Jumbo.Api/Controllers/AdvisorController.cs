using Jumbo.Api.Auth;
using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Controllers;

/// <summary>
/// The adviser of the Gold version (see <see cref="Plans.Advisor"/>): advice from the learner's own numbers and a small chat. The answers are
/// codes and numbers, the clients write the sentences in the learner's language. 204 for a teacher, a director and the admin (no course of
/// their own), 403 PLAN_REQUIRED for a learner without Gold in force.
/// </summary>
[ApiController]
[Route("api/advisor")]
[RequireAccessToken]
public class AdvisorController(AppDbContext db, ICurrentUserService currentUser, AdvisorService advisor, AdvisorIntentModel intents, TimeProvider clock) : ControllerBase
{
    // The advice of the home page: the most useful first, at most three.
    [HttpGet("advice")]
    public async Task<ActionResult<AdvisorAdviceDto>> Advice()
    {
        Response.Headers.CacheControl = "no-store";
        var (gate, facts) = await LoadAsync();
        if (gate is not null) return gate;
        return new AdvisorAdviceDto { Items = AdvisorRules.Advise(facts!) };
    }

    // A question typed into the chat (or a button of it: its intent name works as the question's text in any language of the app).
    [HttpPost("ask")]
    public async Task<ActionResult<AdvisorAnswerDto>> Ask(AdvisorAskRequest request)
    {
        Response.Headers.CacheControl = "no-store";
        var text = (request.Text ?? string.Empty).Trim();
        if (text.Length > AdvisorCodes.MaxQuestionLength) return BadRequest(new { error = "TOO_LONG" });

        var (gate, facts) = await LoadAsync();
        if (gate is not null) return gate;

        // a button sends the name of the intent; a typed question goes through the model
        var intent = AdvisorIntents.All.Contains(text) ? text : intents.Classify(text).Intent;
        return AdvisorRules.Answer(intent, facts!, clock.GetUtcNow().DayOfYear);
    }

    private async Task<(ActionResult? Gate, AdvisorFacts? Facts)> LoadAsync()
    {
        var userId = (await currentUser.GetUserIdAsync())!.Value;
        var user = await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => new { u.Role, u.Plan, u.PlanUntil }).SingleAsync();
        if (user.Role != UserRole.Learner) return (NoContent(), null);
        if (!Plans.Advisor(Plans.Effective(user.Plan, user.PlanUntil, clock.GetUtcNow().UtcDateTime))) return (StatusCode(StatusCodes.Status403Forbidden, new { error = "PLAN_REQUIRED" }), null);

        var facts = await advisor.BuildFactsAsync(userId);
        return facts is null ? (NoContent(), null) : (null, facts);
    }
}
