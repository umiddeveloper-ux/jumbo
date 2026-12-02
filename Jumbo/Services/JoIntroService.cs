using Jumbo.Pages;

namespace Jumbo.Services;

/// <summary>
/// The window that explains the JO the first time a learner enters a game: once per learner on this phone (a preference with the learner's number), only over one of
/// the five games, never over another window (the "continue the game" question comes first, then this). The spotlight hints of the game wait until it is closed
/// (<see cref="WaitUntilDoneAsync"/>, called by CoachMarks).
/// </summary>
public class JoIntroService
{
    private bool _busy;
    private CancellationTokenSource? _debounce;

    private static string Key => $"jo_intro_{UserSession.UserId}";

    /// <summary>The learner is signed in and has not seen the window yet.</summary>
    public static bool Pending => UserSession.IsRegistered && !Preferences.Default.Get(Key, false);

    private static bool OnAGamePage() => Shell.Current?.CurrentPage is FindMeGamePage or ListenGamePage or PhraseGamePage or SequenceGamePage or StepsGamePage;

    /// <summary>Check a little later (several triggers in a row make one check).</summary>
    public void CheckSoon(int delayMs = 700)
    {
        if (!Pending) return;
        _debounce?.Cancel();
        _debounce = new CancellationTokenSource();
        var token = _debounce.Token;
        _ = Task.Delay(delayMs, token).ContinueWith(t =>
        {
            if (!t.IsCanceled) MainThread.BeginInvokeOnMainThread(async () => await CheckAsync());
        });
    }

    public async Task CheckAsync(int attempt = 0)
    {
        if (_busy || !Pending || !OnAGamePage()) return;
        // another window is open (the question "continue the game?"): ask again in a moment
        if (Shell.Current?.Navigation.ModalStack.Count > 0)
        {
            if (attempt < 12) _ = Task.Delay(1200).ContinueWith(_ => MainThread.BeginInvokeOnMainThread(async () => await CheckAsync(attempt + 1)));
            return;
        }

        _busy = true;
        try
        {
            var page = new JoIntroPage(showLives: !(Application.Current?.Handler?.MauiContext?.Services.GetService<LivesService>()?.Unlimited ?? false));
            var nav = Shell.Current!.Navigation;
            await nav.PushModalAsync(page, animated: false);
            await page.Result;
            Preferences.Default.Set(Key, true);                 // seen (by the button or by the Back key)
            await nav.PopModalAsync(animated: false);
        }
        catch { /* the page changed while the window was open */ }
        finally { _busy = false; }
    }

    /// <summary>For the hints of a game: waits (at most a minute) while the window is still to be shown or open, so the two never overlap.</summary>
    public static async Task WaitUntilDoneAsync()
    {
        if (!OnAGamePage()) return;
        for (var i = 0; i < 120 && Pending; i++) await Task.Delay(500);
    }
}
