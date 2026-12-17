(() => {
    const directory = document.querySelector('.discover');
    const grid = directory.querySelector('.discover-grid');
    if (!grid) return;
    const cards = [...grid.children];
    const radius = directory.querySelector('[data-radius]');
    const saved = directory.querySelector('[data-saved]');
    const compare = directory.querySelector('[data-compare]');
    const locationButton = directory.querySelector('[data-near]');
    const note = directory.querySelector('[data-location-note]');
    const key = 'salonmitra-saved-salons';
    let favorites = new Set();
    try {
        const stored = JSON.parse(localStorage.getItem(key) ?? '[]');
        if (Array.isArray(stored)) favorites = new Set(stored.filter(value => typeof value === 'string'));
    } catch { /* The directory remains usable without storage. */ }
    const checkbox = card => card.querySelector('[data-choice] input');
    const pressed = button => button.getAttribute('aria-pressed') === 'true';
    const toggle = button => button.setAttribute('aria-pressed', String(!pressed(button)));
    function render() {
        const limit = Number(radius.querySelector('select').value) || Infinity;
        const selected = cards.filter(card => checkbox(card).checked);
        compare.disabled = selected.length < 2 && !pressed(compare);
        for (const card of cards) {
            card.querySelector('[data-save]').setAttribute('aria-pressed', String(favorites.has(card.dataset.key)));
            card.hidden = pressed(compare) ? !checkbox(card).checked :
                (pressed(saved) && !favorites.has(card.dataset.key)) || (limit !== Infinity && Number(card.dataset.distance ?? Infinity) > limit);
        }
        directory.querySelector('[data-no-visible]').hidden = cards.some(card => !card.hidden);
    }
    for (const card of cards) {
        const button = card.querySelector('[data-save]');
        button.hidden = false;
        card.querySelector('[data-choice]').hidden = false;
        checkbox(card).addEventListener('change', () => {
            if (cards.filter(item => checkbox(item).checked).length < 2) compare.setAttribute('aria-pressed', 'false');
            render();
        });
        button.addEventListener('click', () => {
            const slug = card.dataset.key;
            if (favorites.has(slug)) favorites.delete(slug);
            else favorites.add(slug);
            try { localStorage.setItem(key, JSON.stringify([...favorites].slice(-100))); } catch { /* Use the current page. */ }
            render();
        });
    }
    for (const button of [saved, compare]) {
        button.hidden = false;
        button.addEventListener('click', () => { toggle(button); render(); });
    }
    radius.addEventListener('change', render);
    if (navigator.geolocation) {
        locationButton.hidden = false;
        locationButton.addEventListener('click', () => {
            locationButton.disabled = true;
            navigator.geolocation.getCurrentPosition(({ coords }) => {
                const radians = n => n * Math.PI / 180;
                for (const card of cards.filter(c => c.dataset.lat && c.dataset.lng)) {
                    const latitude = Number(card.dataset.lat);
                    const longitude = Number(card.dataset.lng);
                    const h = Math.sin(radians(latitude - coords.latitude) / 2) ** 2 +
                        Math.cos(radians(coords.latitude)) * Math.cos(radians(latitude)) *
                        Math.sin(radians(longitude - coords.longitude) / 2) ** 2;
                    const distance = 12742 * Math.asin(Math.min(1, Math.sqrt(h)));
                    card.dataset.distance = distance;
                    card.querySelector('[data-km]').textContent = distance.toFixed(1) + ' km';
                }
                cards.sort((a, b) => Number(a.dataset.distance ?? Infinity) - Number(b.dataset.distance ?? Infinity));
                for (const card of cards) grid.append(card);
                radius.hidden = false;
                note.textContent = directory.querySelector('[data-distance]').content.textContent;
                locationButton.disabled = false;
                render();
            }, () => {
                note.textContent = directory.querySelector('[data-denied]').content.textContent;
                locationButton.disabled = false;
            }, { timeout: 10000, maximumAge: 60000 });
        });
    }
    render();
})();
