(function () {
    "use strict";

    // The layer Cueline draws over somebody else's application: how the page travels to what is
    // about to happen, and what is lit while it does.
    //
    // No libraries, by design — this is injected into an application that never asked for it.

    if (window.__cuelineLook) return;

    var SPOTLIGHT = "cueline-spotlight";

    // Just under the cursor, which sits at 2147483000. The cursor has to stay on top of the light
    // it is standing in.
    var Z_INDEX = 2147482900;

    // How far the light reaches past the element. Tight to the edge reads as a rendering fault.
    var PAD = 6;

    var spotlight = null;

    // ── The outline style ─────────────────────────────────────────────────────────────────────
    //
    // A red frame that appears where the target is, holds, and fades. It never travels: a frame
    // gliding between targets lands on a handful of video frames and reads as stutter, and one that
    // stays still lets the rest of the picture stay still too — which is what keeps the film small.

    var OUTLINE = "cueline-outline";

    // A beat to appear in, a longer one to fade out of, so leaving is not a blink.
    var OUTLINE_IN_MS = 160;

    // The frame as it is drawn when the project says nothing in "look.outline": red, three pixels,
    // held long enough for the eye to get there and short enough not to linger into the next step.
    // A project's own values come in with each light() call — see OutlineLook in the .NET side.
    var OUTLINE_DEFAULT = { color: "#ff3b30", widthPx: 3, holdMs: 1100, fadeMs: 380 };
    var outlineLook = OUTLINE_DEFAULT;

    // A real click changes the control underneath, and a frame still standing round it a second
    // later looks like a late echo — so it goes at once, and quickly.
    var OUTLINE_CLICK_OUT_MS = 120;

    var outline = null;
    var outlineTimer = null;

    function easeInOutCubic(t) {
        return t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
    }

    // The thing that actually scrolls: the nearest ancestor that can, or the window.
    //
    // Not the same question as "is there an overflow style". A pane styled `overflow:auto` whose
    // content happens to fit scrolls nothing, and treating it as the scroller leaves the element
    // exactly where it was — which is the silent version of this whole bug.
    function scroller(el) {
        var node = el.parentElement;

        while (node && node !== document.body && node !== document.documentElement) {
            var overflow = getComputedStyle(node).overflowY;

            if ((overflow === "auto" || overflow === "scroll") && node.scrollHeight > node.clientHeight + 1)
                return node;

            node = node.parentElement;
        }

        return null;
    }

    // Where the scroller is now, how far it can go, and the window it shows.
    function view(host) {
        if (host) {
            var box = host.getBoundingClientRect();

            return {
                top: box.top,
                height: box.height,
                at: host.scrollTop,
                max: Math.max(0, host.scrollHeight - host.clientHeight),
                to: function (value) { host.scrollTop = value; },
            };
        }

        var root = document.documentElement;

        return {
            top: 0,
            height: window.innerHeight,
            at: window.pageYOffset,
            max: Math.max(0, root.scrollHeight - window.innerHeight),
            to: function (value) { window.scrollTo(0, value); },
        };
    }

    // Brings an element into the middle of whatever shows it, over time.
    //
    // The middle rather than merely inside: an element scrolled to the very bottom edge of the
    // viewport is technically visible and useless on camera, and a sticky footer over it is
    // indistinguishable from a missed click.
    // Whether the element is pinned to the screen — itself or through a container. Nothing about
    // the page's scroll moves it, so scrolling to it moves only everything else.
    function pinned(el) {
        for (var node = el; node && node !== document.documentElement; node = node.parentElement) {
            if (getComputedStyle(node).position === "fixed") return true;
        }

        return false;
    }

    // Whether the middle of the element is the element — not a pinned header or footer lying over it.
    // On screen is not the same as reachable: a click sent there would land on whatever is on top.
    function uncovered(el, box) {
        var hit = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);

        return !!hit && (hit === el || el.contains(hit) || hit.contains(el));
    }

    // mode: "when-needed" (the default) leaves a target that is already wholly on screen where it is;
    // "center" brings it to the middle regardless — see Scroll in the .NET side.
    function scrollTo(el, durationMs, mode) {
        if (!el || pinned(el)) return Promise.resolve();

        var box = el.getBoundingClientRect();
        var v = view(scroller(el));

        if (mode !== "center" && box.top >= v.top && box.bottom <= v.top + v.height && uncovered(el, box))
            return Promise.resolve();

        var wanted = v.at + (box.top - v.top) - ((v.height - box.height) / 2);

        wanted = Math.max(0, Math.min(v.max, wanted));

        var from = v.at;
        var distance = wanted - from;

        // A pixel or two is not a scroll, and animating it only costs a frame of jitter.
        if (Math.abs(distance) < 2) return Promise.resolve();

        var duration = typeof durationMs === "number" && durationMs > 0 ? durationMs : 0;

        if (duration === 0) {
            v.to(wanted);
            return Promise.resolve();
        }

        var started = performance.now();

        return new Promise(function (resolve) {
            function frame(now) {
                var t = Math.min(1, (now - started) / duration);

                v.to(from + (distance * easeInOutCubic(t)));

                if (t < 1) requestAnimationFrame(frame);
                else resolve();
            }

            requestAnimationFrame(frame);
        });
    }

    // A hole in a dark sheet, over the element.
    //
    // One box-shadow with a spread wide enough to cover any viewport, rather than four panels
    // around a gap: the shadow moves and resizes as one, so the light glides from one element to
    // the next instead of four rectangles arriving separately.
    function ensure() {
        var existing = document.getElementById(SPOTLIGHT);

        if (existing) {
            spotlight = existing;
            return;
        }

        spotlight = document.createElement("div");
        spotlight.id = SPOTLIGHT;
        spotlight.style.cssText =
            "position:fixed;left:0;top:0;width:0;height:0;border-radius:8px;opacity:0;" +
            "box-shadow:0 0 0 9999px rgba(0,0,0,.45);z-index:" + Z_INDEX + ";" +
            "transition:transform 260ms ease-out,width 260ms ease-out,height 260ms ease-out," +
            "opacity 260ms ease-out;" +
            // Without this the sheet swallows every click it is meant to be illustrating.
            "pointer-events:none;";

        (document.body || document.documentElement).appendChild(spotlight);
    }

    function ensureOutline() {
        var existing = document.getElementById(OUTLINE);

        if (existing && existing.isConnected) {
            outline = existing;
            return;
        }

        outline = document.createElement("div");
        outline.id = OUTLINE;
        outline.style.cssText =
            "position:fixed;left:0;top:0;width:0;height:0;border-radius:10px;opacity:0;" +
            "z-index:" + Z_INDEX + ";pointer-events:none;";

        (document.body || document.documentElement).appendChild(outline);
    }

    // "#rrggbb" as the "r,g,b" an rgba() takes; red when it is not one.
    function rgb(color) {
        var m = /^#?([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})$/i.exec(String(color || ""));
        if (!m) return "255,59,48";
        return parseInt(m[1], 16) + "," + parseInt(m[2], 16) + "," + parseInt(m[3], 16);
    }

    // Painted on every frame rather than once, so a step that changes "look.outline" is drawn as it says.
    function paintOutline() {
        var c = rgb(outlineLook.color);
        outline.style.border = outlineLook.widthPx + "px solid rgba(" + c + ",.95)";
        outline.style.boxShadow = "0 0 0 4px rgba(" + c + ",.20),0 6px 22px rgba(0,0,0,.28)";
        outline.style.background = "rgba(" + c + ",.06)";
    }

    // The project's frame over the defaults: whatever a field leaves out stays as it was.
    function outlineFrom(given) {
        if (!given) return OUTLINE_DEFAULT;

        function number(value, fallback) {
            return typeof value === "number" && isFinite(value) && value >= 0 ? value : fallback;
        }

        return {
            color: typeof given.color === "string" ? given.color : OUTLINE_DEFAULT.color,
            widthPx: number(given.widthPx, OUTLINE_DEFAULT.widthPx),
            holdMs: number(given.holdMs, OUTLINE_DEFAULT.holdMs),
            fadeMs: number(given.fadeMs, OUTLINE_DEFAULT.fadeMs)
        };
    }

    function fadeOutline(ms) {
        if (outlineTimer !== null) {
            clearTimeout(outlineTimer);
            outlineTimer = null;
        }

        if (!outline || outline.style.opacity === "0") return;

        outline.style.transition = "opacity " + ms + "ms ease-in";
        outline.style.opacity = "0";
    }

    function frame(el) {
        ensureOutline();

        var box = el.getBoundingClientRect();

        if (outlineTimer !== null) {
            clearTimeout(outlineTimer);
            outlineTimer = null;
        }

        // Placed with no transition, measured, and only then animated — otherwise the browser folds
        // both changes into one and the frame simply jumps in.
        paintOutline();
        outline.style.transition = "none";
        outline.style.left = (box.left - PAD) + "px";
        outline.style.top = (box.top - PAD) + "px";
        outline.style.width = (box.width + (PAD * 2)) + "px";
        outline.style.height = (box.height + (PAD * 2)) + "px";
        outline.style.opacity = "0";
        outline.style.transform = "scale(1.06)";
        void outline.offsetWidth;

        outline.style.transition =
            "opacity " + OUTLINE_IN_MS + "ms ease-out,transform " + OUTLINE_IN_MS + "ms ease-out";
        outline.style.opacity = "1";
        outline.style.transform = "scale(1)";

        outlineTimer = setTimeout(function () { fadeOutline(outlineLook.fadeMs); }, outlineLook.holdMs);
    }

    // Capture phase on the window: this runs before the page's own handler, so the frame starts to
    // go in the same video frame the control starts to change.
    window.addEventListener("click", function () { fadeOutline(OUTLINE_CLICK_OUT_MS); }, true);

    // ── Lighting ──────────────────────────────────────────────────────────────────────────────

    // style: "dim" (the default), "outline", or "none" — see Highlight in the .NET side.
    // look: the outline's colour, width, hold and fade ("look.outline"); left out, the defaults.
    function light(el, style, look) {
        if (!el || style === "none") return;

        if (style === "outline") {
            outlineLook = outlineFrom(look);
            frame(el);
            return;
        }

        ensure();

        var box = el.getBoundingClientRect();

        spotlight.style.transform =
            "translate(" + (box.left - PAD) + "px, " + (box.top - PAD) + "px)";
        spotlight.style.width = (box.width + (PAD * 2)) + "px";
        spotlight.style.height = (box.height + (PAD * 2)) + "px";
        spotlight.style.opacity = "1";
    }

    // Fades the sheet away. The element keeps its size so that lighting the next thing glides
    // from here rather than growing out of a point in the corner.
    function release() {
        if (spotlight) spotlight.style.opacity = "0";

        fadeOutline(outlineLook.fadeMs);
    }

    window.__cuelineLook = { scrollTo: scrollTo, light: light, release: release };
})();
