const taskGrid = document.querySelector(".task-grid");
if (taskGrid) {
    let refreshing = false;
    const cards = new Map([...taskGrid.querySelectorAll("[data-task-progress]")]
        .map(card => [card.dataset.taskProgress, card]));

    async function refreshTaskProgress() {
        if (refreshing || document.hidden) return;
        refreshing = true;
        try {
            const response = await fetch(taskGrid.dataset.progressUrl, { cache: "no-store" });
            if (!response.ok) return;
            const { tasks, demoTime } = await response.json();
            const clock = document.querySelector("#demo-sidebar-time");
            if (clock && demoTime) clock.textContent = demoTime;

            for (const task of tasks) {
                const card = cards.get(task.id);
                if (!card) continue;

                const statusTag = card.querySelector("[data-task-status]");
                statusTag.textContent = task.status;
                statusTag.dataset.taskStatus = task.status;
                const meter = card.querySelector("meter");
                if (meter) {
                    card.querySelector("[data-slack-used]").textContent = `${task.slackUsedPercent}%`;
                    meter.value = task.slackUsedPercent;
                    meter.dataset.slackBand = Math.min(3, Math.floor(task.slackUsedPercent / 25));
                }
                const dialog = document.getElementById(card.dataset.open);
                dialog.querySelector("[data-task-status]").textContent = task.status;
                const done = dialog.querySelector("[data-mark-done]");
                if (done) done.hidden = !task.canComplete || task.status === "Done";
            }
        } catch {
            // Keep the current values and retry on the next update.
        } finally {
            refreshing = false;
        }
    }

    setInterval(refreshTaskProgress, taskGrid.dataset.demo === "true" ? 1500 : 60_000);
    document.addEventListener("visibilitychange", refreshTaskProgress);
}
