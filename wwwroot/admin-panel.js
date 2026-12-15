const shell = document.querySelector(".admin-shell");
const toggle = document.querySelector(".admin-mobile-toggle");
const sidebar = document.querySelector("#admin-sidebar");
const desktop = matchMedia("(min-width: 861px)");
let desktopOpen = true;
try { desktopOpen = localStorage.getItem("nesiller-sidebar") !== "closed"; } catch {}
let mobileOpen = false;

function renderMenu() {
    shell.classList.toggle("sidebar-closed", !desktopOpen);
    sidebar.classList.toggle("is-open", !desktop.matches && mobileOpen);
    toggle.setAttribute("aria-expanded", String(desktop.matches ? desktopOpen : mobileOpen));
}

toggle.addEventListener("click", () => {
    if (desktop.matches) {
        desktopOpen = !desktopOpen;
        try { localStorage.setItem("nesiller-sidebar", desktopOpen ? "open" : "closed"); } catch {}
    } else {
        mobileOpen = !mobileOpen;
    }
    renderMenu();
});

desktop.addEventListener("change", renderMenu);
document.addEventListener("keydown", event => {
    if (event.key === "Escape" && !desktop.matches && mobileOpen) {
        mobileOpen = false;
        renderMenu();
        toggle.focus();
    }
});
renderMenu();

for (const control of document.querySelectorAll("[data-permissions]")) {
    control.addEventListener("click", () => {
        const mode = control.dataset.permissions;
        const group = mode === "group" ? control.closest("fieldset") : control.form;
        const checks = Array.from(group.querySelectorAll('input[name="permissions"]'));
        const selected = mode === "all" || (mode === "group" && checks.some(check => !check.checked));
        for (const check of checks) check.checked = selected;
    });
}
