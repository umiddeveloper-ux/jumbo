using Jumbo.Services;
#if ANDROID
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Views;
using Microsoft.Maui.Platform;
using AGPaint = Android.Graphics.Paint;
using AGPath = Android.Graphics.Path;
using AGRectF = Android.Graphics.RectF;
#endif

namespace Jumbo.Services;

/// <summary>
/// One step of a spotlight hint: the element to point at (looked up when the step starts: it may not exist yet), the KEY of the text of the bubble (looked up when the step is shown, so the language of the moment is used) and whether
/// the element is something to TAP (a tap inside the light hole reaches the element itself and ends the hints) or only to LOOK at (a tap inside the
/// hole goes to the next step). <see cref="Ready"/> holds the step back until the page is in the right state (e.g. the cards have appeared).
/// </summary>
public record CoachStep(Func<VisualElement?> Target, string Text, bool Interactive = false, Func<bool>? Ready = null, Func<Microsoft.Maui.Graphics.Rect?>? Region = null, int ChildIndex = -1, Func<int>? Pick = null);

/// <summary>
/// The spotlight hints (coach marks): the screen gets a dark layer, only the element to tap stays light (a rounded hole with a ring) and a bubble with
/// Jumbo and a short text sits above or below it. Android draws it as a native view on top of the page (so that a tap INSIDE the hole reaches the real
/// element: the layer does not take that touch); elsewhere (Windows preview) nothing is shown. The number of times a hint was shown is kept on the device
/// (Preferences "hint.{id}.n"); the games show their hints the first three times.
/// </summary>
public static class CoachMarks
{
    public const int GameTimes = 3;                 // a game shows its hints for its first three questions
    public const int Once = 1;                      // the first steps (home, book, topic) point out the way once, they do not come back when the learner returns to the page

    private static bool _running;

    public static bool ShouldShow(string id, int max) => Preferences.Default.Get($"hint.{id}.n", 0) < max;

    private static void Count(string id) => Preferences.Default.Set($"hint.{id}.n", Preferences.Default.Get($"hint.{id}.n", 0) + 1);

    /// <summary>The hints of a page (id = the game or the page). They wait until <paramref name="ready"/> is true (the game has started), then run;
    /// <paramref name="force"/> (the "?" button) shows them again whatever the counter says. Nothing happens when another hint is on the screen.</summary>
    public static Task RunAsync(ContentPage page, string id, bool force, Func<bool> ready, params CoachStep[] steps) => RunCoreAsync(page, id, force, ready, null, Once, steps);

    /// <summary>
    /// The hints of a GAME: they are shown for the first three QUESTIONS of the game (counted on the device, so a learner who leaves after one question
    /// gets the other two next time): when the learner has answered and a new question comes (<paramref name="round"/> gives something that differs
    /// from question to question) the hints appear again, until three questions have had them. <paramref name="force"/> (the "?" button) shows them once.
    /// </summary>
    public static async Task RunRoundsAsync(ContentPage page, string id, bool force, Func<bool> ready, Func<object?> round, params CoachStep[] steps)
    {
        object? last = null;
        bool visible = true;                       // a window on top of the game (the "continue?" question, a dialog) hides the page only for a while
        void OnDisappearing(object? s, EventArgs e) => visible = false;
        void OnAppearing(object? s, EventArgs e) => visible = true;
        page.Disappearing += OnDisappearing;
        page.Appearing += OnAppearing;
        try
        {
            await RunCoreAsync(page, id, force, ready, () => last = round(), GameTimes, steps);
            while (!force && ShouldShow(id, GameTimes))
            {
                // wait for the next question while the page is on the screen (at most 5 minutes without one: the learner is not playing)
                int i = 0;
                for (; i < 1000 && page.Window is not null && (!visible || Equals(round(), last)); i++) await Task.Delay(300);
                if (i >= 1000 || page.Window is null) return;
                if (!await RunCoreAsync(page, id, false, ready, () => last = round(), GameTimes, steps)) return;
            }
        }
        finally { page.Disappearing -= OnDisappearing; page.Appearing -= OnAppearing; }
    }

