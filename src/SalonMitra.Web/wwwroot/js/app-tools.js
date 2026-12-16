(() => {
    const offline = document.getElementById('sm-offline');
    const update = document.getElementById('sm-update');
    const install = document.getElementById('sm-install');
    const refreshStatus = () => { offline.hidden = navigator.onLine; };
    window.addEventListener('offline', refreshStatus);
    window.addEventListener('online', refreshStatus);
    refreshStatus();
    document.querySelectorAll('.s-bottom .on,.s-nav .on').forEach(a => a.setAttribute('aria-current', 'page'));
    if (!('serviceWorker' in navigator)) return;
    window.addEventListener('beforeinstallprompt', event => {
        if (!document.body.matches('.shop,.portal') && location.pathname !== '/discover') return;
        event.preventDefault();
        install.hidden = false;
        install.onclick = () => { install.hidden = true; event.prompt(); };
    });
    navigator.serviceWorker.register('/sw.js', { updateViaCache: 'none' }).then(reg => {
        const offer = () => {
            if (!reg.waiting || !navigator.serviceWorker.controller) return;
            update.hidden = false;
            update.onclick = () => {
                if (!reg.waiting) return location.reload();
                navigator.serviceWorker.addEventListener('controllerchange', () => location.reload(), { once: true });
                reg.waiting.postMessage('apply-update');
            };
        };
        offer();
        reg.addEventListener('updatefound', () => reg.installing?.addEventListener('statechange', offer));
    }).catch(() => { /* Standard network navigation remains available. */ });
})();
