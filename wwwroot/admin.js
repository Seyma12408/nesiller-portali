const fieldsetList = document.querySelector("#lesson-fields");
if (fieldsetList) {
    const template = fieldsetList.firstElementChild.cloneNode(true);
    function renumber() {
        [...fieldsetList.children].forEach((row, index) => {
            row.querySelector("legend").textContent = `Ders ${index + 1}`;
            row.querySelector(".lesson-remove").disabled = fieldsetList.children.length === 1;
            for (const field of row.querySelectorAll("input, textarea")) {
                field.name = field.name.replace(/^Lessons\[\d+\]/, `Lessons[${index}]`);
            }
        });
    }

    document.querySelector("#add-lesson").addEventListener("click", () => {
        const row = template.cloneNode(true);
        for (const field of row.querySelectorAll("input, textarea")) {
            field.value = "";
            field.defaultValue = "";
        }
        fieldsetList.append(row);
        renumber();
        row.querySelector("input:not([type=hidden])").focus();
    });

    fieldsetList.addEventListener("click", event => {
        const button = event.target.closest(".lesson-remove");
        if (!button || fieldsetList.children.length === 1) return;
        const row = button.closest("fieldset");
        const next = row.nextElementSibling ?? row.previousElementSibling;
        row.remove();
        renumber();
        next.querySelector("input:not([type=hidden])").focus();
    });

    renumber();
}
