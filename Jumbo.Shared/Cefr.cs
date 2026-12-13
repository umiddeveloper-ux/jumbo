namespace Jumbo.Shared;

// The level test (CEFR): ONE test of 35 questions in 5 parts, reading only, built like a CEFR mock exam:
//   Part 1 (1-6)    one text, six gaps, ONE word in each (a word that is somewhere in the rest of the text)
//   Part 2 (7-14)   eight notices / flyers and ten statements A-J (each statement once, two are extra)
//   Part 3 (15-20)  six paragraphs and eight headings A-H (two are extra)
//   Part 4 (21-29)  a long text: 21-24 four options A-D, 25-29 true / false / no information
//   Part 5 (30-35)  a text: 30-33 fill the gap (one word and/or a number), 34-35 four options A-D
// The texts are our own (they live in the database, table cefr_tests, first set = the file Data/CefrTests.json of the API).

public static class CefrKind
{
    public const string Gaps = "gaps";            // the gaps are inside the paragraphs: {1} ... {6}
    public const string Notices = "notices";      // Notices + Options (statements)
    public const string Headings = "headings";    // Paragraphs + Options (headings)
    public const string Reading = "reading";      // Paragraphs + Groups of questions
}

public static class CefrType
{
    public const string Gap = "gap";              // the learner types a word; Accepted lists the right ones
    public const string Choice = "choice";        // Options (A-D), Answer = index
    public const string Tfni = "tfni";            // True / False / No information: Answer 0 / 1 / 2
    public const string Match = "match";          // Answer = index in the Options of the PART (statement or heading)
}

public class CefrTestDto
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<CefrPartDto> Parts { get; set; } = [];
}

public class CefrPartDto
{
    public int Number { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string? Title { get; set; }

    // The text. Gaps: a gap is written {n} (n = the number of the question). Headings: one entry per paragraph (the page numbers them I, II ...).
    public List<string> Paragraphs { get; set; } = [];

    // Notices: a flyer = a list of lines (the first is its heading), numbered by the question it belongs to.
    public List<CefrNoticeDto> Notices { get; set; } = [];

    // The statements (Notices) or the headings (Headings) the learner chooses from: shown as A, B, C ...
    public List<string> Options { get; set; } = [];

    // Questions in groups (a group has its own instruction, as "For questions 21-24, choose ..."). Gaps / Notices / Headings: one group.
    public List<CefrGroupDto> Groups { get; set; } = [];

    public IEnumerable<CefrQuestionDto> Questions => Groups.SelectMany(g => g.Questions);
}

public class CefrNoticeDto
{
    public int Number { get; set; }
    public List<string> Lines { get; set; } = [];
}

public class CefrGroupDto
{
    public string? Instructions { get; set; }
    public List<CefrQuestionDto> Questions { get; set; } = [];
}

public class CefrQuestionDto
{
    public int Number { get; set; }
    public string Type { get; set; } = string.Empty;

    // Choice / Tfni / Match: the statement. Gap: the sentence with {n} where the answer goes (Part 1 has the gaps in the paragraphs: empty here).
    public string Prompt { get; set; } = string.Empty;

    // Choice: the options (A, B, C, D).
    public List<string> Options { get; set; } = [];

    // Choice / Tfni / Match: the index of the right answer.
    public int Answer { get; set; }

    // Gap: every spelling that is right.
    public List<string> Accepted { get; set; } = [];
}

// What the learner did with one question: Choice = the index (-1: nothing), Text = what was typed (gaps).
public class CefrAnswer
{
    public int Choice { get; set; } = -1;
    public string? Text { get; set; }
}

public static class Cefr
{
    // The parts: how many questions each has (their sum is the maximum score).
    public static readonly int[] PartSizes = [6, 8, 6, 9, 6];
    public static readonly string[] PartKinds = [CefrKind.Gaps, CefrKind.Notices, CefrKind.Headings, CefrKind.Reading, CefrKind.Reading];
    public static int MaxScore => PartSizes.Sum();

