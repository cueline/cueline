(function () {
    "use strict";

    // Tells the application it is on camera.
    //
    // Applications have things on screen that belong to the person using them and not to a viewer:
    // a diagnostics badge, an environment banner, a "you are impersonating" strip, an unread count
    // that happens to be somebody's real inbox. None of it teaches anything and all of it pulls the
    // eye. The application is the only thing that knows which is which, so it is told, and it
    // decides.
    //
    // Two ways to read it, because there are two kinds of answer. A stylesheet can hide something
    // with `html[data-cueline-recording] .debug-badge { display: none }` and needs no code at all;
    // anything that has to decide in code reads `window.cuelineRecording`.
    //
    // Set only when there is a camera. A plain test run is told nothing, which is deliberate: the
    // more a test run looks like ordinary use, the more it is worth as a test.

    if (window.cuelineRecording) return;

    window.cuelineRecording = true;

    function mark() {
        if (document.documentElement) {
            document.documentElement.setAttribute("data-cueline-recording", "");
            return true;
        }

        return false;
    }

    // Init scripts run before the page's own, and on some navigations that is before there is any
    // document to mark. Marking again once there is costs nothing and is the difference between
    // a stylesheet that works and one that works most of the time.
    if (!mark()) {
        document.addEventListener("DOMContentLoaded", mark);
    }
})();
