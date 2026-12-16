// Opens the gateway's window. The result is only trusted after the server checks its signature.
const button = document.getElementById('pay');
const form = document.getElementById('done');
button.addEventListener('click', () => {
    if (!window.Razorpay) { alert('The payment window could not load. Check your connection.'); return; }
    new window.Razorpay({
        key: button.dataset.key,
        order_id: button.dataset.order,
        name: button.dataset.name,
        handler: response => {
            for (const name of ['razorpay_order_id', 'razorpay_payment_id', 'razorpay_signature']) form.elements[name].value = response[name];
            form.submit();
        }
    }).open();
});