    public static readonly string[] TfniLabels = ["True", "False", "No information"];

    public static string Letter(int index) => ((char)('A' + index)).ToString();

    public static bool IsRight(CefrQuestionDto q, CefrAnswer? a)
    {
        if (a is null) return false;
        if (q.Type == CefrType.Gap)
            return !string.IsNullOrWhiteSpace(a.Text) && q.Accepted.Any(w => WordMatch.TypedEquals(a.Text, w, 1));
        return a.Choice == q.Answer;
    }

    // The right answer as text, for the review.
    public static string RightAnswer(CefrPartDto part, CefrQuestionDto q) => q.Type switch
    {
        CefrType.Gap => q.Accepted.FirstOrDefault() ?? string.Empty,
        CefrType.Tfni => TfniLabels[Math.Clamp(q.Answer, 0, 2)],
        CefrType.Match => $"{Letter(q.Answer)}) {(q.Answer >= 0 && q.Answer < part.Options.Count ? part.Options[q.Answer] : string.Empty)}",
        _ => $"{Letter(q.Answer)}) {(q.Answer >= 0 && q.Answer < q.Options.Count ? q.Options[q.Answer] : string.Empty)}"
    };

    public static string GivenAnswer(CefrPartDto part, CefrQuestionDto q, CefrAnswer? a)
    {
        if (a is null) return string.Empty;
        if (q.Type == CefrType.Gap) return a.Text?.Trim() ?? string.Empty;
        if (a.Choice < 0) return string.Empty;
        return q.Type switch
        {
            CefrType.Tfni => a.Choice < 3 ? TfniLabels[a.Choice] : string.Empty,
            CefrType.Match => a.Choice < part.Options.Count ? $"{Letter(a.Choice)}) {part.Options[a.Choice]}" : string.Empty,
            _ => a.Choice < q.Options.Count ? $"{Letter(a.Choice)}) {q.Options[a.Choice]}" : string.Empty
        };
    }

