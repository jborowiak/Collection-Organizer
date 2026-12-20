// Clean-up worker (docs/05-angular-migration-plan.md, NG6). The Blazor app installed a service worker
// at this address that served the Blazor files from its "offline-cache-*" caches. Browsers look for
// a new version of it at every start; this one takes its place, deletes those caches, removes
// itself and reloads the open pages, which then load the Angular app (with its own ngsw-worker.js).
// Keep it until a few months after the Blazor projects are removed (NG10).

self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('activate', (event) => {
    event.waitUntil((async () => {
        const keys = await caches.keys();
        await Promise.all(keys.filter((key) => key.startsWith('offline-cache-')).map((key) => caches.delete(key)));
        await self.registration.unregister();
        const pages = await self.clients.matchAll({ type: 'window' });
        await Promise.all(pages.map((page) => page.navigate(page.url).catch(() => null)));
    })());
});
