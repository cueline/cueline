(function () {
    "use strict";

    // Covers what must not reach the film, in the page itself, so the raw pixels never leave the
    // browser: the screencast, a screenshot for the guide and an inset all see the cover.
    //
    // Deterministic: it covers what it is told — elements tagged by the recorder, CSS selectors, text
    // matching a pattern, fixed rectangles — and reads no pixels. The covers are measured again before
    // every paint (requestAnimationFrame runs before the browser paints a frame) and at once when the
    // document changes, so text that appears is covered before it is painted.
    //
    // No libraries, by design — this is injected into an application that never asked for it.

    if (window.__cuelineRedact) return;

    var LAYER = "cueline-redact";

    // Above the spotlight (2147482900), so a lit element's data stays covered; below the cursor
    // (2147483000), so the viewer still sees what is being pointed at; and well below the
    // clapperboard (2147483647), which has to fill the screen.
    //
    // No z-index reaches over the browser's top layer (a modal dialog, a popover, full screen), and a
    // page's own layer may sit above this one. While what is covered is in either, the covers are
    // lifted into the top layer themselves, over the cursor and the spotlight.
    var Z_INDEX = 2147482950;

    var SLATE = "cueline-slate";

    // Updates made at once on a change, between two frames; a page changing more often than this is
    // covered by the frame's own update, so covering never takes the page over.
    var SYNC_BUDGET = 8;

    // A cover a little larger than what it covers, so antialiased edges of the text do not show.
    var PAD = 2;

    var TAG = "data-cueline-redact";

    // How a frame covered whole is named among the covered places; the recorder warns about each.
    var FRAME = "frame:";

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
    var roots = [];
    var watched = new WeakSet();
    var WATCH = { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ["open", "hidden", "class", "sandbox", "placeholder"] };
    var budget = SYNC_BUDGET;
    var tops = [];
    var reopened = false;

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
                var changed = false;

                for (var i = 0; i < records.length; i++) {
                    var record = records[i];

                    if (layer && layer.contains(record.target)) continue;

                    changed = true;

                    if (record.type !== "attributes") dirty = true;
                    else if (record.attributeName === "open") reopened = true;
                }

                if (changed) now();
            });

            watch();
        }

        // Typing into a field changes its value, not the document.
        document.addEventListener("input", function () { dirty = true; now(); }, true);

        // A popover shown again goes over the covers; it is open by the time the microtask runs.
        document.addEventListener("beforetoggle", function (e) {
            if (e.target === layer || !window.queueMicrotask) return;

            reopened = true;
            queueMicrotask(now);
        }, true);

        requestAnimationFrame(frame);
    }

    // The document element exists from the start, even in an init script, so the observer can watch it
    // before the page has parsed anything.
    function watch() {
        if (!observer || !document.documentElement) return;

        observer.observe(document.documentElement, WATCH);
    }

    // The document and every open shadow root in it, where web components draw their data. Looked for
    // every frame: attaching a shadow root is no change to the document, so nothing else announces it.
    function findRoots() {
        var list = [document];

        for (var i = 0; i < list.length; i++) {
            var all = list[i].querySelectorAll("*");

            for (var j = 0; j < all.length; j++) {
                var shadow = all[j].shadowRoot;

                if (!shadow) continue;

                list.push(shadow);

                if (!watched.has(shadow)) {
                    watched.add(shadow);
                    if (observer) observer.observe(shadow, WATCH);
                    dirty = true;
                }
            }
        }

        return list;
    }

    function queryAll(query) {
        var found = [];

        roots.forEach(function (root) {
            root.querySelectorAll(query).forEach(function (el) { found.push(el); });
        });

        return found;
    }

    function frame() {
        budget = SYNC_BUDGET;
        tryUpdate();

        requestAnimationFrame(frame);
    }

    // Without waiting for the frame: a change made by a callback that runs after this script's own,
    // in the same frame, would otherwise be painted once before it is covered.
    function now() {
        if (budget <= 0) return;

        budget--;
        tryUpdate();
    }

    function tryUpdate() {
        try { update(); } catch (e) { /* a cover that fails one frame is tried again the next */ }
    }

    // Everything covered right now, as rectangles in the viewport.
    function update() {
        ensureLayer();
        roots = findRoots();

        if (dirty) {
            dirty = false;
            textHits = findText();
        }

        // Every frame: a value set by the application's own script changes no attribute and fires no
        // event, and fields are few.
        fieldHits = findFields();

        var rects = [];

        // A rectangle names no element, so nothing tells whether a popup is over it: always on top.
        var raised = config.areas.length > 0;
        var known = new Map();

        elements().forEach(function (el) {
            if (layer.contains(el)) return;

            if (!place(rects, el.getBoundingClientRect())) return;

            raised = raised || above(el, known);
            note("e:" + path(el));
        });

        fieldHits.forEach(function (hit) {
            if (!hit.el.isConnected) return;

            if (!place(rects, hit.el.getBoundingClientRect())) return;

            raised = raised || above(hit.el, known);
            note("f:" + path(hit.el));
        });

        // A frame sandboxed without scripts runs none of this, so nothing inside it can be covered:
        // it is covered whole, from here, and named so the recorder can warn about it.
        closedFrames().forEach(function (el) {
            if (!place(rects, el.getBoundingClientRect())) return;

            raised = raised || above(el, known);
            note(FRAME + frameName(el) + " on " + location.pathname);
        });

        textHits.forEach(function (hit) {
            if (!hit.range.startContainer.isConnected) return;

            var list = hit.range.getClientRects(), drawn = false;

            for (var i = 0; i < list.length; i++)
                drawn = place(rects, list[i]) || drawn;

            if (!drawn) return;

            raised = raised || above(hit.range.startContainer.parentNode, known);
            note("t:" + hit.key);
        });

        config.areas.forEach(function (a) {
            rects.push({ left: a.x, top: a.y, width: a.width, height: a.height });
        });

        lift(raised);
        draw(rects);

        return seen.size;
    }

    function matches(el, query) {
        try { return el.matches(query); } catch (e) { return false; }
    }

    function isTop(el) {
        return matches(el, ":modal") || matches(el, ":popover-open") || matches(el, ":fullscreen");
    }

    // Whether the element is drawn over the covers' own layer: it, or something around it, is in the
    // top layer or has a z-index at or above the covers'.
    function above(el, known) {
        if (!el) return false;
        if (el.nodeType === 11) return above(el.host, known);
        if (el.nodeType !== 1) return false;

        var answer = known.get(el);

        if (answer === undefined) {
            answer = isTop(el) || parseInt(getComputedStyle(el).zIndex, 10) >= Z_INDEX || above(el.parentNode, known);
            known.set(el, answer);
        }

        return answer;
    }

    // Puts the covers into the top layer, and back over whatever entered it since. Not while the
    // clapperboard is up: that has to fill the screen.
    function lift(raised) {
        if (!layer.showPopover) return;

        if (!raised || document.getElementById(SLATE)) {
            if (layer.hasAttribute("popover")) layer.removeAttribute("popover");

            tops = [];
            return;
        }

        var found = [];

        [":modal", ":popover-open", ":fullscreen"].forEach(function (query) {
            try {
                queryAll(query).forEach(function (el) { if (el !== layer) found.push(el); });
            } catch (e) { /* a browser that does not know this one has nothing of it to show */ }
        });

        var newer = reopened || found.some(function (el) { return tops.indexOf(el) < 0; });
        var open = matches(layer, ":popover-open");

        tops = found;
        reopened = false;

        if (open && !newer) return;

        layer.setAttribute("popover", "manual");

        // Hidden and shown in one go, so no frame is painted without the covers.
        if (open) layer.hidePopover();

        layer.showPopover();
    }

    function elements() {
        var found = new Set(queryAll("[" + TAG + "]"));

        // One query each, never one joined list: "p[data-secret" alone is closed by the browser, but in
        // a list its open bracket swallows the selectors after it and nothing at all is covered.
        config.selectors.forEach(function (s) {
            try {
                queryAll(s).forEach(function (el) { found.add(el); });
            } catch (e) { /* left out so the others still cover; the recorder asks for it with unread() and warns */ }
        });

        return Array.from(found);
    }

    function findText() {
        var hits = [];

        if (!expressions.length) return hits;

        roots.forEach(function (root) {
            var from = root === document ? document.body : root;

            if (from) findTextIn(from, hits);
        });

        return hits;
    }

    function findTextIn(from, hits) {
        var walker = document.createTreeWalker(from, NodeFilter.SHOW_TEXT, {
            acceptNode: function (node) {
                // The parent node, not element: text straight under a shadow root has none.
                var parent = node.parentNode;

                if (!parent || (layer && layer.contains(parent))) return NodeFilter.FILTER_REJECT;
                if (/^(SCRIPT|STYLE|NOSCRIPT|TEMPLATE)$/.test(parent.tagName)) return NodeFilter.FILTER_REJECT;

                return node.nodeValue && node.nodeValue.trim() ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_REJECT;
            },
        });

        var node, nodes = [];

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

                    hits.push({ range: range, key: path(node.parentNode) + "#" + (n++) });
                }
            });

            nodes.push(node);
        }

        findSplit(nodes, hits);
    }

    // Text split across elements of one line — "john@<b>example.com</b>", or around a <br> — matched
    // over the joined text of a block. On top of the node by node search, never instead of it, and
    // only what crosses from one node into another is added.
    function findSplit(nodes, hits) {
        var blocks = new Map(), known = new Map();

        nodes.forEach(function (node) {
            var block = blockOf(node.parentNode, known);

            if (!blocks.has(block)) blocks.set(block, []);

            blocks.get(block).push(node);
        });

        blocks.forEach(function (parts, block) {
            if (parts.length < 2) return;

            var text = "", starts = [], n = 0;

            parts.forEach(function (part) {
                starts.push(text.length);
                text += part.nodeValue;
            });

            function at(offset) {
                var i = parts.length - 1;

                while (starts[i] > offset) i--;

                return { node: parts[i], offset: offset - starts[i] };
            }

            expressions.forEach(function (re) {
                re.lastIndex = 0;

                var m;

                while ((m = re.exec(text)) !== null) {
                    if (!m[0].length) { re.lastIndex++; continue; }

                    var from = at(m.index), to = at(m.index + m[0].length - 1);

                    if (from.node === to.node) continue;

                    var range = document.createRange();

                    range.setStart(from.node, from.offset);
                    range.setEnd(to.node, to.offset + 1);

                    hits.push({ range: range, key: path(block.nodeType === 11 ? block.host : block) + "#split" + (n++) });
                }
            });
        });
    }

    // The nearest element around a text that does not sit inline, or the shadow root.
    function blockOf(el, known) {
        if (el.nodeType !== 1) return el;

        var block = known.get(el);

        if (!block) {
            var display = getComputedStyle(el).display;

            block = /^(inline|contents)/.test(display) && el.parentNode ? blockOf(el.parentNode, known) : el;
            known.set(el, block);
        }

        return block;
    }

    // A value typed or filled into a field is not text in the document, so it is looked for apart — and
    // so is the hint an empty field shows, and the option a list shows.
    function findFields() {
        var hits = [];

        if (!expressions.length) return hits;

        var fields = queryAll("input, textarea, select");

        for (var i = 0; i < fields.length; i++) {
            if (shown(fields[i]).some(matchesAny)) hits.push({ el: fields[i] });
        }

        return hits;
    }

    // What a field shows: its value, or its placeholder while it has none; for a list, the chosen
    // option — or every option, when the list shows them all at once.
    function shown(field) {
        if (field.tagName !== "SELECT") {
            if (field.value) return [field.value];

            var hint = field.getAttribute("placeholder");

            return hint ? [hint] : [];
        }

        var options = field.multiple || field.size > 1 ? Array.from(field.options) : [field.options[field.selectedIndex]];

        return options.filter(Boolean).map(function (o) { return o.text; });
    }

    function matchesAny(value) {
        if (!value) return false;

        for (var j = 0; j < expressions.length; j++) {
            expressions[j].lastIndex = 0;

            if (expressions[j].test(value)) return true;
        }

        return false;
    }

    // Whether a frame is sandboxed without scripts: an empty sandbox attribute allows none.
    function scriptless(el) {
        if (!el || el.tagName !== "IFRAME" || !el.hasAttribute("sandbox")) return false;

        return el.getAttribute("sandbox").toLowerCase().split(/\s+/).indexOf("allow-scripts") < 0;
    }

    function closedFrames() {
        return queryAll("iframe[sandbox]").filter(scriptless);
    }

    // How a warning names a frame: its id, or where it loads from — without the query, which may hold
    // a token — or where it sits in the document.
    function frameName(el) {
        var tag = el.tagName.toLowerCase();

        if (el.id) return tag + "#" + el.id;

        var src = el.getAttribute("src");

        if (src) {
            try {
                var url = new URL(src, location.href);

                return tag + "[src=\"" + (/^https?:$/.test(url.protocol) ? url.origin + url.pathname : url.protocol + "...") + "\"]";
            } catch (e) { /* named by its place below */ }
        }

        return tag + (el.hasAttribute("srcdoc") ? "[srcdoc]" : "") + " at " + path(el).split(" ").slice(1).join(" ");
    }

    // Whether everything an element shows is under a cover: it is a frame covered whole, or it, or
    // something around it, is covered by a selector or a tag.
    function coveredWhole(el) {
        if (!running || !el) return false;
        if (scriptless(el)) return true;

        roots = findRoots();

        var all = new Set(elements());

        for (var n = el; n; n = n.parentNode || n.host) {
            if (all.has(n)) return true;
        }

        return false;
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
        // The margin, border, padding, background and overflow are what a popover would bring.
        layer.style.cssText = "position:fixed;inset:auto;left:0;top:0;width:0;height:0;margin:0;border:0;padding:0;" +
            "background:transparent;overflow:visible;pointer-events:none;z-index:" + Z_INDEX + ";";
        (document.documentElement || document).appendChild(layer);
        covers = [];
        watch();
    }

    // How the page draws a length given to a cover: CSS zoom or a transform on the root scales and
    // moves the covers again, though the rectangles they were measured from already include it.
    function measure() {
        var probe = document.createElement("div");

        probe.style.cssText = "position:fixed;visibility:hidden;left:100px;top:100px;width:100px;height:100px;margin:0;border:0;padding:0;";
        layer.appendChild(probe);

        var r = probe.getBoundingClientRect();

        layer.removeChild(probe);

        var x = r.width / 100 || 1, y = r.height / 100 || 1;

        return { x: x, y: y, left: r.width ? r.left - 100 * x : 0, top: r.height ? r.top - 100 * y : 0 };
    }

    function draw(rects) {
        var scale = rects.length ? measure() : null;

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
                "left:" + (r.left - scale.left) / scale.x + "px;top:" + (r.top - scale.top) / scale.y + "px;" +
                "width:" + r.width / scale.x + "px;height:" + r.height / scale.y + "px;margin:0;border:0;padding:0;" +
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

        while (el && el !== document.documentElement) {
            // Out of a shadow root through its host, so two components' insides stay two places.
            if (el.nodeType === 11 && el.host) {
                parts.unshift("#shadow");
                el = el.host;
                continue;
            }

            if (el.nodeType !== 1) break;

            var i = 1, sibling = el;

            while ((sibling = sibling.previousElementSibling)) {
                if (sibling.tagName === el.tagName) i++;
            }

            parts.unshift(el.tagName.toLowerCase() + ":" + i);
            el = el.parentNode;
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

        // For a recorder that checks the frames itself: whether a frame needs no cover inside it, and
        // how to name it when it is left uncovered.
        coveredWhole: coveredWhole,
        frameName: frameName,

        // Patterns this page could not compile, so the recorder can refuse them aloud.
        refused: function () { return refused.slice(); },

        // Which of these selectors the page cannot read, so the recorder can warn about each.
        unread: function (selectors) {
            return (selectors || []).filter(function (s) {
                try { document.querySelector(s); return false; } catch (e) { return true; }
            });
        },
    };
})();
