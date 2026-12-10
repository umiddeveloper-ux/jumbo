namespace JumboWeb.Services;

// The check that opens a book: three games (Find, Listen, Build the phrase) played over the words of ALL topics of the previous book.
// The games are the ordinary topic games; with "?gate=N" in their address they take the words from book N - 1, report the win here
// instead of marking a topic, and lead back to the check page. The steps passed live as long as the circuit does.
// Every study language is a course of its own: the steps passed in English do not count in Russian (the key has the course of the language studied now).
public class BookGateService(UserPreferencesService prefs)
{
    public const int Steps = 3;

    private readonly Dictionary<(int Course, int Target), HashSet<int>> _passed = new();

    private (int Course, int Target) Key(int target) => (Jumbo.Shared.Languages.Course(prefs.StudyLangId), target);

    public int PassedCount(int target) => _passed.TryGetValue(Key(target), out var set) ? set.Count : 0;

    public bool IsPassed(int target, int step) => _passed.TryGetValue(Key(target), out var set) && set.Contains(step);

    public void Pass(int target, int step)
    {
        if (!_passed.TryGetValue(Key(target), out var set)) _passed[Key(target)] = set = new HashSet<int>();
        set.Add(step);
    }

    public void Reset(int target) => _passed.Remove(Key(target));

    public static string GateUrl(int target) => $"/little-polyglot/unlock/{target}";

    // Step 1: Find, 2: Listen, 3: Build the phrase - the same three games as the topics of the snake. The topic id in the address is 0: the words come from the book.
    public static string StepUrl(int step, int target) => step switch
    {
        1 => $"/little-polyglot/games/findme/0?gate={target}",
        2 => $"/little-polyglot/games/listen/0?gate={target}",
        _ => $"/little-polyglot/games/phrase/0?gate={target}"
    };
}
