// Camera scanning of barcodes and QR codes. A code found is typed into the barcode box, as a hand scanner would.
(() => {
    const open = document.getElementById('scanOpen');
    const box = document.getElementById('scanBox');
    const video = document.getElementById('scanVideo');
    const message = document.getElementById('scanMessage');
    const input = document.getElementById('barcode');
    if (!open) return;
    let reader;

    function stop() {
        reader?.reset();
        reader = null;
        box.hidden = true;
    }

    open.addEventListener('click', async () => {
        if (!box.hidden) { stop(); return; }
        box.hidden = false;
        message.textContent = 'Point the camera at the code.';
        if (!navigator.mediaDevices?.getUserMedia) {
            message.textContent = 'This browser gives no camera access. Camera scanning needs HTTPS.';
            return;
        }
        reader = new window.ZXing.BrowserMultiFormatReader();
        try {
            await reader.decodeFromConstraints({ video: { facingMode: 'environment' } }, video, result => {
                if (!result) return;
                input.value = result.getText();
                stop();
                input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
            });
        } catch {
            message.textContent = 'The camera could not be opened. Allow camera access, or type the code.';
        }
    });
    document.getElementById('scanClose').addEventListener('click', stop);
})();
