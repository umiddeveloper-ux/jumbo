// The exam with typed words (ExamQuiz): what a Blazor Server page holds lives on the server, so words typed while the connection was down never
// arrived, and the timer (which runs on the server) then closed the set with empty answers. This file lets the page
//  - read what the answer fields really show (lpExam.state) and how long the connection was down (lostMs): the server takes the words
//    from the page and gives the lost time back;
//  - keep the typed words in the saved exam (localStorage "lp-exam-session", Inputs) by itself, so a reload after a lost connection brings them back.
(function () {
    var SESSION = 'lp-exam-session';
    var lost = 0, since = 0;

    function overlayUp() {
        var m = document.getElementById('components-reconnect-modal');
        return !!(m && m.shadowRoot && m.shadowRoot.querySelector('.components-reconnect-visible'));
    }
    function down() { return (typeof navigator.onLine === 'boolean' && !navigator.onLine) || overlayUp(); }

    setInterval(function () {
        var now = Date.now();
        if (down()) { if (!since) since = now; }
        else if (since) { lost += now - since; since = 0; }
    }, 500);

    function fields() { return Array.prototype.slice.call(document.querySelectorAll('.exam-quiz-input')); }

    window.lpExam = {
        // {"inputs":["word", ""...], "lostMs": 4200}; the counter of the lost time starts again
        state: function () {
            var now = Date.now();
            var total = lost + (since ? now - since : 0);
            lost = 0;
            if (since) since = now;
            return JSON.stringify({ inputs: fields().map(function (e) { return e.value; }), lostMs: total });
        },
        resetLost: function () { lost = 0; if (since) since = Date.now(); }
    };

    document.addEventListener('input', function (e) {
        var el = e.target;
        if (!el || !el.classList || !el.classList.contains('exam-quiz-input')) return;
        var idx = fields().indexOf(el);
        if (idx < 0) return;
        try {
            var s = JSON.parse(localStorage.getItem(SESSION));
            if (!s || !s.Inputs) return;
            while (s.Inputs.length <= idx) s.Inputs.push('');
            s.Inputs[idx] = el.value;
            localStorage.setItem(SESSION, JSON.stringify(s));
        } catch (x) { }
    }, true);
})();
