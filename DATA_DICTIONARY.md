# Gabai data dictionary

## MongoDB collections

| Collection | Purpose |
| --- | --- |
| `users` | Regular accounts and the Gabai Demo account. |
| `TaskItems` | Regular users' tasks. Each task belongs to one user. |
| `GabaiDemoTasks` | Tasks belonging to the demo account. Uses the same fields as `TaskItems`. |

### `users`

| Field | BSON type | Required | Meaning |
| --- | --- | --- | --- |
| `_id` | ObjectId | Yes | Account identifier. Task documents reference this value through `OwnerId`. |
| `Username` | String | Yes | Sign-in name, trimmed and limited to 64 characters. Sign-up checks whether the name is already taken. |
| `Password` | String | Yes | Password hash for accounts created by the app. A successful sign-in upgrades a legacy plaintext value to a hash. |

### `TaskItems` and `GabaiDemoTasks`

| Field | BSON type | Required | Meaning |
| --- | --- | --- | --- |
| `_id` | ObjectId | Yes | Task identifier. |
| `OwnerId` | ObjectId | Yes for app access | References `users._id`. Gabai sets it from the signed-in account when creating a task. Tasks without an owner are inaccessible through the app. |
| `Name` | String | Yes | Task title, up to 100 characters. |
| `Note` | String or null | No | Optional description, up to 1,000 characters. |
| `Difficulty` | Int32 | Yes | `0` Easy, `1` Medium, `2` Hard, or `3` Deep focus. |
| `Duration` | String | Yes | .NET `TimeSpan` serialized as a string, for example `00:30:00`. The form accepts whole minutes in increments of 15. Maximums are 15 minutes for Easy, 30 for Medium, 60 for Hard, and 120 for Deep focus. |
| `Priority` | Int32 | Yes | `0` Low, `1` Medium, or `2` High. The add form defaults to Medium. |
| `Deadline` | DateTime | Yes | UTC finish-by timestamp. The form combines a local date and quarter-hour time before converting to UTC. |
| `IsDone` | Boolean | Yes | Whether the task is saved as completed. New tasks start at `false`. Simulated completion is calculated separately. |

One user can own many tasks. Gabai checks `OwnerId` when listing, opening, editing, completing, or deleting a task. MongoDB stores the reference and the application enforces access.

## Scheduling inputs and derived values

| Value | Type | Source and meaning |
| --- | --- | --- |
| Wake time | Local time | Start of the 16-hour workday, in 15-minute increments. |
| Focus start | Local time | Start of the four-hour Focus Hours window. The window must fit entirely within the workday. |
| Focus offset | Integer | Number of quarter-hour blocks from wake time to Focus Hours. Valid range is 0 through 48. |
| Slack | Duration | Time until the deadline minus the time reserved for the task. |
| Slack used | Integer percentage | Portion of the scheduler's 48-hour slack window already used, bounded to 0–100%. Done tasks display 100%. |
| Placement score | Number | Combines initial priority, difficulty, duration in blocks, and deadline pressure. |
| Status | Derived label | **Done** for completed tasks, **Missed** after the deadline, **Urgent** at 12 hours of slack or less, and **Required** otherwise. |
| Scheduled slot | Local timestamp and block count | Start time and number of consecutive quarter-hour blocks allocated by the scheduler. |
| Conflict reason | Text | Why a task could not be scheduled. Shown in Bai assistant. |

Focus Hours preferences are stored in browser storage. The demo also uses a browser cookie to share the same preferences between its Tasks and Schedule views. The demo clock and account session live in server-side session state. Schedule placements, slack, status, and simulation activity are calculated on demand.

## Source files

- [User model](Models/User.cs) and [account service](Services/AccountService.cs)
- [Task model](Models/TaskItem.cs), [task form validation](ViewModels/AddTaskInputViewModel.cs), and [task storage](Services/TaskService.cs)
- [Schedule model](Models/ScheduleItem.cs), [scheduler](Services/ScheduleService.cs), and [task status calculation](Controllers/TaskController.cs)
- [Focus Hours storage](wwwroot/js/focus-hours.js), [demo clock](Services/DemoClock.cs), and [simulation playback](Services/DemoSchedule.cs)
