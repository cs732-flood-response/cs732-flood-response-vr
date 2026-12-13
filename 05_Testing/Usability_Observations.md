# Usability Observations

Updated 2026-12-12.

## 1. Who tested and how

- **Testers:** the two team members, Reem Mohammed and Mona Al-Kharraz. No outside participants took part, so there is no questionnaire score (for example SUS).
- **Device:** PC, desktop version (keyboard and mouse). No headset was available.
- **Method:** both members played every stage during development. Each stage of the game was played from start to end. Problems with seeing, reading, moving or understanding the task were written down, fixed and checked again in the next stage.
- **AI server:** live mode during the stage tests; the final run used the Windows build.

## 2. Full runs on the final version

| Run | Date | Build | Tasks | Time | Correct decisions | Mistakes | Score / rank | SANAD questions | Notes |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 2026-12-12 15:24 | Final | 7/7 | 18:40 | 9 | 7 | 115 / A | 0 | First full run of the final version; no time bonus (over 6 minutes) |
| 2 | 2026-12-12 17:02 | Final | 7/7 | 02:44 | 9 | 1 | 155 / S | 0 | Second run: much faster once the tasks were known; Abu Fahad convinced with the respectful preset |

Both runs come from `logs/results_log.txt`. SANAD was not needed in either run; the task list and the top bar were enough for the team.

## 3. Issues found in the team play tests

| # | Observation | Severity (1-3) | Action | Status |
|---|---|---|---|---|
| 1 | Abu Fahad let go of the player's hand every few seconds during the escort | 3 | Player speed cap matched to his walking speed | Fixed 2026-12-10 |
| 2 | Arabic text typed to Abu Fahad showed as squares | 2 | Noto Sans Arabic added as a fallback font | Fixed 2026-12-10 |
| 3 | It was not clear who to rescue first | 2 | Rule changed after Reem Mohammed's feedback: Abu Fahad first, then the driver; SANAD gives the same answer | Fixed 2026-12-10 |
| 4 | Text on the start screen looked slanted | 2 | Screen made upright | Fixed, confirmed 2026-12-12 |
| 5 | Orange "sunset" band at the horizon did not match a storm | 1 | Sky made darker and greyer | Fixed, confirmed 2026-12-12 |
| 6 | The carried sandbag covered half of the PC screen | 3 | Bag held lower and to the right | Fixed; Task 6 completed in the final run |
| 7 | Square spray particles looked broken | 1 | Soft particle material | Fixed 2026-11-26 |
| 8 | No rain sound, thunder too quiet; the storm did not feel urgent | 2 | Rain and thunder played as 2D ambient sounds | Fixed 2026-11-26 |
| 9 | The SANAD radio was too close and tall and covered the view; its text was small | 2 | Wide, short radio in the lower right, bigger text, buttons in one row | Fixed 2026-12-12 |
| 10 | SANAD said "walk west along the south pavement", but the player cannot see compass directions | 2 | SANAD now names visible landmarks (signs, truck, ambulance, yellow arrow, left / right) | Fixed 2026-12-12 |
| 11 | A missed lifebuoy throw was lost in the current | 3 | A missed throw stays on the rope and is pulled back | Fixed 2026-12-12 |

Severity: 1 = cosmetic, 2 = slows the player down, 3 = blocks or breaks a task.

## 4. Design decisions for comfort and ease of use

| Area | Decision | Reason |
|---|---|---|
| Intro | The intro can be skipped (Space) | Players who replay do not wait |
| Ending | Fade to black, "Taking everyone upstairs...", no stair climbing | No height discomfort |
| Start screen | One upright screen with the alert, tasks and controls | Clear, readable text |
| HUD | Small top bar (task, score, time); details only on H | Less clutter on screen |
| Results | Shown in front of the player, with RESTART (or Enter) | No searching for the results |
| Conversation | 3 preset replies always shown; typing is optional; at most 8 typed turns | The task can always be finished |
| Errors | Explained, never a hard reset | Learning, not punishment |
| PC carrying | Carried sandbag held low in the corner of the screen | The player can see where to walk |
| Culture | Abu Fahad treated with respect; Arabic input understood | Local users |
| Safety | "Training scenario" on the alert; SANAD sends real emergencies to 911 | Avoid misuse |

## 5. Limits of this test

Only the two developers tested the game. They knew the tasks, so real first-time players may need more time and more help from SANAD. A test with new players is listed as future work in the technical report.
