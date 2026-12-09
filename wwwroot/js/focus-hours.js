const focusForm = document.querySelector("#focus-hours-form");
const focusStatus = document.querySelector("#focus-hours-status");
const focusError = document.querySelector("#focus-hours-error");
const focusStorageKey = focusForm.dataset.demo === "true" ? "gabai.demo.schedule.settings" : "gabai.schedule.settings";

function timeMinutes(value) {
    const [hour, minute] = value.split(":").map(Number);
    return hour * 60 + minute;
}

function timeValue(minutes) {
    const minute = minutes % 1440;
    return [Math.floor(minute / 60), minute % 60].map(value => String(value).padStart(2, "0")).join(":");
}

function updateHoursPreview() {
    const wake = timeMinutes(focusForm.elements.workStart.value);
    const selectedFocus = timeMinutes(focusForm.elements.focusStart.value);
    const focus = wake + (selectedFocus - wake + 1440) % 1440;
    const display = minutes => timeValue(minutes) + (minutes >= 1440 ? " next day" : "");
    document.querySelector("#wake-end").textContent = display(wake + 960);
    document.querySelector("#focus-end").textContent = display(focus + 240);
    document.querySelector("#locked-hours").textContent = `${display(wake + 960)} to ${display(wake + 1440)}`;
}

focusForm.addEventListener("change", updateHoursPreview);

function loadFocusHours() {
    focusError.textContent = "";
    try {
        const saved = new URLSearchParams(localStorage.getItem(focusStorageKey) ?? "");
        const start = saved.get("workStart") ?? "08:00";
        const offset = Number(saved.get("preferredOffset") ?? 8);
        focusForm.elements.workStart.value = start;
        focusForm.elements.focusStart.value = timeValue(timeMinutes(start) + offset * 15);
    } catch {
        focusError.textContent = "Browser storage is unavailable.";
    }
    updateHoursPreview();
}

for (const button of document.querySelectorAll('[data-open="focus-hours-dialog"]')) {
    button.addEventListener("click", loadFocusHours);
}

focusForm.addEventListener("submit", event => {
    event.preventDefault();
    const { workStart, focusStart } = focusForm.elements;
    const offset = (timeMinutes(focusStart.value) - timeMinutes(workStart.value) + 1440) % 1440;
    if (!Number.isFinite(offset) || offset > 720 || offset % 15 !== 0) {
        focusError.textContent = "Choose a focus start within 12 hours of the workday start.";
        return;
    }

    try {
        const settings = new URLSearchParams({ workStart: workStart.value, preferredOffset: offset / 15 });
        localStorage.setItem(focusStorageKey, settings.toString());
        if (focusForm.dataset.demo === "true") {
            const secure = location.protocol === "https:" ? "; Secure" : "";
            document.cookie = `gabai-demo-hours=${timeMinutes(workStart.value)}-${offset / 15}; Path=/; Max-Age=31536000; SameSite=Lax${secure}`;
        }
    } catch {
        focusError.textContent = "Your browser could not save these hours.";
        return;
    }

    focusForm.closest("dialog").close();
    focusStatus.hidden = false;
    focusStatus.textContent = "Focus Hours saved.";
});
