(function () {
    "use strict";

    // Covers what must not reach the film, in the page itself, so the raw pixels never leave the
    // browser: the screencast, a screenshot for the guide and an inset all see the cover.
    //
    // Deterministic: it covers what it is told — elements tagged by the recorder, CSS selectors, text
    // matching a pattern, fixed rectangles — and reads no pixels. The covers are measured again before
    // every paint (requestAnimationFrame runs before the browser paints a frame), and the list of
    // matches is rebuilt whenever the document changes, so text that appears is covered in the frame
    // it first appears in.
    //
    // No libraries, by design — this is injected into an application that never asked for it.

    if (window.__cuelineRedact) return;

    var LAYER = "cueline-redact";

    // Above the spotlight (2147482900), so a lit element's data stays covered; below the cursor
    // (2147483000), so the viewer still sees what is being pointed at; and well below the
    // clapperboard (2147483647), which has to fill the screen.
    var Z_INDEX = 2147482950;

    // A cover a little larger than what it covers, so antialiased edges of the text do not show.
    var PAD = 2;

    var TAG = "data-cueline-redact";

    var config = { style: "box", color: "#111111", selectors: [], patterns: [], areas: [] };
    var expressions = [];
    var refused = [];
    var layer = null;
    var covers = [];
    var dirty = true;
    var textHits = [];
    var fieldHits = [];
    var seen = new Set();
    var running = false;
    var observer = null;

    function configure(more) {
        if (!more) return;

        if (more.style) config.style = more.style;
        if (more.color) config.color = more.color;

        add(config.selectors, more.selectors);
        add(config.patterns, more.patterns);

        (more.areas || []).forEach(function (a) { config.areas.push(a); });

        refused = [];
        expressions = config.patterns.map(function (p) {
            try { return new RegExp(p, "g"); } catch (e) { refused.push(p); return null; }
        }).filter(Boolean);

        dirty = true;
        start();
    }

    function add(list, values) {
        (values || []).forEach(function (v) {
            if (list.indexOf(v) < 0) list.push(v);
        });
    }

    function start() {
        if (running) return;

        running = true;

        if (window.MutationObserver) {
            observer = new MutationObserver(function (records) {
                for (var i = 0; i < records.length; i++) {
                    if (!layer || !layer.contains(records[i].target)) { dirty = true; return; }
                }
            });

            watch();
        }

        // Typing into a field changes its value, not the document.
        document.addEventListener("input", function () { dirty = true; }, true);

        requestAnimationFrame(frame);
    }

    // The document element exists from the start, even in an init script, so the observer can watch it
    // before the page has parsed anything.
    function watch() {
        if (!observer || !document.documentElement) return;

        observer.observe(document.documentElement, { subtree: true, childList: true, characterData: true });
    }

    function frame() {
        try { update(); } catch (e) { /* a cover that fails one frame is tried again the next */ }

        requestAnimationFrame(frame);
    }

    // Everything covered right now, as rectangles in the viewport.
    function update() {
        ensureLayer();

        if (dirty) {
            dirty = false;
            textHits = findText();
        }

        // Every frame: a value set by the application's own script changes no attribute and fires no
        // event, and fields are few.
        fieldHits = findFields();

        var rects = [];

        elements().forEach(function (el) {
            if (layer.contains(el)) return;

            if (place(rects, el.getBoundingClientRect())) note("e:" + path(el));
        });

        fieldHits.forEach(function (hit) {
            if (!hit.el.isConnected) return;

            if (place(rects, hit.el.getBoundingClientRect())) note("f:" + path(hit.el));
        });

        textHits.forEach(function (hit) {
            if (!hit.range.startContainer.isConnected) return;

            var list = hit.range.getClientRects(), drawn = false;

            for (var i = 0; i < list.length; i++)
                drawn = place(rects, list[i]) || drawn;

            if (drawn) note("t:" + hit.key);
        });

        config.areas.forEach(function (a) {
            rects.push({ left: a.x, top: a.y, width: a.width, height: a.height });
        });

        draw(rects);

        return seen.size;
    }

    function elements() {
        var query = "[" + TAG + "]";

        config.selectors.forEach(function (s) {
            try {
                document.querySelector(s);
                query += "," + s;
            } catch (e) { /* a selector the page cannot read covers nothing rather than nothing at all */ }
        });

        return Array.prototype.slice.call(document.querySelectorAll(query));
    }

    function findText() {
        var hits = [];

        if (!expressions.length || !document.body) return hits;

        var walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT, {
            acceptNode: function (node) {
                var parent = node.parentElement;

                if (!parent || (layer && layer.contains(parent))) return NodeFilter.FILTER_REJECT;
                if (/^(SCRIPT|STYLE|NOSCRIPT|TEMPLATE)$/.test(parent.tagName)) return NodeFilter.FILTER_REJECT;

                return node.nodeValue && node.nodeValue.trim() ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_REJECT;
            },
        });

        var node;

        while ((node = walker.nextNode())) {
            var n = 0;

            expressions.forEach(function (re) {
                re.lastIndex = 0;

                var m;

                while ((m = re.exec(node.nodeValue)) !== null) {
                    if (!m[0].length) { re.lastIndex++; continue; }

                    var range = document.createRange();

                    range.setStart(node, m.index);
                    range.setEnd(node, m.index + m[0].length);

                    hits.push({ range: range, key: path(node.parentElement) + "#" + (n++) });
                }
            });
        }

        return hits;
    }

    // A value typed or filled into a field is not text in the document, so it is looked for apart.
    function findFields() {
        var hits = [];

        if (!expressions.length) return hits;

        var fields = document.querySelectorAll("input, textarea");

        for (var i = 0; i < fields.length; i++) {
            var value = fields[i].value;

            if (!value) continue;

            for (var j = 0; j < expressions.length; j++) {
                expressions[j].lastIndex = 0;

                if (expressions[j].test(value)) { hits.push({ el: fields[i] }); break; }
            }
        }

        return hits;
    }

    // Counted as a covered place only when a cover was actually drawn for it.
    function place(rects, r) {
        if (!r || r.width <= 0 || r.height <= 0) return false;
        if (r.bottom < 0 || r.right < 0 || r.top > innerHeight || r.left > innerWidth) return false;

        rects.push({ left: r.left - PAD, top: r.top - PAD, width: r.width + 2 * PAD, height: r.height + 2 * PAD });

        return true;
    }

    function ensureLayer() {
        if (layer && layer.isConnected) return;

        // On the document element rather than the body: an application that replaces its body
        // wholesale would otherwise take the covers with it.
        layer = document.createElement("div");
        layer.id = LAYER;
        layer.setAttribute("aria-hidden", "true");
        layer.style.cssText = "position:fixed;left:0;top:0;width:0;height:0;pointer-events:none;z-index:" + Z_INDEX + ";";
        (document.documentElement || document).appendChild(layer);
        covers = [];
        watch();
    }

    function draw(rects) {
        while (covers.length < rects.length) {
            var cover = document.createElement("div");

            layer.appendChild(cover);
            covers.push(cover);
        }

        for (var i = 0; i < covers.length; i++) {
            var c = covers[i];

            if (i >= rects.length) { c.style.display = "none"; continue; }

            var r = rects[i];

            c.style.cssText =
                "position:fixed;pointer-events:none;border-radius:3px;display:block;" +
                "left:" + r.left + "px;top:" + r.top + "px;width:" + r.width + "px;height:" + r.height + "px;" +
                (config.style === "blur"
                    ? "backdrop-filter:blur(14px) saturate(.4);-webkit-backdrop-filter:blur(14px) saturate(.4);background:" + tint(config.color) + ";"
                    : "background:" + config.color + ";");
        }
    }

    // The blur's tint: the colour, mostly transparent, so the shape stays and the content goes.
    function tint(color) {
        var hex = (color || "#111111").replace("#", "");
        var r = parseInt(hex.substr(0, 2), 16), g = parseInt(hex.substr(2, 2), 16), b = parseInt(hex.substr(4, 2), 16);

        return "rgba(" + r + "," + g + "," + b + ",.35)";
    }

    // Where an element is in the document, the same each time it is drawn — what makes one covered
    // place count once, however many frames and steps it stays covered for.
    function path(el) {
        var parts = [];

        while (el && el.nodeType === 1 && el !== document.documentElement) {
            var i = 1, sibling = el;

            while ((sibling = sibling.previousElementSibling)) {
                if (sibling.tagName === el.tagName) i++;
            }

            parts.unshift(el.tagName.toLowerCase() + ":" + i);
            el = el.parentElement;
        }

        return location.pathname + " " + parts.join("/");
    }

    function note(key) {
        if (seen.has(key)) return;

        seen.add(key);

        if (typeof window.__cuelineRedacted === "function") {
            try { window.__cuelineRedacted(key); } catch (e) { /* the count is a report, never a reason to stop */ }
        }
    }

    window.__cuelineRedact = {
        configure: configure,

        // Elements the recorder found with a locator. Tagged rather than remembered, so the page keeps
        // covering them between the recorder's visits — and loses the tag only with the element.
        tag: function (els) {
            (els || []).forEach(function (el) {
                if (el && el.setAttribute && !el.hasAttribute(TAG)) el.setAttribute(TAG, "");
            });

            return (els || []).length;
        },

        // Brings every cover up to date now, without waiting for the next frame — before a picture.
        update: function () { dirty = true; return update(); },

        count: function () { return seen.size; },

        // Patterns this page could not compile, so the recorder can refuse them aloud.
        refused: function () { return refused.slice(); },
    };
})();
