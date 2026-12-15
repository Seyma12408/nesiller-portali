(() => {
    const toggle = document.querySelector('[data-menu-toggle]');
    const drawer = document.getElementById('mobile-drawer');
    const backdrop = document.querySelector('.drawer-backdrop');
    const header = document.querySelector('body > header');
    if (!toggle || !drawer || !backdrop || !header) return;

    const desktop = window.matchMedia('(min-width: 851px)');
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    let closeTimer;

    const isOpen = () => document.body.classList.contains('menu-open');

    function placeDrawer() {
        document.documentElement.style.setProperty('--drawer-top', `${Math.max(0, header.getBoundingClientRect().bottom)}px`);
    }

    function open() {
        clearTimeout(closeTimer);
        placeDrawer();
        drawer.hidden = false;
        backdrop.hidden = false;
        drawer.getBoundingClientRect();
        document.body.classList.add('menu-open');
        toggle.setAttribute('aria-expanded', 'true');
        toggle.setAttribute('aria-label', 'Menüyü kapat');
        drawer.focus({ preventScroll: true });
    }

    function close(returnFocus = true) {
        if (!isOpen()) return;
        document.body.classList.remove('menu-open');
        toggle.setAttribute('aria-expanded', 'false');
        toggle.setAttribute('aria-label', 'Menüyü aç');
        const hide = () => { drawer.hidden = true; backdrop.hidden = true; };
        if (reducedMotion.matches || desktop.matches) hide();
        else closeTimer = setTimeout(hide, 300);
        if (returnFocus) toggle.focus();
    }

    toggle.addEventListener('click', () => (isOpen() ? close() : open()));
    backdrop.addEventListener('click', () => close());
    drawer.addEventListener('click', event => {
        if (event.target.closest('a')) close(false);
    });

    document.addEventListener('keydown', event => {
        if (!isOpen()) return;
        if (event.key === 'Escape') {
            close();
            return;
        }
        if (event.key !== 'Tab') return;
        const items = [toggle, ...drawer.querySelectorAll('a, summary')].filter(el => el.offsetParent !== null);
        const first = items[0];
        const last = items[items.length - 1];
        if (event.shiftKey && document.activeElement === first) {
            event.preventDefault();
            last.focus();
        } else if (!event.shiftKey && document.activeElement === last) {
            event.preventDefault();
            first.focus();
        }
    });

    window.addEventListener('resize', () => { if (isOpen()) placeDrawer(); });
    desktop.addEventListener('change', event => { if (event.matches) close(false); });
})();
