// The draft of the level test (CEFR) lives in the browser (localStorage), not only on the server: when the connection drops,
// Blazor loses the page state (and a long break reloads the page), and every typed word would be lost. The draft is
//   { code, p, done, at, a: { "7": { c: 2, t: "word" } } }   (c = the chosen letter, t = the typed text, by question number)
// The words typed into the gaps and the letters picked in the lists are written here by the browser itself (the listener below), so they are kept
// even when the page cannot reach the server at that moment.
(function () {
    var KEY = 'lp-cefr-draft';
    var MAX_AGE = 12 * 3600 * 1000;

    function read() {
        try { var d = JSON.parse(localStorage.getItem(KEY)); return d && typeof d === 'object' ? d : null; } catch (e) { return null; }
    }
    function write(d) {
        try { d.at = Date.now(); localStorage.setItem(KEY, JSON.stringify(d)); } catch (e) { }
    }

    window.lpCefr = {
        load: function () { var d = read(); return d && d.at && Date.now() - d.at < MAX_AGE ? JSON.stringify(d) : null; },
        save: function (json) { try { write(JSON.parse(json)); } catch (e) { } },
        clear: function () { try { localStorage.removeItem(KEY); } catch (e) { } },
        // What the page shows right now (the gaps of the open part and its lists): {"7":{"t":"word"},"12":{"c":2}}
        dom: function () {
            var r = {};
            document.querySelectorAll('[data-cq]').forEach(function (el) {
                var n = el.getAttribute('data-cq');
                if (el.tagName === 'SELECT') { var v = parseInt(el.value, 10); if (v >= 0) r[n] = { c: v }; }
                else if (el.value && el.value.trim()) r[n] = { t: el.value };
            });
            return JSON.stringify(r);
        }
    };

    function onEdit(e) {
        var el = e.target;
        if (!el || !el.getAttribute) return;
        var n = el.getAttribute('data-cq');
        if (!n) return;
        var d = read();
        if (!d || !d.a) return;
        var a = d.a[n] || (d.a[n] = { c: -1 });
        if (el.tagName === 'SELECT') { var v = parseInt(el.value, 10); a.c = isNaN(v) ? -1 : v; }
        else a.t = el.value;
        write(d);
    }
    document.addEventListener('input', onEdit, true);
    document.addEventListener('change', onEdit, true);
})();
