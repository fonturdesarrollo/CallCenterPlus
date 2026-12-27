// Checks whether maintenance mode changed since this page was rendered, and
// reloads it if so. Loaded through Views/Shared/_MaintenanceWatcher.cshtml.
(function () {
    var CHECK_INTERVAL_MS = 10000;

    var settings = document.currentScript.dataset;
    var pageIsMaintenance = settings.active === 'true';
    var checking = false;

    // Always a plain GET: location.reload() would resubmit a posted form.
    function openCurrentPage() {
        var target = window.location.pathname + window.location.search;

        if (settings.blockedSubmit === 'true') {
            // This URL received a form and may not accept GET: go back to the form.
            var cameFromHere = document.referrer.indexOf(window.location.origin + '/') === 0;
            target = cameFromHere ? document.referrer : settings.homeUrl;
        }

        window.location.replace(target);
    }

    function check() {
        if (checking) return;
        checking = true;

        fetch(settings.statusUrl, { cache: 'no-store', credentials: 'same-origin' })
            .then(function (res) {
                if (!res.ok) throw new Error('HTTP ' + res.status);
                return res.json();
            })
            .then(function (status) {
                if (status.active !== pageIsMaintenance) openCurrentPage();
            })
            .catch(function () {
                // Server restarting or network down: try again on the next check.
            })
            .finally(function () { checking = false; });
    }

    setInterval(check, CHECK_INTERVAL_MS);

    // Background tabs have their timers throttled, and Back can restore an old page.
    document.addEventListener('visibilitychange', function () {
        if (!document.hidden) check();
    });
    window.addEventListener('pageshow', function (e) {
        if (e.persisted) check();
    });

    var retryButton = document.getElementById('maintenanceRetry');
    if (retryButton) retryButton.addEventListener('click', openCurrentPage);
})();
