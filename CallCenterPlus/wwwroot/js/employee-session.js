// Signs the employee out when the page is left unattended. Typing counts as
// activity and is reported to the server, so a long description is not lost.
// Loaded through Views/Shared/_WizardLayout.cshtml while an employee is signed in.
(function () {
    var REPORT_INTERVAL_MS = 30000;
    var CHECK_INTERVAL_MS = 5000;
    var STORAGE_KEY = 'ccEmployeeLastActivity';

    var settings = document.currentScript.dataset;
    var idleLimitMs = Number(settings.idleMinutes) * 60000;
    var lastActivity = Date.now();
    var lastReport = Date.now();
    var leaving = false;

    // Shared between tabs: an idle tab must not close the session of another in use.
    function save() {
        try { localStorage.setItem(STORAGE_KEY, String(lastActivity)); } catch (e) { /* storage blocked */ }
    }

    function latestActivity() {
        var stored = 0;
        try { stored = Number(localStorage.getItem(STORAGE_KEY)) || 0; } catch (e) { /* storage blocked */ }
        return Math.max(lastActivity, stored);
    }

    function check() {
        if (leaving || Date.now() - latestActivity() < idleLimitMs) return;
        leaving = true;
        window.location.replace(settings.expiredUrl);
    }

    function onActivity() {
        // After the computer sleeps, the first click must not revive the session.
        check();
        if (leaving) return;

        lastActivity = Date.now();
        if (lastActivity - lastReport < REPORT_INTERVAL_MS) return;

        lastReport = lastActivity;
        save();
        fetch(settings.keepAliveUrl, { cache: 'no-store', credentials: 'same-origin' })
            .catch(function () { /* network down: reported again on the next activity */ });
    }

    save();
    ['input', 'keydown', 'pointerdown', 'scroll'].forEach(function (name) {
        document.addEventListener(name, onActivity, { passive: true, capture: true });
    });

    setInterval(check, CHECK_INTERVAL_MS);
    document.addEventListener('visibilitychange', function () {
        if (!document.hidden) check();
    });
    window.addEventListener('pageshow', check);
})();
