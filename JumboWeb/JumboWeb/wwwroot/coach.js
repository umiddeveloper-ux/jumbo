/* Spotlight hints ("coach marks"): the page goes dark, only the element the learner has to tap stays light, a bubble with Jumbo's head says what to do.
   API (the Blazor component CoachHint calls it, see Components/Shared/CoachHint.razor):
     lp.coach.show({ id, max, force, tiger, ok, steps: [{ selector, text, first, until, wait }] })  -> true when the hints were shown
         id      name of this set of hints; localStorage key "lp.hint.<id>" counts how many times it was shown
         max     show only while the count is below max (0 = no limit); force = true ignores the count (the "?" button) and does not count
         tiger   address of Jumbo's head picture, ok = the text of the small "Got it" button
         steps   one spotlight each: selector (all the matches are lit together, "first": only the first one), text,
                 until (a selector: the step ends by itself when this element appears), wait (the step stays hidden until its element exists)
     lp.coach.dismiss()   ends the hints at once
     lp.coach.canShow(id, max)
   A click INSIDE the lit hole reaches the real element (the dark layer is made of four blockers round the hole) and ends the hints; a click on the dark
   part or on the bubble goes to the next step; Esc ends; a change of the address ends. The hints never take the focus. */
(function () {
    window.lp = window.lp || {};
    var PAD = 8, S = null;

    function get(key) { try { return parseInt(localStorage.getItem(key) || "0", 10) || 0; } catch (e) { return 0; } }
    function put(key, v) { try { localStorage.setItem(key, String(v)); } catch (e) { } }
    function el(tag, cls) { var e = document.createElement(tag); if (cls) e.className = cls; return e; }

    // the visible elements of a step
    function found(step) {
        var list = [];
        try { list = Array.prototype.slice.call(document.querySelectorAll(step.selector)); } catch (e) { }
        list = list.filter(function (e) { var r = e.getBoundingClientRect(); return r.width > 0 && r.height > 0; });
        return step.first ? list.slice(0, 1) : list;
    }

    // the rectangle round all of them
    function union(list) {
        var l = 1e9, t = 1e9, r = -1e9, b = -1e9;
        list.forEach(function (e) { var q = e.getBoundingClientRect(); l = Math.min(l, q.left); t = Math.min(t, q.top); r = Math.max(r, q.right); b = Math.max(b, q.bottom); });
        return { left: l, top: t, right: r, bottom: b };
    }

    function build(o) {
        var root = el("div", "cm"); root.setAttribute("data-coach", o.id);
        // ONE dark layer over the whole screen with a rounded hole cut out by clip-path: a clip-path also takes the hole out of the hit test, so a click in the hole
        // goes to the element under it; a click on the dark part goes to the next step
        var dim = el("div", "cm-dim"); dim.addEventListener("click", function () { next(); }); root.appendChild(dim);
        var ring = el("div", "cm-ring");
        var bubble = el("div", "cm-bubble"); bubble.setAttribute("role", "status"); bubble.setAttribute("aria-live", "polite");
        var img = el("img", "cm-tiger"); img.alt = ""; img.draggable = false; if (o.tiger) img.src = o.tiger; else img.style.display = "none";
        var text = el("div", "cm-text");
        var ok = el("button", "cm-ok"); ok.type = "button"; ok.tabIndex = -1; ok.textContent = o.ok || "OK";
        ok.addEventListener("click", function (e) { e.stopPropagation(); next(); });
        var arrow = el("i", "cm-arrow");
        bubble.addEventListener("click", function () { next(); });
        bubble.appendChild(img); bubble.appendChild(text); bubble.appendChild(ok); bubble.appendChild(arrow);
        root.appendChild(ring); root.appendChild(bubble);
        document.body.appendChild(root);
        return { root: root, dim: dim, ring: ring, bubble: bubble, text: text, arrow: arrow };
    }

    // the hole, the ring and the bubble for the current step
    function layout(list) {
        var vw = window.innerWidth, vh = window.innerHeight;
        var u = union(list);
        var hole = {
            left: Math.max(0, u.left - PAD), top: Math.max(0, u.top - PAD),
            right: Math.min(vw, u.right + PAD), bottom: Math.min(vh, u.bottom + PAD)
        };
        S.hole = hole;
        function set(e, l, t, w, h) { e.style.left = l + "px"; e.style.top = t + "px"; e.style.width = Math.max(0, w) + "px"; e.style.height = Math.max(0, h) + "px"; }
        var x = hole.left, y = hole.top, w = hole.right - hole.left, h = hole.bottom - hole.top, r = Math.min(12, w / 2, h / 2);
        S.ui.dim.style.clipPath = 'path(evenodd, "M0 0H' + vw + 'V' + vh + 'H0Z M' + (x + r) + ' ' + y + 'H' + (x + w - r) + 'A' + r + ' ' + r + ' 0 0 1 ' + (x + w) + ' ' + (y + r)
            + 'V' + (y + h - r) + 'A' + r + ' ' + r + ' 0 0 1 ' + (x + w - r) + ' ' + (y + h) + 'H' + (x + r) + 'A' + r + ' ' + r + ' 0 0 1 ' + x + ' ' + (y + h - r)
            + 'V' + (y + r) + 'A' + r + ' ' + r + ' 0 0 1 ' + (x + r) + ' ' + y + 'Z")';
        set(S.ui.ring, hole.left, hole.top, hole.right - hole.left, hole.bottom - hole.top);

        // the bubble goes on the side with more room; its arrow points to the middle of the hole
        var bub = S.ui.bubble;
        bub.style.maxWidth = Math.min(340, vw - 24) + "px";
        bub.style.left = "0px"; bub.style.top = "0px";          // measured at its natural width (a position near the edge would squeeze it)
        var bw = bub.offsetWidth, bh = bub.offsetHeight;
        var below = vh - hole.bottom, above = hole.top, top, arrowDir;
        if (below >= bh + 18 || (below >= above && below >= 60)) { top = hole.bottom + 14; arrowDir = "up"; }
        else if (above >= bh + 18) { top = hole.top - bh - 14; arrowDir = "down"; }
        else { top = Math.max(10, Math.min(vh - bh - 10, hole.bottom - bh - 12)); arrowDir = ""; }       // no room round the hole: over its lower part
        top = Math.max(8, Math.min(vh - bh - 8, top));
        var cx = (hole.left + hole.right) / 2;
        var left = Math.max(12, Math.min(vw - bw - 12, cx - bw / 2));
        bub.style.left = left + "px"; bub.style.top = top + "px";
        S.ui.arrow.className = "cm-arrow" + (arrowDir ? " " + arrowDir : "");
        S.ui.arrow.style.left = Math.max(18, Math.min(bw - 18, cx - left)) + "px";
    }

    function startStep(i) {
        S.i = i; S.missing = 0; S.shown = false; S.waitSince = Date.now();
        var step = S.o.steps[i];
        S.ui.text.textContent = step.text || "";
        S.ui.root.style.display = "none";
        // a lit element that is out of the screen is scrolled to the middle (once)
        var list = found(step);
        if (list.length) {
            var r = list[0].getBoundingClientRect();
            if (r.height < window.innerHeight * 0.9 && (r.top < 56 || r.bottom > window.innerHeight - 16)) { try { list[0].scrollIntoView({ block: "center" }); } catch (e) { } }
        }
        tick();
    }

    function next() {
        if (!S) return;
        if (S.i + 1 >= S.o.steps.length) end(); else startStep(S.i + 1);
    }

    function end() {
        if (!S) return;
        clearInterval(S.timer);
        document.removeEventListener("pointerdown", S.onDown, true);
        document.removeEventListener("keydown", S.onKey, true);
        window.removeEventListener("resize", S.onResize);
        if (S.ui && S.ui.root && S.ui.root.parentNode) S.ui.root.parentNode.removeChild(S.ui.root);
        S = null;
    }

    function tick() {
        if (!S) return;
        if (location.pathname + location.search !== S.where) { end(); return; }       // the learner went to another page
        var step = S.o.steps[S.i];
        if (step.until && document.querySelector(step.until)) { next(); return; }       // what the step was about has come: the next one
        var list = found(step);
        if (!list.length) {
            S.ui.root.style.display = "none";
            if (step.wait) { if (Date.now() - S.waitSince > 60000) end(); }
            else if (++S.missing > 8) next();                                           // the element is not there (any more): skip the step
            return;
        }
        S.missing = 0;
        S.ui.root.style.display = "block";          // shown first: the bubble is measured
        layout(list);
        if (!S.shown) {
            S.shown = true;
            if (!S.o.force && !S.counted) { S.counted = true; put("lp.hint." + S.o.id, get("lp.hint." + S.o.id) + 1); }     // counted when it really showed
        }
    }

    window.lp.coach = {
        canShow: function (id, max) { return !max || get("lp.hint." + id) < max; },
        dismiss: function () { end(); },
        show: function (o) {
            end();
            if (!o || !o.steps || !o.steps.length) return false;
            if (!o.force && !this.canShow(o.id, o.max)) return false;
            S = { o: o, i: 0, where: location.pathname + location.search, counted: false };
            S.ui = build(o);
            // a click in the lit hole is a real click on the element: it only ends the hints (the event goes on)
            S.onDown = function (e) {
                if (!S || !S.hole) return;
                if (S.ui.root.contains(e.target)) return;
                var h = S.hole;
                if (e.clientX >= h.left && e.clientX <= h.right && e.clientY >= h.top && e.clientY <= h.bottom) setTimeout(end, 0);
            };
            S.onKey = function (e) { if (e.key === "Escape") end(); };
            S.onResize = function () { tick(); };
            document.addEventListener("pointerdown", S.onDown, true);
            document.addEventListener("keydown", S.onKey, true);
            window.addEventListener("resize", S.onResize);
            S.timer = setInterval(tick, 250);
            startStep(0);
            return true;
        }
    };
})();
