// Only public static files are cached. Pages hold salon data and are never stored.
const CACHE = 'salonmitra-static-v1';
const ASSETS = ['/offline.html', '/icons/icon.svg', '/lib/bootstrap/dist/css/bootstrap.min.css'];

self.addEventListener('install', e => e.waitUntil(caches.open(CACHE).then(c => c.addAll(ASSETS)).then(() => self.skipWaiting())));
self.addEventListener('activate', e => e.waitUntil(
    caches.keys().then(keys => Promise.all(keys.filter(k => k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim())));
self.addEventListener('fetch', e => {
    const url = new URL(e.request.url);
    if (e.request.method !== 'GET' || url.origin !== location.origin) return;
    if (e.request.mode === 'navigate') {
        e.respondWith(fetch(e.request).catch(() => caches.match('/offline.html')));
    } else if (ASSETS.includes(url.pathname)) {
        e.respondWith(caches.match(url.pathname).then(hit => hit || fetch(e.request)));
    }
});
