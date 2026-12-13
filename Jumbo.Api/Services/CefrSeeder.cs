using System.Text.Json;
using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

public static class CefrJson
{
    public static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}

// Puts the first set of tests of the level test (the file Data/CefrTests.json, built into the API) into the database. Only a test whose Code
// is missing is added: a test that is already in the database is never overwritten (what the admin edited or switched off stays so).
public class CefrSeeder(AppDbContext db, ILogger<CefrSeeder> log)
{
    public async Task SeedAsync()
    {
        using var stream = typeof(CefrSeeder).Assembly.GetManifestResourceStream("cefr-tests.json")
                           ?? throw new InvalidOperationException("The tests of the level test are missing from the API.");
        var tests = await JsonSerializer.DeserializeAsync<List<CefrTestDto>>(stream, CefrJson.Options)
                    ?? throw new InvalidOperationException("The tests of the level test could not be read.");

        var have = (await db.CefrTests.Select(t => t.Code).ToListAsync()).ToHashSet();
        foreach (var t in tests.Where(t => !have.Contains(t.Code)))
        {
            var problems = Cefr.Validate(t);
            if (problems.Count > 0) throw new InvalidOperationException($"CEFR test {t.Code}: {string.Join("; ", problems)}");
            db.CefrTests.Add(new CefrTest { Code = t.Code, Title = t.Title, IsActive = true, Json = JsonSerializer.Serialize(t, CefrJson.Options), UpdatedAt = DateTime.UtcNow });
            log.LogInformation("CEFR test {Code} added", t.Code);
        }
        await db.SaveChangesAsync();
    }
}
