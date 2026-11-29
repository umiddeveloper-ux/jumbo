using Jumbo.ApiClient;
using Jumbo.Pages;

namespace Jumbo.Services;

/// <summary>
/// The "welcome back" window: once per start of the app, when a signed-in learner who has started learning is on the home page or on the page
/// of a book (never over a game, an exam, a test or the other pages), it tells the language, how much of the course is learned and which
/// book the learner is in. The numbers come from the server (api/progress/summary: 204 for teachers, so nothing shows for them). A failure to
/// get them shows nothing, never an error. The same rules as the website's dialog (once per browser session there).
/// </summary>
public class WelcomeService(LpApiClient api)
{
    private static readonly TimeSpan SettleAfterStart = TimeSpan.FromSeconds(4);
    private static readonly DateTime Started = DateTime.UtcNow;

    private bool _done;          // decided for this start of the app (shown, or nothing to show)
    private bool _busy;
    private CancellationTokenSource? _debounce;

    /// <summary>Check a little later (several triggers in a row make one request).</summary>
    public void CheckSoon(int delayMs = 1800)
    {
        if (_done) return;
        _debounce?.Cancel();
        _debounce = new CancellationTokenSource();
        var token = _debounce.Token;
        _ = Task.Delay(delayMs, token).ContinueWith(t =>
        {
            if (!t.IsCanceled) MainThread.BeginInvokeOnMainThread(async () => await CheckAsync());
        });
    }

    private static bool OnALandingPage() => Shell.Current?.CurrentPage is MainPage or BookPage;

    public async Task CheckAsync()
    {
        if (_done || _busy || !UserSession.IsRegistered) return;
        if (!OnALandingPage()) return;                                  // the next page change asks again
        var sinceStart = DateTime.UtcNow - Started;
        if (sinceStart < SettleAfterStart) { CheckSoon((int)(SettleAfterStart - sinceStart).TotalMilliseconds + 300); return; }

        _busy = true;
        try
        {
            var page0 = Shell.Current?.CurrentPage;
            await Task.Delay(900);                                      // the app may open the road of a book by itself at the start: wait until the page stays
            if (!ReferenceEquals(page0, Shell.Current?.CurrentPage) || !OnALandingPage()) return;

            Jumbo.Shared.Dtos.LearningSummaryDto? summary;
            string firstName = string.Empty;
            try
            {
                summary = await api.GetLearningSummaryAsync();
                if (summary is { HasStarted: true }) firstName = (await api.GetCurrentUserAsync())?.FirstName ?? string.Empty;
            }
            catch { return; }                                           // a greeting is never worth breaking the app
            _done = true;
            if (summary is not { HasStarted: true }) return;           // nothing learned yet (or no answer): no window

            // it may only open over a landing page that nothing else covers (an award window, a game)
            if (!OnALandingPage() || Shell.Current?.Navigation.ModalStack.Count > 0) { _done = false; return; }

            var nav = Shell.Current!.Navigation;
            var page = new WelcomeBackPage(summary, firstName);
            await nav.PushModalAsync(page, animated: false);
            await page.Result;
            await nav.PopModalAsync(animated: false);
        }
        catch { /* the page changed while the window was open */ }
        finally { _busy = false; }
    }
}
