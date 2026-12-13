namespace Jumbo.Shared.Dtos;

// The learner (signed in) sends how many questions he got right in each of the 5 parts of the test (6, 8, 6, 9, 6 questions). The server
// checks the numbers and works out the stage (Jumbo.Shared.Cefr.Evaluate).
public class SavePlacementResultRequest
{
    public List<int> Parts { get; set; } = [];
}

// A stored attempt, as the learner sees it.
public class PlacementSavedDto
{
    public string Stage { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public int RecommendedBook { get; set; }
    public DateTime TakenAt { get; set; }

    // The right answers in all (0..35), and in each part. Attempts of the old test of blocks have no score (Score is null).
    public int? Score { get; set; }
    public int MaxScore { get; set; } = Cefr.MaxScore;
    public int[] Parts { get; set; } = [];
}

// GET api/placement/my: the latest attempt (null when none) and how many there are.
public class MyPlacementDto
{
    public PlacementSavedDto? Latest { get; set; }
    public int Count { get; set; }
}

// What a teacher sees next to a pupil: the stage of the latest attempt and when it was.
public class PlacementBadgeDto
{
    public string Stage { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public DateTime TakenAt { get; set; }
    public int? Score { get; set; }
    public int MaxScore { get; set; } = Cefr.MaxScore;
}

// The test in the admin list.
public class CefrTestAdminDto
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int Questions { get; set; }
}

// PUT api/admin/cefr/{code}: the test as JSON text (the shape of CefrTestDto); the admin edits it as text.
public class SaveCefrTestRequest
{
    public string Json { get; set; } = string.Empty;
}

public class CefrTestJsonDto
{
    public string Json { get; set; } = string.Empty;
}

// The answer of the API to a test that cannot be saved: what is wrong with it.
public class CefrProblemsDto
{
    public string Error { get; set; } = "BAD_TEST";
    public List<string> Problems { get; set; } = [];
}
