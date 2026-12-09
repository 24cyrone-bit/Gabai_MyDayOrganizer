const board = document.querySelector("#schedule-content");
const scheduleStatus = document.querySelector("#schedule-status");
const simulation = board.dataset.simulation === "true";
let request;
const settingsKey = simulation ? "gabai.demo.schedule.settings" : "gabai.schedule.settings";
let playing = board.querySelector("[data-simulation-playing]")?.dataset.simulationPlaying === "true";
function refreshUrl() {
    const url = new URL(board.dataset.url, location.href);
    const page = new URL(location.href);
    for (const name of ["date", "taskId"]) {
        const value = page.searchParams.get(name);
        if (value) url.searchParams.set(name, value);
    }
    try {
        const saved = new URLSearchParams(localStorage.getItem(settingsKey) ?? "");
        for (const name of ["workStart", "preferredOffset"]) {
            if (saved.has(name)) url.searchParams.set(name, saved.get(name));
        }
    } catch {
        // Use server defaults if browser storage is unavailable.
    }
    url.searchParams.set("timeline", "true");
    return url;
}

function scrollToCard(scroll, card) {
    if (!card) return;
    scroll.scrollTop = Math.max(0, card.offsetTop - 24);
}

function animateClearedCard(track, card) {
    const ghost = card.cloneNode(true);
    ghost.removeAttribute("href");
    ghost.removeAttribute("data-task");
    ghost.style.removeProperty("grid-row");
    ghost.setAttribute("aria-hidden", "true");
    ghost.classList.add("schedule-task-exit");
    Object.assign(ghost.style, {
        top: `${card.offsetTop}px`,
        left: `${card.offsetLeft}px`,
        width: `${card.offsetWidth}px`,
        height: `${card.offsetHeight}px`
    });
    track.append(ghost);
    const animation = ghost.animate([
        { opacity: 1, transform: "translateY(0)" },
        { opacity: 0, transform: "translateY(-24px)" }
    ], { duration: 240, easing: "ease-out" });
    animation.finished.then(() => ghost.remove(), () => ghost.remove());
}

function updateSchedule(html) {
    const template = document.createElement("template");
    template.innerHTML = html;
    if (board.innerHTML.trim() === template.innerHTML.trim()) return;

    const clock = template.content.querySelector("[data-simulation-clock]")?.dataset.simulationClock;
    if (simulation && clock) {
        document.querySelector("#simulation-clock").textContent = clock;
        document.querySelector("#demo-sidebar-time").textContent = clock;
        playing = template.content.querySelector("[data-simulation-playing]").dataset.simulationPlaying === "true";
        document.querySelector("#simulation-play").textContent = playing ? "Pause simulation" : "Start simulation";
    }

    const oldScroll = board.querySelector(".schedule-scroll");
    const scrollTop = oldScroll.scrollTop;
    const oldDay = board.querySelector("#schedule-day-title").textContent;
    const oldCards = [...oldScroll.querySelectorAll("[data-task]")];
    const oldFirst = oldCards[0];
    const nextCards = [...template.content.querySelectorAll("[data-task]")];
    const remaining = new Set(nextCards.map(card => card.dataset.task));
    const sameDay = oldDay === template.content.querySelector("#schedule-day-title").textContent;
    const firstCleared = oldFirst && !remaining.has(oldFirst.dataset.task);
    const reduceMotion = matchMedia("(prefers-reduced-motion: reduce)").matches;
    const focused = board.contains(document.activeElement) ? document.activeElement : null;
    const oldPositions = new Map(oldCards.map(card => [card.dataset.task, card.offsetTop - scrollTop]));
    const oldFirstTop = oldFirst?.offsetTop;
    const nextFirst = nextCards[0];

    // Capture the exit positions before replacing the old timeline.
    const track = template.content.querySelector(".schedule-track");
    if (sameDay && !firstCleared && !reduceMotion) {
        for (const card of oldCards) {
            if (!remaining.has(card.dataset.task) && card.offsetTop + card.offsetHeight > scrollTop
                && card.offsetTop < scrollTop + oldScroll.clientHeight) {
                animateClearedCard(track, card);
            }
        }
    }

    board.replaceChildren(template.content);
    const scroll = board.querySelector(".schedule-scroll");
    scroll.scrollTop = scrollTop;

    // Anchor the first card before painting so changes never scroll the cards downward.
    const anchorChanged = nextFirst && (!sameDay || oldFirst?.dataset.task !== nextFirst.dataset.task
        || oldFirstTop !== nextFirst.offsetTop);
    if (anchorChanged) scrollToCard(scroll, nextFirst);

    if (focused) {
        const replacement = focused === oldScroll ? scroll
            : focused.id ? document.getElementById(focused.id)
            : [...board.querySelectorAll("a")].find(link => link.href === focused.href);
        (replacement ?? (anchorChanged ? nextFirst : null) ?? scroll).focus({ preventScroll: true });
    }

    if (reduceMotion) return;
    for (const card of board.querySelectorAll("[data-task]")) {
        const previous = oldPositions.get(card.dataset.task);
        const current = card.offsetTop - scroll.scrollTop;
        const distance = card === nextFirst && anchorChanged
            ? Math.max(24, (previous ?? current) - current)
            : (previous ?? current) - current;
        if (distance <= 0) continue;
        card.animate([{ transform: `translateY(${Math.min(distance, 96)}px)` }, { transform: "none" }],
            { duration: 300, easing: "ease-out" });
    }
}

async function refresh() {
    request?.abort();
    const current = new AbortController();
    request = current;
    try {
        const response = await fetch(refreshUrl(), { cache: "no-store", signal: current.signal });
        if (!response.ok) throw new Error();
        const html = await response.text();
        if (current.signal.aborted) return;
        updateSchedule(html);
        scheduleStatus.textContent = "";
    } catch (error) {
        if (error.name !== "AbortError") scheduleStatus.textContent = "The schedule could not refresh. It will retry automatically.";
    }
}

const initialScroll = board.querySelector(".schedule-scroll");
scrollToCard(initialScroll, initialScroll.querySelector("[data-task]"));
refresh();
// REPLAN EVERY MINUTE IN REGULAR MODE.
setInterval(() => {
    if (!simulation || !playing) refresh();
}, 60_000);
// REPLAN AFTER A SAVED TASK CHANGE.
if ("BroadcastChannel" in window) {
    const taskChanges = new BroadcastChannel("gabai.task-changes");
    taskChanges.addEventListener("message", event => {
        if (event.data === "task-changed") refresh();
    });
}
document.addEventListener("visibilitychange", () => { if (!document.hidden) refresh(); });
window.addEventListener("storage", event => {
    if (event.key === settingsKey && !document.hidden) refresh();
});

if (simulation) {
    const form = document.querySelector("#simulation-playback");
    const play = document.querySelector("#simulation-play");
    const reset = document.querySelector("#simulation-reset");
    let changing = false;

    async function control(command) {
        changing = play.disabled = reset.disabled = true;
        try {
            const data = new FormData(form);
            data.set("command", command);
            const result = await fetch(form.action, { method: "POST", body: data });
            if (!result.ok) throw new Error();
            await refresh();
        } catch {
            scheduleStatus.textContent = "Could not update the demo clock.";
        } finally {
            changing = play.disabled = reset.disabled = false;
        }
    }

    play.addEventListener("click", () => control(playing ? "pause" : "play"));
    reset.addEventListener("click", () => control("reset"));
    // REPLAN EVERY 1.5 SECONDS WHILE THE DEMO PLAYS.
    setInterval(() => { if (playing && !changing && !document.hidden) refresh(); }, 1500);
}
