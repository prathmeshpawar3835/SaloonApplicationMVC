const form = document.getElementById('themeForm');
const root = document.documentElement;
const apply = input => root.style.setProperty(input.dataset.var, input.value + (input.dataset.unit || ''));
form.addEventListener('input', e => {
    if (e.target.dataset.var) apply(e.target);
    if (e.target.name === 'Mode') root.dataset.mode = e.target.value;
});
document.querySelectorAll('[data-preset]').forEach(button => button.addEventListener('click', () => {
    const d = button.dataset;
    const values = { PrimaryColor: d.primary, SidebarColor: d.sidebar, BackgroundColor: d.background, TextColor: d.text,
        ButtonColor: d.primary, ButtonTextColor: d.sidebar, SecondaryColor: d.sidebar, HeaderColor: d.mode === 'dark' ? d.background : '#ffffff' };
    for (const [name, value] of Object.entries(values)) {
        form.elements[name].value = value.toLowerCase();
        apply(form.elements[name]);
    }
    form.elements.Mode.value = d.mode;
    root.dataset.mode = d.mode;
}));