    // true when the hints were shown (the first step was on the screen)
    private static async Task<bool> RunCoreAsync(ContentPage page, string id, bool force, Func<bool> ready, Action? onShown, int max, CoachStep[] steps)
    {
#if ANDROID
        if (!force && !ShouldShow(id, max)) return false;
        if (_running)
        {
            // the hint of the page we come from may still be on the screen (the new page appears before the old one disappears): end it first
            Dismiss();
            for (int i = 0; i < 20 && _running; i++) await Task.Delay(100);
            if (_running) return false;
        }
        _running = true;
        try
        {
            await JoIntroService.WaitUntilDoneAsync();                   // the first game opens the window about the JO first: the hints come after it
            // wait (at most 25 s) until the page shows what the hints point at
            // (the page has no window for a moment while it is being opened: that is no reason to give up)
            for (int i = 0; i < 80 && !(ready() && page.Window is not null); i++) await Task.Delay(300);
            if (!ready() || page.Window is null) return false;
            await Task.Delay(600);                                       // the layout and the entrance animations settle
            if (page.Window is null) return false;

            var done = new TaskCompletionSource();
            bool counted = false;
            void OnDisappearing(object? s, EventArgs e) => Dismiss();
            page.Disappearing += OnDisappearing;
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    var activity = Platform.CurrentActivity;
                    if (activity?.FindViewById(Android.Resource.Id.Content) is not ViewGroup root) { done.TrySetResult(); return; }
                    var view = new CoachView(activity, steps, () => { if (!counted) { counted = true; onShown?.Invoke(); if (!force) Count(id); } }, () => done.TrySetResult());
                    _current = view;
                    root.AddView(view, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
                    view.Begin();
                });
                await done.Task;
                return counted;
            }
            finally { page.Disappearing -= OnDisappearing; }
        }
        finally { _running = false; _current = null; }
#else
        await Task.CompletedTask;
        return false;
#endif
    }

    /// <summary>Ends the hints that are on the screen (the learner left the page, or answered).</summary>
    public static void Dismiss()
    {
#if ANDROID
        var view = _current;
        if (view is not null) MainThread.BeginInvokeOnMainThread(view.Finish);
#endif
    }

