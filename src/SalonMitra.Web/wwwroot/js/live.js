// New notifications and calendar changes arrive without reloading the page.
if (window.signalR) {
    const connection = new signalR.HubConnectionBuilder().withUrl('/hubs/live').withAutomaticReconnect().configureLogging(signalR.LogLevel.None).build();

    function banner(text, link, label) {
        const box = document.createElement('div');
        box.className = 'live-toast';
        box.setAttribute('role', 'status');
        box.append(Object.assign(document.createElement('span'), { textContent: text }));
        box.append(Object.assign(document.createElement('a'), { href: link, textContent: label }));
        document.body.appendChild(box);
        setTimeout(() => box.remove(), 8000);
    }

    connection.on('notify', title => {
        const badge = document.querySelector('[data-unread]');
        if (badge) {
            badge.textContent = Number(badge.textContent || 0) + 1;
            badge.hidden = false;
        }
        banner(title, '/Notifications', 'View');
    });
    // The calendar is not reloaded under someone who is typing; they choose when.
    connection.on('appointments', () => {
        if (document.querySelector('[data-live="appointments"]') && !document.querySelector('.live-toast'))
            banner('The calendar has changed.', location.href, 'Refresh');
    });
    connection.start().catch(() => { });
}
