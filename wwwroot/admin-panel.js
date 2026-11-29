const toggle = document.querySelector(".admin-mobile-toggle");
const sidebar = document.querySelector("#admin-sidebar");

function setMenu(open) {
    toggle.setAttribute("aria-expanded", String(open));
    sidebar.classList.toggle("is-open", open);
    if (open) sidebar.querySelector("nav a").focus();
}

toggle.addEventListener("click", () => setMenu(toggle.getAttribute("aria-expanded") !== "true"));
document.addEventListener("keydown", event => {
    if (event.key === "Escape" && toggle.getAttribute("aria-expanded") === "true") {
        setMenu(false);
        toggle.focus();
    }
});
