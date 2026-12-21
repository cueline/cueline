(function () {
    "use strict";

    // The cursor a viewer sees. Playwright moves a real pointer and the page reacts to it, but
    // screen recording captures none of that — the recorded film shows things happening with
    // nothing visibly doing them. So we draw one, and move it in step with the real one.
    //
    // No libraries, by design: this is injected into someone else's application and has no business
    // adding anything to it.

    if (window.__cuelineCursor) return;

    var SPRITE = "cueline-cursor";
    var ARROW = "cueline-cursor-arrow";
    var RIPPLE = "cueline-cursor-ripple";

    // Above everything. Applications reach into the high ninety-thousands for modals and toasts;
    // this has to sit above whatever they came up with.
    var Z_INDEX = 2147483000;

    var sprite = null;
    var arrow = null;
    var x = 0;
    var y = 0;

    function easeInOutCubic(t) {
        return t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
    }

    // Every coordinate arrives from C#. Playwright's .NET binding serialises `float` as an empty
    // object, so a float on that side would arrive here as {} and turn the transform into
    // "translate(NaNpx, NaNpx)" — which browsers reject in silence, leaving the cursor parked in
    // the corner for the whole film with nothing in any log. Hence an exception rather than a quiet
    // fallback: the caller surfaces it as a warning the moment it happens.
    function number(value, name) {
        if (typeof value !== "number" || !isFinite(value)) {
            throw new Error(
                "cueline: '" + name + "' must be a finite number, got " + typeof value +
                ". On the C# side, cast to double — Playwright .NET serialises float as {}.");
        }
        return value;
    }

    function ensure() {
        var existing = document.getElementById(SPRITE);

        if (existing) {
            sprite = existing;
            arrow = document.getElementById(ARROW);
            return;
        }

        sprite = document.createElement("div");
        sprite.id = SPRITE;
        sprite.style.cssText =
            "position:fixed;top:0;left:0;width:0;height:0;z-index:" + Z_INDEX + ";" +
            // Without this the sprite swallows the events it is pretending to cause.
            "pointer-events:none;";

        arrow = document.createElement("div");
        arrow.id = ARROW;
        arrow.style.cssText = "transform-origin:2px 2px;transition:transform 140ms ease-out;";
        arrow.innerHTML =
            '<svg width="28" height="28" viewBox="0 0 24 24" style="display:block;overflow:visible;' +
            'filter:drop-shadow(0 2px 3px rgba(0,0,0,.45)) drop-shadow(0 6px 14px rgba(0,0,0,.30));">' +
            '<path d="M2 2 L2 18 L6.2 14.2 L9 20.5 L12 19.2 L9.2 13 L15 13 Z" ' +
            'fill="#161616" stroke="#ffffff" stroke-width="1.4" stroke-linejoin="round"></path></svg>';

        // A ring that expands from the tip and fades. The arrow shrinking on its own is almost
        // invisible at 1920x1080, and the viewer has to *see* the click rather than infer it from
        // the screen suddenly being different. It lives inside the sprite, so it travels along.
        // Its colour and size are the project's ("look": { "click": ... }), set by Cueline before
        // this script runs; red and 44 pixels when the project says nothing.
        var mark = window.__cuelineClick || { color: "#ff3b30", size: 44, shown: true };
        var half = mark.size / 2;
        var ripple = document.createElement("div");
        ripple.id = RIPPLE;
        ripple.style.cssText =
            "position:absolute;left:0;top:0;width:" + mark.size + "px;height:" + mark.size + "px;" +
            "margin:-" + half + "px 0 0 -" + half + "px;border-radius:50%;" +
            "border:" + Math.max(2, Math.round(mark.size / 22)) + "px solid " + mark.color + ";" +
            (window.__cuelineClick ? "background:" + mark.color + "22;" : "") +
            "opacity:0;transform:scale(.2);pointer-events:none;" +
            (mark.shown ? "" : "display:none;");

        sprite.appendChild(arrow);
        sprite.appendChild(ripple);
        (document.body || document.documentElement).appendChild(sprite);

        place();
    }

    function place() {
        if (sprite) sprite.style.transform = "translate(" + x + "px, " + y + "px)";
    }

    function moveTo(toX, toY, durationMs) {
        number(toX, "x");
        number(toY, "y");
        ensure();

        var duration = typeof durationMs === "number" && durationMs > 0 ? durationMs : 0;

        if (duration === 0) {
            x = toX;
            y = toY;
            place();
            return Promise.resolve();
        }

        var fromX = x;
        var fromY = y;
        var started = performance.now();

        return new Promise(function (resolve) {
            function frame(now) {
                var t = Math.min(1, (now - started) / duration);
                var eased = easeInOutCubic(t);

                x = fromX + (toX - fromX) * eased;
                y = fromY + (toY - fromY) * eased;
                place();

                if (t < 1) requestAnimationFrame(frame);
                else resolve();
            }

            requestAnimationFrame(frame);
        });
    }

    function press() {
        ensure();
        if (arrow) arrow.style.transform = "scale(0.72)";

        var ripple = document.getElementById(RIPPLE);
        if (!ripple) return;

        // Reset with no transition, force a layout read, then turn the transition back on.
        // Without the read the browser collapses both changes into one and the ring never travels.
        ripple.style.transition = "none";
        ripple.style.opacity = "0.9";
        ripple.style.transform = "scale(.2)";
        void ripple.offsetWidth;
        ripple.style.transition = "transform 420ms ease-out, opacity 420ms ease-out";
        ripple.style.opacity = "0";
        ripple.style.transform = "scale(1)";
    }

    function release() {
        ensure();
        if (arrow) arrow.style.transform = "scale(1)";
    }

    // Single-page applications replace the body without reloading, taking the sprite with it.
    // Watching the document catches every way they manage to do that, including the ones that never
    // touch the history API.
    function watch() {
        var attach = function () {
            ensure();

            if (typeof MutationObserver === "undefined") return;

            new MutationObserver(function () {
                if (!document.getElementById(SPRITE)) {
                    sprite = null;
                    ensure();
                }
            }).observe(document.documentElement, { childList: true, subtree: true });
        };

        if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", attach);
        else attach();
    }

    window.__cuelineCursor = { moveTo: moveTo, press: press, release: release };

    watch();
})();
