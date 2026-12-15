const lessonNavigation = document.querySelector('[data-lesson-tabs]');
if (lessonNavigation) {
    const tabs = Array.from(lessonNavigation.querySelectorAll('a'));
    const panels = tabs.map(tab => document.querySelector(tab.hash));
    function select(anchor) {
        const index = Math.max(0, tabs.findIndex(tab => tab.hash === anchor));
        tabs.forEach((tab, i) => {
            if (i === index) tab.setAttribute('aria-current', 'location');
            else tab.removeAttribute('aria-current');
            panels[i].hidden = i !== index;
        });
    }
    lessonNavigation.addEventListener('click', event => {
        const tab = event.target.closest('a');
        if (!tab) return;
        event.preventDefault();
        history.replaceState(null, '', tab.hash);
        select(tab.hash);
    });
    window.addEventListener('hashchange', () => select(location.hash));
    select(location.hash || '#materyaller');
}

const lessonStart = document.querySelector('.lesson-start');
if (lessonStart) {
    const player = lessonStart.parentElement.querySelector('video');
    lessonStart.hidden = false;
    lessonStart.addEventListener('click', async () => {
        try {
            await player.play();
            player.focus();
        } catch {
            player.focus();
        }
    });
    player.addEventListener('playing', () => { lessonStart.hidden = true; });
    player.addEventListener('pause', () => { lessonStart.hidden = false; });
}
