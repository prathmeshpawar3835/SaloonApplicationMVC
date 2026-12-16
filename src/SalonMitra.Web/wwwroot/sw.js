// Only public static files are cached. Pages hold salon data and are never stored.
const PREFIX = 'salonmitra-static-';
const CACHE = PREFIX + 'v2';
const ASSETS = ['/offline.html', '/icons/icon.svg', '/icons/icon-192.png', '/icons/icon-512.png'];

self.addEventListener('install', e => e.waitUntil(caches.open(CACHE).then(c =>
    c.addAll(ASSETS.map(path => new Request(path, { credentials: 'omit', cache: 'reload', redirect: 'error' }))))));
self.addEventListener('message', e => {
    if (e.data === 'apply-update') e.waitUntil(self.skipWaiting());
});
self.addEventListener('activate', e => e.waitUntil(
    caches.keys().then(keys => Promise.all(keys.filter(k => k.startsWith(PREFIX) && k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim())));
self.addEventListener('fetch', e => {
    const url = new URL(e.request.url);
    if (e.request.method !== 'GET' || url.origin !== location.origin) return;
    if (e.request.mode === 'navigate') {
        e.respondWith(fetch(e.request).catch(async () =>
            (await caches.open(CACHE)).match('/offline.html').then(hit => hit || Response.error())));
    } else if (!url.search && ASSETS.includes(url.pathname)) {
        e.respondWith(caches.open(CACHE).then(c => c.match(url.pathname)).then(hit => hit || fetch(e.request)));
    }
});
