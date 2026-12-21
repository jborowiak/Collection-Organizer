// Decides, before the page is drawn, whether to show the landing page or start the app
// (architecture §4.1, "Landing page"), and in which language (§4.1, "Languages").
//
// A guest at "/" gets the landing page, which is plain HTML in index.html: search engines can read
// it and it shows at once, because the app does not start for guests. Everyone else gets the app:
// a browser that has signed in before ("sugarbags.signedIn", set by the app's SignInFlags and
// removed on sign-out) and every other address, such as "/sign-in", the sign-in callbacks or a
// link into the collection.
//
// main.ts starts the app only when this script has given the page the "app" class.
(function () {
    var signedInBefore = false;
    var saved = null;
    try {
        signedInBefore = localStorage.getItem('sugarbags.signedIn') !== null;
        saved = localStorage.getItem('language');
    } catch (e) {
        // Storage can be blocked; then the visitor is treated as a guest.
    }

    var guest = location.pathname === '/' && !signedInBefore;
    var root = document.documentElement;
    root.classList.add(guest ? 'guest' : 'app');

    // The same rule as the app's chooseLanguage (src/app/i18n/language.ts): the saved choice, else
    // the first of the browser's languages that the app has, else English.
    var language = 'en';
    if (saved === 'en' || saved === 'pl') {
        language = saved;
    } else {
        var preferred = navigator.languages || [navigator.language || ''];
        for (var i = 0; i < preferred.length; i++) {
            var tag = String(preferred[i]).toLowerCase().split('-')[0];
            if (tag === 'en' || tag === 'pl') {
                language = tag;
                break;
            }
        }
    }
    root.lang = language;

    if (guest) {
        // The landing page is written in English; the Polish texts come from their own file, and
        // the page stays hidden until they are in (at most a few seconds, should the file not come).
        if (language === 'pl') {
            root.classList.add('i18n-pending');
            var script = document.createElement('script');
            script.src = 'js/landing-pl.js';
            var show = function () { root.classList.remove('i18n-pending'); };
            script.onerror = show;
            setTimeout(show, 3000);
            document.head.appendChild(script);
        }

        // The landing page's EN | PL buttons: the choice is kept for the app too.
        document.addEventListener('click', function (event) {
            var button = event.target.closest && event.target.closest('[data-set-language]');
            if (!button) {
                return;
            }
            try {
                localStorage.setItem('language', button.getAttribute('data-set-language'));
            } catch (e) {
                // Without storage the choice cannot be kept.
            }
            location.reload();
        });
        document.addEventListener('DOMContentLoaded', function () {
            var buttons = document.querySelectorAll('[data-set-language]');
            for (var i = 0; i < buttons.length; i++) {
                buttons[i].setAttribute('aria-pressed', String(buttons[i].getAttribute('data-set-language') === language));
            }
        });
    }
})();
