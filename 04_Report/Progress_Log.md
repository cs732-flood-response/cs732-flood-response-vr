# Progress Log

This log is built from the development stages and the dated backups (`02_UnityProject/FloodResponseVR/Backups` and `Backups/` in the main folder). Each stage was backed up before it started. After each stage, Mona Al-Kharraz built the scene, captured the review shots and played it on the PC.

| Date | Stage (backup) | What was done |
|---|---|---|
| 2026-11-19 | First version | First project with the old scenario (a family house and a school assembly point). Mission logic, desktop rig, SANAD client and server, first tests. |
| 2026-11-24 | Stage 1, 1b (`stage1`, `stage1b`) | New scenario: "Flash flood in the old market street". Layout in the city scene: shop, pharmacy (safe building), stalled car, start point. Review shots added. |
| 2026-11-25 | Stage 1c-1f (`stage1c`-`stage1f`) | Layout decisions: pharmacy board with a red crescent, terrace ending with a fade, sandbag barrier at the pharmacy doors, overcast weather, start point fixed on a raised dry lot. |
| 2026-11-25 | Stage 2 (`stage2`) | New mission phases and tasks, 30-second penalty for a wrong first hazard, SANAD radio (R on PC, Y in VR). |
| 2026-11-25 | Stage 3 (`stage3`) | Live electrical board: sparks, flickers on the water, buzz; sparks step down with each correct breaker. |
| 2026-11-25 | Stage 4 (`stage4`) | Lifebuoy rescue of the driver; danger zone around the car. Rocketbox avatars chosen for Abu Fahad and the driver. |
| 2026-11-26 | Stage 5, 5b (`stage5`, `stage5b`) | Sandbag barrier, water coming into the pharmacy, audio fixes (rain, thunder, rushing water). Throw only from the pharmacy pavement. |
| 2026-11-27 | Stage 6 (`stage6`) | Abu Fahad as an AI character: 3 preset replies, typed text, server rules decide "convinced", prompt-injection safety, turn limit. Backend tests and AI test cases. |
| 2026-11-27 | Stage 7 (`stage7`) | Ending: fade to black, everyone placed on the terrace, results. |
| 2026-11-27 | Stage 8a, 8b-1 (`stage8a`, `stage8a2`, `stage8b1`, `stage8b1b`, `stage8b1c`) | Fixes from play tests. Abu Fahad waits away from the live board. Unity tests for Abu Fahad's rules. Test documents. Live AI test: SANAD 9/9 passed. |
| 2026-12-07 | Stage 9-9e (`stage9`-`stage9e`) | 2 filled sandbags per pharmacy door, a pile of 6 bags, the flood spreads into side lots, bigger bags, ground fix at the edge of the city. A video was sent to Reem Mohammed for feedback. |
| 2026-12-09 | Stage 10, 10b (`stage10`, `stage10b`) | Changes from Reem Mohammed's feedback: new task order (power, Abu Fahad, escort by the hand to the ambulance, driver, sandbags, terrace), ambulance and paramedic, small top bar with details on request. |
| 2026-12-10 | Stage 10c-10i (`stage10c`-`stage10i`) | Play-test fixes: start point back at the old place, Abu Fahad's route along the houses, escort speed, water levels on pavements and at the car, dry-to-wet start, siren. |
| 2026-12-10 | Stage 11-11d (`stage11`-`stage11d`) | The pharmacy moved next to the shop, so the whole rescue is on one side. One water surface with a custom shader, raised path for the escort, Arabic font fix. |
| 2026-12-10 | Stage 12a-12c (`stage12a`-`stage12c`) | Car water with foam, soft particles, the driver waits at the pharmacy wall. New calm-day intro with walking people. |
| 2026-12-11 | Stage 13 (`stage13`) | Second round of Reem Mohammed's feedback: one start table (no alert board, no briefing step), 7 tasks, results and RESTART in front of the player, Abu Fahad at a normal walking pace, the intro storm builds up slowly. |
| 2026-12-11 | Stage 13b-13e (`stage13b`-`stage13e`) | Start screen made upright, intro sky fixes, diagonal intro view, offline SANAD answers shortened, carried sandbag lower on the PC. EditMode tests: all passed. Backend tests: 35 passed. |
| 2026-12-11 | Stage 13f (`stage13f`) | "Walk him slowly" removed from SANAD and Abu Fahad texts; old documents moved to `_Old_Versions`; live AI test script updated. Live AI run: SANAD 11/11, Abu Fahad 26/26 passed. Field guide fact fixed (driver waits at the pharmacy wall, not on a crate; backup `stage13g`). Backend tests: 35 passed. |
| 2026-12-11 | Handover (`docs_2026-12-11`) | HANDOVER.md and a zip for Reem Mohammed. Documents updated (this log, report, README, tests). |
| 2026-12-12 | Stage 13h (`stage13h`) | Intro sounds: the rain loop was heard on the calm day (it was not muted). Now every scene sound is silent until the game appears; calm day with birds, leaves and a soft street hum; wind and a distant thunder only in the storm part. The fast water and the doorway pour start again after the intro. |
| 2026-12-12 | Stage 13i (`stage13i`) | SANAD radio typing: keys were collected all the time, so an old Esc cancelled the typing. Now only typed keys count, and Esc, Tab and E do nothing else while typing. Radio made wide and short in the lower right, buttons in one row. |
| 2026-12-12 | Stage 13j (`stage13j`) | Radio: bigger answer text, the hint below it, all button labels the same size ("3 POWER"). Lifebuoy: a missed throw stays on the rope and is pulled back by holding the mouse button or E (VR: trigger). |
| 2026-12-12 | Stage 13k (`stage13k`) | Radio measured on screen so it is always fully visible; hint line visible; orange TYPE button. SANAD without compass directions: landmarks (yellow arrow, shop and pharmacy signs, truck, ambulance, left / right) in the live field guide, the mock and the offline answers (all within 220 characters). Backend tests: 35 passed. |
| 2026-12-12 | Handover 2 (`docs_2026-12-12`) | Mona Al-Kharraz confirmed all Stage 13h-13k fixes in Play; Unity EditMode tests all passed. HANDOVER.md, this log and the test documents updated; new zip `FloodResponseVR_Handover_2026-12-12.zip`. |
| 2026-12-12 | Final runs and documents | Reem Mohammed: two full runs of the final version (7/7, rank A and rank S), performance log, test evidence, documents updated for the final version, demo video published on YouTube. |
| 2026-12-13 | Final build | Windows desktop build of the final version; backend tests on the final code: 35 passed. |

## Status at submission (2026-12-13)

- Done: final build, all unit and backend tests passing, live AI run (2026-12-11), two full runs, performance log, documents, demo video.
- Not done: testing on a Meta Quest headset (no headset available; the desktop version is the documented alternative), a usability test with outside participants, and a new live AI run after the 12 December field guide change.
