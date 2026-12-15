(() => {
    const storageKey = "nesiller.portal.progress";
    let progress;
    try {
        progress = JSON.parse(localStorage.getItem(storageKey)) || {};
    } catch {
        progress = {};
    }

    function save() {
        try {
            localStorage.setItem(storageKey, JSON.stringify(progress));
            return true;
        } catch {
            return false;
        }
    }

    const lessonPage = document.querySelector("[data-course][data-lesson]");
    if (lessonPage) {
        const course = lessonPage.dataset.course;
        const number = Number(lessonPage.dataset.lesson);
        const current = progress[course] ?? { completed: [] };
        current.last = number;
        progress[course] = current;
        save();

        const button = document.querySelector("#lesson-complete");
        const status = document.querySelector("#lesson-status");
        function renderCompletion() {
            const done = current.completed.includes(number);
            button.textContent = done ? "Tamamlandı" : "Dersi tamamladım";
            button.disabled = done;
            for (const link of lessonPage.querySelectorAll("[data-lesson-link]")) {
                link.classList.toggle("done", current.completed.includes(Number(link.dataset.lessonLink)));
            }
        }

        button.hidden = false;
        renderCompletion();
        button.addEventListener("click", () => {
            current.completed.push(number);
            if (!save()) {
                current.completed.pop();
                status.textContent = "İlerleme bu tarayıcıya kaydedilemedi.";
                return;
            }
            renderCompletion();
            status.textContent = "Ders tamamlandı.";
        });
    }

    for (const card of document.querySelectorAll("[data-progress-course]")) {
        const id = card.dataset.progressCourse;
        const item = progress[id];
        const count = Number(card.dataset.lessonCount);
        if (!item || !Number.isInteger(item.last) || item.last < 1 || item.last > count) continue;
        card.hidden = false;
        document.querySelector("#no-progress").hidden = true;
        card.querySelector("[data-progress-summary]").textContent =
            `${item.completed.filter(n => n >= 1 && n <= count).length} / ${count} ders tamamlandı`;
        card.querySelector("[data-progress-link]").href = `/egitimler/${id}/ders/${item.last}`;
    }
})();

for (const logo of document.querySelectorAll("[data-brand-logo]")) {
    const fallback = () => {
        if (!logo.src.endsWith("/media/portal-book.svg")) logo.src = "/media/portal-book.svg";
    };
    logo.addEventListener("error", fallback);
    if (logo.complete && !logo.naturalWidth) fallback();
}
