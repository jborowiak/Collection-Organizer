// The app starts only when js/boot.js chose it (architecture §4.1, "Landing page"). Guests at "/"
// see the landing page in index.html and load nothing more than this small file: the app itself
// is a separate chunk.
if (document.documentElement.classList.contains('app')) {
  void import('./start').then((m) => m.start());
}
