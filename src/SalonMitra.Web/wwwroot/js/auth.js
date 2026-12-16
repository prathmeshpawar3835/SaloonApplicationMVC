// Sign-in screens: show or hide the password, warn about Caps Lock, and show that the form is being sent.
(() => {
  for (const eye of document.querySelectorAll('[data-reveal]')) {
    const input = eye.parentElement.querySelector('input');
    eye.addEventListener('click', () => {
      const show = input.type === 'password';
      input.type = show ? 'text' : 'password';
      eye.setAttribute('aria-pressed', String(show));
    });
    const caps = eye.closest('[data-auth]')?.querySelector('[data-caps]');
    if (caps) input.addEventListener('keyup', e => { caps.hidden = !e.getModifierState?.('CapsLock'); });
  }
  for (const form of document.querySelectorAll('form[data-auth]')) {
    form.addEventListener('submit', () => form.querySelector('.auth-submit')?.classList.add('is-busy'));
  }
  // Coming back with the Back button restores the page as it was left, so clear the spinner.
  window.addEventListener('pageshow', () => document.querySelectorAll('.auth-submit.is-busy').forEach(b => b.classList.remove('is-busy')));
})();
