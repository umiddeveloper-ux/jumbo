using System.Text.Json;
using Jumbo.Shared;

namespace JumboWeb.Services;

/// <summary>
/// The draft of the level test kept in the browser (wwwroot/cefr-draft.js): the test code, the open part and the answers given so far.
/// It outlives a lost connection, a reload of the page and a step back to the start page.
/// </summary>
public class CefrDraft
{
    public string Code { get; set; } = string.Empty;
    public int P { get; set; }
    public bool Done { get; set; }
    public Dictionary<string, DraftAnswer> A { get; set; } = new();

    public class DraftAnswer
    {
        public int C { get; set; } = -1;
        public string? T { get; set; }
    }

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static CefrDraft? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var d = JsonSerializer.Deserialize<CefrDraft>(json, Options);
            return d is null || string.IsNullOrWhiteSpace(d.Code) ? null : d;
        }
        catch { return null; }
    }

    public static string Serialize(string code, int part, bool done, IReadOnlyDictionary<int, CefrAnswer> answers) =>
        JsonSerializer.Serialize(new CefrDraft
        {
            Code = code,
            P = part,
            Done = done,
            A = answers.ToDictionary(x => x.Key.ToString(), x => new DraftAnswer { C = x.Value.Choice, T = x.Value.Text })
        }, Options);

    /// <summary>The questions that have an answer in the draft.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int Answered => A.Values.Count(a => a.C >= 0 || !string.IsNullOrWhiteSpace(a.T));

    public Dictionary<int, CefrAnswer> ToAnswers()
    {
        var r = new Dictionary<int, CefrAnswer>();
        foreach (var (key, a) in A)
            if (int.TryParse(key, out var n)) r[n] = new CefrAnswer { Choice = a.C, Text = a.T };
        return r;
    }
}
