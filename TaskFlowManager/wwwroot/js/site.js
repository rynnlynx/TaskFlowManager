// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// Auto-submit a form when a marked field changes
document.addEventListener('change', function (e) {
    const el = e.target;
    if ((el instanceof HTMLSelectElement || el instanceof HTMLInputElement)
        && el.hasAttribute('data-autosubmit') && el.form) {
        el.form.submit();
    }
});

// Ask before submitting a form that has data-confirm
document.addEventListener('submit', function (e) {
    const form = e.target;
    const msg = form instanceof HTMLFormElement ? form.dataset.confirm : null;
    if (msg && !confirm(msg)) e.preventDefault();
});

// Make a whole table row clickable
document.addEventListener('click', function (e) {
    const target = e.target;
    if (!(target instanceof Element)) return;

    // Don't hijack clicks on buttons, links, dropdowns, or forms inside the row
    if (target.closest('a, button, select, input, textarea, label, form')) return;

    const row = target.closest('tr[data-href]');
    if (row instanceof HTMLElement && row.dataset.href) {
        window.location.href = row.dataset.href;
    }
});