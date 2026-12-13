namespace Jumbo.Shared.Entities;

// A test of the level test (CEFR): the whole test (5 parts, 35 questions, see Jumbo.Shared.Cefr) is kept as JSON, the shape of CefrTestDto.
// The first set is loaded from the file Data/CefrTests.json of the API when a test with that Code does not exist yet; after that the database
// is the source of truth (an edit or a switch-off made by the admin is never overwritten).
public class CefrTest
{
    public int CefrTestId { get; set; }

    // A stable name ("cefr-1"): lets the loader tell that a test is already there.
    public string Code { get; set; } = null!;

    public string Title { get; set; } = null!;

    // Only an enabled test is served; a visitor gets one of them at random.
    public bool IsActive { get; set; } = true;

    public string Json { get; set; } = null!;

    public DateTime UpdatedAt { get; set; }
}