#if ANDROID
    private static CoachView? _current;

    private sealed class CoachView : Android.Views.View
    {
        private readonly CoachStep[] _steps;
        private readonly Action _shown;
        private readonly Action _finished;
        private readonly float _d;                                       // density
        private int _index = -1;
        private Android.Views.View? _target;                              // the native view of the element that is pointed at
        private bool _waiting = true;                                     // no step on the screen yet: nothing is drawn, touches go through
        private long _waitSince;
        private bool _ended;
        private AGRectF _hole = new();
        private StaticLayout? _text;
        private float _bubbleW, _bubbleH, _bubbleX, _bubbleY, _arrowX;
        private bool _bubbleAbove;
        private Bitmap? _head;
        private readonly AGPaint _dim = new(PaintFlags.AntiAlias) { Color = Android.Graphics.Color.Argb(190, 8, 14, 26) };
        private readonly AGPaint _ring = new(PaintFlags.AntiAlias);
        private readonly AGPaint _bubble = new(PaintFlags.AntiAlias);
        private readonly AGPaint _ok = new(PaintFlags.AntiAlias);
        private readonly TextPaint _textPaint = new(PaintFlags.AntiAlias);
        private string _okText = string.Empty;

        public CoachView(Context context, CoachStep[] steps, Action shown, Action finished) : base(context)
        {
            _steps = steps;
            _shown = shown;
            _finished = finished;
            _d = context.Resources!.DisplayMetrics!.Density;
            SetWillNotDraw(false);
            Clickable = false;
            _ring.SetStyle(AGPaint.Style.Stroke);
            _ring.StrokeWidth = 3 * _d;
            _okText = LocalizationManager.Get("Hint_Ok");
            try
            {
                int id = context.Resources.GetIdentifier("jumbo_head", "drawable", context.PackageName);
                if (id != 0)
                {
                    var opts = new BitmapFactory.Options { InSampleSize = 2 };
                    _head = BitmapFactory.DecodeResource(context.Resources, id, opts);
                }
            }
            catch { /* the bubble works without the picture */ }
        }

        public void Begin() { _waitSince = Environment.TickCount64; NextStep(); }

        // ── steps ────────────────────────────────────────────────────
        private void NextStep()
        {
            _index++;
            _target = null;
            _waiting = true;
            _waitSince = Environment.TickCount64;
            if (_index >= _steps.Length) { Finish(); return; }
            PostDelayed(Poll, 100);
        }

        // looks for the element of the step (and waits for its Ready); gives up on the step after 8 s
        private void Poll()
        {
            if (_ended) return;
            var step = _steps[_index];
            var native = step.Ready?.Invoke() == false ? null : (step.Target()?.Handler?.PlatformView as Android.Views.View);
            int child = step.Pick?.Invoke() ?? -1;        // the element to light inside the target (e.g. the right card of the list), or all of it
            if (child < 0) child = step.ChildIndex;
            if (native is ViewGroup group && child >= 0) native = group.ChildCount > child ? group.GetChildAt(child) : null;
            if (native is not null && native.IsShown && native.Width > 0 && native.Height > 0)
            {
                _target = native;
                _waiting = false;
                PrepareBubble(LocalizationManager.Get(step.Text));
                _shown();
                Invalidate();
                return;
            }
            PostDelayed(Poll, 250);
        }

        public void Finish()
        {
            if (_ended) return;
            _ended = true;
            (Parent as ViewGroup)?.RemoveView(this);
            _finished();
        }

        // ── layout of the bubble ──────────────────────────────────────
        private void PrepareBubble(string text)
        {
            float margin = 16 * _d;
            _bubbleW = Math.Min(Width - 2 * margin, 340 * _d);
            float headW = _head is null ? 0 : 52 * _d + 10 * _d;
            float textW = _bubbleW - 2 * 14 * _d - headW;
            bool dark = ThemePalette.Dark;
            _bubble.Color = dark ? Android.Graphics.Color.ParseColor("#26262C") : Android.Graphics.Color.White;
            _textPaint.Color = dark ? Android.Graphics.Color.ParseColor("#F2F2F4") : Android.Graphics.Color.ParseColor("#1B1B1F");
            _textPaint.TextSize = 16 * _d;
            _textPaint.SetTypeface(Typeface.DefaultBold);
            _ok.Color = ThemePalette.PrimaryText.ToPlatform();
            _ok.TextSize = 14 * _d;
            _ok.SetTypeface(Typeface.DefaultBold);
            _text = StaticLayout.Builder.Obtain(text, 0, text.Length, _textPaint, (int)textW).SetAlignment(Android.Text.Layout.Alignment.AlignNormal).Build();
            float contentH = Math.Max(_text.Height + 22 * _d, _head is null ? 0 : 56 * _d);
            _bubbleH = contentH + 2 * 12 * _d;
        }

        private bool MeasureHole()
        {
            if (_target is null || !_target.IsShown) return false;
            var a = new int[2]; var b = new int[2];
            _target.GetLocationOnScreen(a);
            GetLocationOnScreen(b);
            float pad = 8 * _d;
            _hole = new AGRectF(a[0] - b[0] - pad, a[1] - b[1] - pad, a[0] - b[0] + _target.Width + pad, a[1] - b[1] + _target.Height + pad);
            if (_steps[_index].Region?.Invoke() is { } region)
                _hole = new AGRectF(a[0] - b[0] + (float)region.X * _d - pad, a[1] - b[1] + (float)region.Y * _d - pad, a[0] - b[0] + (float)(region.X + region.Width) * _d + pad, a[1] - b[1] + (float)(region.Y + region.Height) * _d + pad);
            // a hole that is not on the screen (the element scrolled away) points at nothing
            if (_hole.Bottom < 0 || _hole.Top > Height || _hole.Right < 0 || _hole.Left > Width) return false;
            // a very tall element (a whole list) is lit only as far as the screen goes
            _hole.Top = Math.Max(_hole.Top, 4 * _d);
            _hole.Bottom = Math.Min(_hole.Bottom, Height - 4 * _d);

            float gap = 14 * _d + 10 * _d;                                // the arrow and the space round the hole
            float below = Height - _hole.Bottom, above = _hole.Top;
            _bubbleAbove = below < _bubbleH + gap + 12 * _d && above > below;
            _bubbleY = _bubbleAbove ? _hole.Top - gap - _bubbleH : _hole.Bottom + gap;
            _bubbleY = Math.Clamp(_bubbleY, 8 * _d, Math.Max(8 * _d, Height - _bubbleH - 8 * _d));
            float cx = (_hole.Left + _hole.Right) / 2;
            _bubbleX = Math.Clamp(cx - _bubbleW / 2, 16 * _d, Math.Max(16 * _d, Width - _bubbleW - 16 * _d));
            _arrowX = Math.Clamp(cx, _bubbleX + 28 * _d, _bubbleX + _bubbleW - 28 * _d);
            return true;
        }

        // ── drawing ───────────────────────────────────────────────────
        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas);
            if (_ended || _waiting) { PostInvalidateDelayed(200); return; }
            if (!MeasureHole()) { _waiting = true; _waitSince = Environment.TickCount64; PostDelayed(Poll, 200); return; }

            // the dark layer with the hole (even-odd: the rectangle of the screen minus the rounded hole)
            using (var path = new AGPath())
            {
                path.SetFillType(AGPath.FillType.EvenOdd!);
                path.AddRect(0, 0, Width, Height, AGPath.Direction.Cw!);
                path.AddRoundRect(_hole, 16 * _d, 16 * _d, AGPath.Direction.Cw!);
                canvas.DrawPath(path, _dim);
            }
            _ring.Color = ThemePalette.Primary.ToPlatform();
            canvas.DrawRoundRect(_hole, 16 * _d, 16 * _d, _ring);

            // the bubble with its arrow
            canvas.DrawRoundRect(new AGRectF(_bubbleX, _bubbleY, _bubbleX + _bubbleW, _bubbleY + _bubbleH), 20 * _d, 20 * _d, _bubble);
            using (var arrow = new AGPath())
            {
                float aw = 12 * _d, ah = 12 * _d;
                if (_bubbleAbove)
                {
                    float y = _bubbleY + _bubbleH;
                    arrow.MoveTo(_arrowX - aw, y - 1); arrow.LineTo(_arrowX, y + ah); arrow.LineTo(_arrowX + aw, y - 1);
                }
                else
                {
                    float y = _bubbleY;
                    arrow.MoveTo(_arrowX - aw, y + 1); arrow.LineTo(_arrowX, y - ah); arrow.LineTo(_arrowX + aw, y + 1);
                }
                arrow.Close();
                canvas.DrawPath(arrow, _bubble);
            }
            float x = _bubbleX + 14 * _d;
            if (_head is not null)
            {
                float hs = 52 * _d;
                canvas.DrawBitmap(_head, null, new AGRectF(x, _bubbleY + (_bubbleH - hs) / 2, x + hs, _bubbleY + (_bubbleH + hs) / 2), null);
                x += hs + 10 * _d;
            }
            if (_text is not null)
            {
                canvas.Save();
                canvas.Translate(x, _bubbleY + 12 * _d);
                _text.Draw(canvas);
                canvas.Restore();
                // "Got it": a tap anywhere in the dark goes to the next step
                canvas.DrawText(_okText + " ›", _bubbleX + _bubbleW - 14 * _d - _ok.MeasureText(_okText + " ›"), _bubbleY + _bubbleH - 10 * _d, _ok);
            }
            PostInvalidateDelayed(200);                                    // follows the element if it moves or scrolls
        }

        // ── touches ───────────────────────────────────────────────────
        public override bool DispatchTouchEvent(MotionEvent? e)
        {
            if (e is null || _ended || _waiting) return false;             // nothing is drawn: the page works as usual
            if (e.Action == MotionEventActions.Down)
            {
                bool inHole = _hole.Contains(e.GetX(), e.GetY());
                if (inHole && _steps[_index].Interactive)
                {
                    // the touch goes through to the element; the hints end a moment later (after the element has handled the tap)
                    PostDelayed(Finish, 350);
                    return false;
                }
                NextStep();                                                   // the dark area, the bubble, or a hole to look at: the next step
                return true;
            }
            return true;                                                      // the rest of that touch belongs to us
        }
    }
#endif
}
