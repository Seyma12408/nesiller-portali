const fieldsetList = document.querySelector("#lesson-fields");
document.querySelector("#add-lesson")?.addEventListener("click", () => {
    const row = fieldsetList.firstElementChild.cloneNode(true);
    const index = fieldsetList.children.length;
    for (const field of row.querySelectorAll("input, textarea")) {
        field.name = field.name.replace(/^Lessons\[\d+\]/, `Lessons[${index}]`);
        field.value = "";
        field.defaultValue = "";
    }
    fieldsetList.append(row);
    row.querySelector("input").focus();
});
