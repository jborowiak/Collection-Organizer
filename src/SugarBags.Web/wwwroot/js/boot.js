// Decides, before the page is drawn, whether to show the landing page or start the app
// (architecture §4.1, "Landing page").
//
// A guest at "/" gets the landing page, which is plain HTML in index.html: search engines can read
// it and it shows at once, because the app does not start for guests. Everyone else gets the app:
// a browser that has signed in before ("sugarbags.signedIn", set by the web app's SignedInHint and
// removed on sign-out) and every other address, such as "/sign-in", the sign-in callbacks or a
// link into the collection.
(function () {
    var signedInBefore = false;
    try {
        signedInBefore = localStorage.getItem('sugarbags.signedIn') !== null;
    } catch (e) {
        // Storage can be blocked; then the visitor is treated as a guest.
    }

    var guest = location.pathname === '/' && !signedInBefore;
    document.documentElement.classList.add(guest ? 'guest' : 'app');

    if (guest) {
        return;
    }

    // blazor.webassembly.js is loaded with autostart="false"; it has run by DOMContentLoaded.
    document.addEventListener('DOMContentLoaded', function () {
        Blazor.start();
        navigator.serviceWorker?.register('service-worker.js', { updateViaCache: 'none' });
    });
})();
