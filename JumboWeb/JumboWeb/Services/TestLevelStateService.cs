using Jumbo.Shared;

namespace JumboWeb.Services;

/// <summary>
/// The last level test (CEFR) the learner took: the test, his answers and the result, kept for the page of results (Scoped: one instance per connection).
/// </summary>
public class TestLevelStateService
{
    public CefrTestDto? Test { get; private set; }
    public Dictionary<int, CefrAnswer> Answers { get; private set; } = new();

    // The right answers in each of the 5 parts and in all.
    public int[] Parts { get; private set; } = [];
    public int Score => Parts.Sum();
    public PlacementResult? Result { get; private set; }

    public void SetResults(CefrTestDto test, Dictionary<int, CefrAnswer> answers)
    {
        Test = test;
        Answers = answers;
        Parts = test.Parts.Select(p => p.Questions.Count(q => Cefr.IsRight(q, answers.GetValueOrDefault(q.Number)))).ToArray();
        Result = Cefr.Evaluate(Score);
    }

    // The questions that were not answered right, with what the learner gave.
    public List<(CefrPartDto Part, CefrQuestionDto Question, CefrAnswer? Given)> Mistakes =>
        Test is null ? [] : Test.Parts.SelectMany(p => p.Questions.Select(q => (p, q, Answers.GetValueOrDefault(q.Number))))
            .Where(x => !Cefr.IsRight(x.q, x.Item3)).ToList();
}
