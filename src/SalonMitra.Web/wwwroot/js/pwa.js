if ('serviceWorker' in navigator) {
    const update = document.querySelector('[data-pwa-update]');
    let reloading = false;
    navigator.serviceWorker.addEventListener('controllerchange', () => {
        if (reloading) window.location.reload();
    });
    navigator.serviceWorker.register('/sw.js').then(registration => {
        function showUpdate() {
            if (update && registration.waiting && navigator.serviceWorker.controller) update.hidden = false;
        }

        showUpdate();
        registration.addEventListener('updatefound', () => {
            registration.installing?.addEventListener('statechange', showUpdate);
        });
        update?.addEventListener('click', () => {
            if (!registration.waiting) return;
            reloading = true;
            registration.waiting.postMessage('activate-update');
        });
    }).catch(error => console.warn('SalonMitra service worker registration failed.', error));
}
