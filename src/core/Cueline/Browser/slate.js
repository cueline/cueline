(function () {
    "use strict";

    // The clapperboard.
    //
    // Everything a run writes down is measured against a wall clock, and the finished video has to
    // be read against the same one. The two do not start together, and the gap cannot be worked out
    // afterwards: Playwright's recorder begins some seconds after it is asked to — 2.5 on the
    // machine this was written on — and the file's own declared duration overstates itself by about
    // a second of motionless tail. Subtracting one from the other, which is what Cueline used to do,
    // gets an answer that is wrong by the difference between two unrelated mistakes.
    //
    // So the run holds up a card of a colour no interface contains, and the renderer finds the last
    // frame showing it. That frame and the moment the card came down are the same instant, and
    // everything else follows from it. Measured, not inferred.
    //
    // The card is only ever up before the first step, and the film begins at the first step, so
    // nobody ever sees it.

    if (window.__cuelineSlate) return;

    var ID = "cueline-slate";

    // Above everything, including anything Cueline itself draws: the whole point is that no pixel
    // of the application shows through and confuses the average.
    var Z_INDEX = 2147483647;

    // The recorder writes a frame only when the screen changes. A card that is painted once and then
    // sits still gives it nothing to write, so a recorder that starts after the card went up — which
    // is every new take, whose context opens and paints before recording catches up — skips the
    // card entirely and the renderer has nothing to line the take up against. A few pixels in one
    // corner change every frame while the card is up: far too few to move the frame's average away
    // from the card's colour, enough that every frame of it is written.
    var ticking = 0;

    function tick(dot) {
        var odd = false;

        function frame() {
            if (!dot.isConnected) return;
            odd = !odd;
            dot.style.background = odd ? "#fe01fe" : "#ff00ff";
            ticking = requestAnimationFrame(frame);
        }

        ticking = requestAnimationFrame(frame);
    }

    function show(colour) {
        var card = document.getElementById(ID);

        if (!card) {
            card = document.createElement("div");
            card.id = ID;
            (document.body || document.documentElement).appendChild(card);

            var dot = document.createElement("div");
            dot.style.cssText = "position:absolute;top:0;left:0;width:4px;height:4px;";
            card.appendChild(dot);
            tick(dot);
        }

        card.style.cssText =
            "position:fixed;top:0;left:0;right:0;bottom:0;z-index:" + Z_INDEX + ";" +
            "pointer-events:none;background:" + colour + ";";
    }

    function hide() {
        var card = document.getElementById(ID);

        cancelAnimationFrame(ticking);

        if (card && card.parentNode) card.parentNode.removeChild(card);
    }

    // Resolves once the browser has actually put something on screen twice over. Returning as soon
    // as the style is set would report a moment the compositor has not reached yet, and the whole
    // value of the card is that the moment is exact.
    function painted() {
        return new Promise(function (resolve) {
            requestAnimationFrame(function () {
                requestAnimationFrame(function () { resolve(true); });
            });
        });
    }

    window.__cuelineSlate = { show: show, hide: hide, painted: painted };
})();
