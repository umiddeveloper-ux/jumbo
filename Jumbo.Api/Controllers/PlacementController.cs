using System.Text.Json;
using Jumbo.Api.Auth;
using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Controllers;

// The level test (CEFR) is open to everybody (a visitor can try it before registering). The test has the right answers in it: it only tells the
// learner where to start, nothing depends on it, and the scoring is shared code (Jumbo.Shared.Cefr).
[ApiController]
[Route("api/placement")]
public class PlacementController(AppDbContext db, ICurrentUserService currentUser) : ControllerBase
{
    // One of the tests that are switched on, at random (code = a given one, for a link or a test of the admin).
    [HttpGet("test")]
    public async Task<ActionResult<CefrTestDto>> Test(string? code = null)
    {
        var query = db.CefrTests.AsNoTracking().Where(t => t.IsActive);
        if (!string.IsNullOrEmpty(code)) query = query.Where(t => t.Code == code);
        var rows = await query.Select(t => t.Json).ToListAsync();
        if (rows.Count == 0) return NotFound();
        return JsonSerializer.Deserialize<CefrTestDto>(rows[Random.Shared.Next(rows.Count)], CefrJson.Options)!;
    }

    // The most attempts one learner can store a day (the test is long; this only stops a script from filling the table).
    public const int MaxAttemptsPerDay = 20;

    // A signed-in learner has finished the test: the right answers per part come in, the stage is worked out HERE (never taken from the client)
    // and stored. Teachers, directors and the admin look at the test but nothing is stored for them (204).
    [HttpPost("result")]
    [RequireAccessToken]
    public async Task<ActionResult<PlacementSavedDto>> SaveResult(SavePlacementResultRequest request)
    {
        var userId = (await currentUser.GetUserIdAsync())!.Value;
        var role = await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.Role).SingleAsync();
        if (role != UserRole.Learner) return NoContent();

        var parts = request?.Parts;
        if (!Cefr.ValidParts(parts)) return BadRequest(new { error = "BAD_PARTS" });

        var dayStart = DateTime.UtcNow.Date;
        if (await db.PlacementAttempts.CountAsync(r => r.UserId == userId && r.TakenAt >= dayStart) >= MaxAttemptsPerDay)
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = "TOO_MANY" });

        var score = parts!.Sum();
        var result = Cefr.Evaluate(score);
        var row = new PlacementAttempt
        {
            UserId = userId, TakenAt = DateTime.UtcNow, Stage = result.Stage, Level = result.Level, RecommendedBook = result.RecommendedBook,
            Score = score, PartScores = string.Join(',', parts)
        };
        db.PlacementAttempts.Add(row);
        await db.SaveChangesAsync();
        return PlacementHistory.Saved(row);
    }

    // The signed-in learner's latest attempt and how many he has made.
    [HttpGet("my")]
    [RequireAccessToken]
    public async Task<ActionResult<MyPlacementDto>> My()
    {
        var userId = (await currentUser.GetUserIdAsync())!.Value;
        var latest = await db.PlacementAttempts.AsNoTracking().Where(r => r.UserId == userId)
            .OrderByDescending(r => r.TakenAt).ThenByDescending(r => r.PlacementAttemptId).FirstOrDefaultAsync();
        var count = await db.PlacementAttempts.CountAsync(r => r.UserId == userId);
        return new MyPlacementDto { Latest = latest is null ? null : PlacementHistory.Saved(latest), Count = count };
    }
}
