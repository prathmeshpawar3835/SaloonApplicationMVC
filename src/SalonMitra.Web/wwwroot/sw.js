// Only public static files are cached. Pages hold salon data and are never stored.
const CACHE_PREFIX = 'salonmitra-static-';
const CACHE = CACHE_PREFIX + 'v2';
const ASSETS = ['/offline.html', '/icons/icon.svg', '/lib/bootstrap/dist/css/bootstrap.min.css'];

self.addEventListener('install', e => e.waitUntil(caches.open(CACHE).then(c => c.addAll(ASSETS))));
self.addEventListener('activate', e => e.waitUntil(
    caches.keys().then(keys => Promise.all(keys.filter(k => k.startsWith(CACHE_PREFIX) && k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim())));
self.addEventListener('message', e => {
    if (e.data === 'activate-update') e.waitUntil(self.skipWaiting());
});
self.addEventListener('fetch', e => {
    const url = new URL(e.request.url);
    if (e.request.method !== 'GET' || url.origin !== location.origin) return;
    if (e.request.mode === 'navigate' && /^\/(discover|book|shop)(\/|$)/i.test(url.pathname)) {
        e.respondWith(fetch(e.request, { cache: 'no-store' }).catch(async () => {
            const cache = await caches.open(CACHE);
            return await cache.match('/offline.html') ?? Response.error();
        }));
    } else if (!url.search && ASSETS.includes(url.pathname)) {
        e.respondWith(caches.open(CACHE).then(c => c.match(url.pathname)).then(hit => hit || fetch(e.request)));
    }
});