    // What is wrong with a test (an empty list = it can be used). The same check serves the admin editor and the seeder.
    public static List<string> Validate(CefrTestDto t)
    {
        var p = new List<string>();
        if (string.IsNullOrWhiteSpace(t.Code) || t.Code.Length > 40) p.Add("code: 1-40 characters");
        if (string.IsNullOrWhiteSpace(t.Title) || t.Title.Length > 120) p.Add("title: 1-120 characters");
        if (t.Parts.Count != PartSizes.Length) { p.Add($"the test has {PartSizes.Length} parts, not {t.Parts.Count}"); return p; }

        var next = 1;
        for (var i = 0; i < t.Parts.Count; i++)
        {
            var part = t.Parts[i];
            var at = $"part {i + 1}";
            if (part.Number != i + 1) p.Add($"{at}: number must be {i + 1}");
            if (part.Kind != PartKinds[i]) p.Add($"{at}: kind must be \"{PartKinds[i]}\"");
            if (string.IsNullOrWhiteSpace(part.Instructions)) p.Add($"{at}: instructions are empty");
            var qs = part.Questions.ToList();
            if (qs.Count != PartSizes[i]) p.Add($"{at}: {PartSizes[i]} questions are needed, there are {qs.Count}");
            if (part.Paragraphs.Count == 0 && part.Kind != CefrKind.Notices) p.Add($"{at}: no text");
            if (part.Paragraphs.Any(string.IsNullOrWhiteSpace)) p.Add($"{at}: an empty paragraph");

            foreach (var q in qs)
            {
                var qa = $"{at}, question {q.Number}";
                if (q.Number != next) p.Add($"{at}: question numbers must run 1..{MaxScore} in order (found {q.Number}, expected {next})");
                next = q.Number + 1;
                switch (q.Type)
                {
                    case CefrType.Gap:
                        if (q.Accepted.Count == 0 || q.Accepted.Any(string.IsNullOrWhiteSpace)) p.Add($"{qa}: the right words are missing");
                        var marker = "{" + q.Number + "}";
                        var inText = part.Kind == CefrKind.Gaps ? part.Paragraphs.Any(x => x.Contains(marker)) : q.Prompt.Contains(marker);
                        if (!inText) p.Add($"{qa}: the gap {marker} is not in the text");
                        break;
                    case CefrType.Choice:
                        if (string.IsNullOrWhiteSpace(q.Prompt)) p.Add($"{qa}: the question is empty");
                        if (q.Options.Count != 4 || q.Options.Any(string.IsNullOrWhiteSpace)) p.Add($"{qa}: 4 options are needed");
                        if (q.Answer < 0 || q.Answer >= q.Options.Count) p.Add($"{qa}: the answer is not one of the options");
                        break;
                    case CefrType.Tfni:
                        if (string.IsNullOrWhiteSpace(q.Prompt)) p.Add($"{qa}: the statement is empty");
                        if (q.Answer is < 0 or > 2) p.Add($"{qa}: the answer must be 0 (true), 1 (false) or 2 (no information)");
                        break;
                    case CefrType.Match:
                        if (q.Answer < 0 || q.Answer >= part.Options.Count) p.Add($"{qa}: the answer is not one of the statements / headings");
                        break;
                    default:
                        p.Add($"{qa}: unknown type \"{q.Type}\"");
                        break;
                }
            }

            switch (part.Kind)
            {
                case CefrKind.Gaps when qs.Any(q => q.Type != CefrType.Gap):
                    p.Add($"{at}: only gaps"); break;
                case CefrKind.Notices:
                    if (part.Notices.Count != PartSizes[i]) p.Add($"{at}: {PartSizes[i]} notices are needed, there are {part.Notices.Count}");
                    if (part.Notices.Any(n => n.Lines.Count == 0 || n.Lines.Any(string.IsNullOrWhiteSpace))) p.Add($"{at}: a notice has no text");
                    if (!part.Notices.Select(n => n.Number).OrderBy(x => x).SequenceEqual(qs.Select(q => q.Number).OrderBy(x => x))) p.Add($"{at}: the notices must carry the numbers of the questions");
                    goto case CefrKind.Headings;
                case CefrKind.Headings:
                    if (qs.Any(q => q.Type != CefrType.Match)) p.Add($"{at}: only matching questions");
                    if (part.Options.Count < qs.Count + 1 || part.Options.Count > 26 || part.Options.Any(string.IsNullOrWhiteSpace)) p.Add($"{at}: needs more statements / headings than questions (and no empty one)");
                    if (qs.Select(q => q.Answer).Distinct().Count() != qs.Count) p.Add($"{at}: each statement / heading may be the answer only once");
                    if (part.Kind == CefrKind.Headings && part.Paragraphs.Count != qs.Count) p.Add($"{at}: one paragraph for each question");
                    break;
            }
        }
        return p;
    }

    // ───────────── the result ─────────────

    // The score (0..35) → stage. Part 1 is easy (A2), the last two parts are B2-C1, so the stage follows the number of right answers.
    // Guessing alone gives about 5 points (the options of the test and the matching), so "starter" covers 0-6.
    private static readonly (int From, string Stage, string Level, int Book)[] Table =
    [
        (0, "starter", "A1", 1), (7, "a1", "A1", 1), (11, "a1plus", "A1", 3), (15, "a2", "A2", 4), (19, "a2plus", "A2", 6),
        (23, "b1", "B1", 7), (27, "b1plus", "B1", 9), (30, "b2", "B2", 10), (33, "b2plus", "B2", 10)
    ];

    public static PlacementResult Evaluate(int score)
    {
        score = Math.Clamp(score, 0, MaxScore);
        var row = Table.Last(r => score >= r.From);
        return new(row.Stage, row.Level, row.Book);
    }

    // The scores per part are valid when each part is within its size.
    public static bool ValidParts(IReadOnlyList<int>? parts) =>
        parts is not null && parts.Count == PartSizes.Length && parts.Select((s, i) => s >= 0 && s <= PartSizes[i]).All(x => x);
}
