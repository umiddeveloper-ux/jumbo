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

// The admin page of the level test (CEFR): the tests are kept as JSON; the admin sees the list, edits a test as text (it is checked against the
// structure of the test: 5 parts, 35 questions, see Jumbo.Shared.Cefr.Validate), adds a new one, switches one off or deletes it. Admin role only.
[ApiController]
[Route("api/admin/cefr")]
[RequireRole(UserRole.Admin)]
public class CefrAdminController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<List<CefrTestAdminDto>> List()
    {
        var rows = await db.CefrTests.AsNoTracking().OrderBy(t => t.Code).ToListAsync();
        return rows.Select(t => new CefrTestAdminDto { Code = t.Code, Title = t.Title, IsActive = t.IsActive, UpdatedAt = DateTime.SpecifyKind(t.UpdatedAt, DateTimeKind.Utc), Questions = Cefr.MaxScore }).ToList();
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<CefrTestJsonDto>> Get(string code)
    {
        var row = await db.CefrTests.AsNoTracking().SingleOrDefaultAsync(t => t.Code == code);
        return row is null ? NotFound() : new CefrTestJsonDto { Json = row.Json };
    }

    // The same route creates a test (a new code) or replaces one. The code inside the JSON must be the code of the route.
    [HttpPut("{code}")]
    public async Task<IActionResult> Save(string code, SaveCefrTestRequest request)
    {
        CefrTestDto? test;
        try { test = JsonSerializer.Deserialize<CefrTestDto>(request.Json ?? string.Empty, CefrJson.Options); }
        catch (JsonException e) { return BadRequest(new CefrProblemsDto { Error = "BAD_JSON", Problems = [e.Message] }); }
        if (test is null) return BadRequest(new CefrProblemsDto { Error = "BAD_JSON", Problems = ["empty"] });
        if (test.Code != code) return BadRequest(new CefrProblemsDto { Problems = [$"the code inside the test (\"{test.Code}\") is not \"{code}\""] });
        var problems = Cefr.Validate(test);
        if (problems.Count > 0) return BadRequest(new CefrProblemsDto { Problems = problems });

        var row = await db.CefrTests.SingleOrDefaultAsync(t => t.Code == code);
        if (row is null) db.CefrTests.Add(row = new CefrTest { Code = code, IsActive = true });
        row.Title = test.Title;
        row.Json = JsonSerializer.Serialize(test, CefrJson.Options);
        row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("{code}/active")]
    public async Task<IActionResult> SetActive(string code, bool value)
    {
        var row = await db.CefrTests.SingleOrDefaultAsync(t => t.Code == code);
        if (row is null) return NotFound();
        if (!value && row.IsActive && !await db.CefrTests.AnyAsync(t => t.IsActive && t.Code != code)) return BadRequest(new { error = "LAST_TEST" });
        row.IsActive = value;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{code}")]
    public async Task<IActionResult> Delete(string code)
    {
        var row = await db.CefrTests.SingleOrDefaultAsync(t => t.Code == code);
        if (row is null) return NotFound();
        if (row.IsActive && !await db.CefrTests.AnyAsync(t => t.IsActive && t.Code != code)) return BadRequest(new { error = "LAST_TEST" });
        db.CefrTests.Remove(row);
        await db.SaveChangesAsync();
        return NoContent();
    }
}
