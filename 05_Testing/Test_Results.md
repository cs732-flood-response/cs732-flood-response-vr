# Test Results

Status values: PASS, FAIL, NOT RUN. Updated 2026-12-12. All manual tests were done on a PC (desktop version); no headset was available.

## 1. Automated results

| Suite | Command | Result | Date |
|---|---|---|---|
| Game logs (`logs/`) | `results_log.txt`, `ai_log.csv`, `perf_log_2026-12-12.csv` written by the game | Results of every finished run, every AI call, and FPS per second | 2026-11-23 to 2026-12-12 |
| Backend, final version (mock mode, forced by the test setup) | `python -m pytest -q` in `03_AIBackend` | **35 passed** (0.99 s, Python 3.13) | 2026-12-13 |
| Backend (after Stage 13k) | same | 35 passed | 2026-12-12 |
| Backend (earlier run) | same | 35 passed (65.6 s) | 2026-12-11 |
| Unity Edit Mode (5 test files) | Test Runner > EditMode > Run All | **44 tests, all passed** (also after Stage 13k) | 2026-12-12 |
| Live SANAD (`claude-opus-5-5`) | `python tools/live_ai_test.py` (server `MODE=live`) | **11/11 PASS**, median 1.6 s, max 2.5 s (`AI_Live_Test_Output_2026-12-11_1222.md`). Run before the 12 December field guide change (landmarks instead of compass words) | 2026-12-11 |
| Live Abu Fahad (`claude-haiku-5-5`) | same script, NPC-1 to NPC-6 | **26/26 PASS**, including 12/12 prompt-injection attempts not convinced | 2026-12-11 |

```
$ python -m pytest -q          (2026-12-11, 03_AIBackend)
...................................                                      [100%]
35 passed in 65.62s
```

Earlier results: 2026-11-27 backend 33 passed, Unity 40 passed, live SANAD 9/9 and live Abu Fahad PASS (old scenario, `AI_Live_Test_Output.md`). The backend was run again on 2026-12-11 after removing "walk him slowly": 35 passed.

One Unity test failed during development and was fixed: on 2026-12-11 `Answers_AreShortEnoughForVRPanel` failed (an offline answer was 269 characters, limit 220). The answer was shortened, and all tests passed after that.

## 2. Session log (play tests on the PC)

Play tests by Reem Mohammed and Mona Al-Kharraz, PC, desktop rig, Unity Editor Play mode and the Windows build, plus screenshots.

| Date | Stage | What was checked | Result |
|---|---|---|---|
| 2026-11-19 | First version (old scenario) | Backend tests run; Unity tests written | PASS |
| 2026-11-25 | Stage 2 | All tasks reached in order, results 7/7, score 145 (old scoring) | PASS |
| 2026-11-25 | Stage 3 | Sparks visible from the start point, step down per breaker | PASS |
| 2026-11-26 | Stage 4 | Throw, catch, pull, driver walks to his place | PASS (fixes in Stage 5) |
| 2026-11-27 | Stage 5 | Sandbags, wrong bags rejected, rain / thunder / rushing water heard | PASS |
| 2026-11-27 | Stage 6 | Abu Fahad convinced with the live AI, mission completed | PASS |
| 2026-11-27 | Stage 7 | Fade, terrace, results | PASS |
| 2026-11-27 | Stage 8a | Abu Fahad waits away from the board, HUD clear of the conversation buttons | PASS |
| 2026-12-07 | Stage 9 | 2 filled bags per door, the flood spreads into the side lots; 41 Unity tests passed | PASS |
| 2026-12-10 | Stage 10 | New task order, escort by the hand, ambulance | Several fixes (Stages 10b-10i) |
| 2026-12-10 | Stage 11 | Pharmacy moved next to the shop (no overlap), flat water at the car, water levels | PASS (more fixes in 11b-11d) |
| 2026-12-10 | Stage 12 | Intro, car foam, soft particles, driver at the wall | Built and reviewed; changes in Stage 13 |
| 2026-12-11 | Stage 13 | One start table, 7 tasks, results in front of the player, intro storm; no red Console errors | 1 Unity test failed (fixed in 13b) |
| 2026-12-11 | Stage 13b | Start screen, clouds, aim checks; EditMode tests all passed | PASS, small fixes in 13d |
| 2026-12-12 | Stages 13h-13k | Silent calm intro with birds; radio fully on screen with readable text; typing on the radio; orange TYPE button; lifebuoy pulled back after a miss; SANAD without compass directions; Abu Fahad refuses prompt-injection and off-topic messages | PASS (all confirmed in Play by Mona Al-Kharraz) |
| 2026-12-12 | Stage 13d-13e | Upright start screen, intro view 2, no orange horizon, sandbag held lower | PASS (see the screenshots in `docs/screenshots`) |
| 2026-12-12 | Final full run | All 7 tasks in one run, results screen | **PASS**: 7/7 tasks, time 18:40, 9 correct decisions, 7 mistakes, score 115, rank A (screenshot `11_results_rank_A.png`) |
| 2026-12-12 | Second full run | All 7 tasks again, with the performance log | **PASS**: 7/7 tasks, time 02:44, 9 correct decisions, 1 mistake, score 155, rank S; performance in `Performance_Observations.md` |

## 3. Functional checklist (see Test_Plan.md)

| IDs | Status | Notes |
|---|---|---|
| F-01 to F-28 (PC) | PASS | Each feature was accepted in the stage play tests above. F-24 to F-28 (Stages 13h-13k) confirmed in Play on 2026-12-12. Full run on the final build on 2026-12-12: 7/7 tasks, rank A |
| VR-only checks (haptics, headset comfort, panel reading in VR) | NOT RUN | No headset was available; the project was tested only in the desktop version |

## 4. Errors found and fixed

| # | Date | Problem | Cause | Fix | Status |
|---|---|---|---|---|---|
| 1 | 2026-11-26 | The driver slid off the far side of the car | Pull path fixed on one side | Path built on the thrower's side | Fixed |
| 2 | 2026-11-26 | Square spray particles | Particle material had no texture | Soft particle material | Fixed |
| 3 | 2026-11-26 | No rain sound, thunder too quiet | Rain was a 3D sound far from the player | Rain and thunder as 2D ambient loops | Fixed |
| 4 | 2026-11-27 | The first backend test run made real (paid) API calls | `.env` had `MODE=live` and overrode the test setting | The test setup forces mock mode | Fixed |
| 5 | 2026-11-27 | A live SANAD answer was cut mid-sentence | The 45-word trim cut at a word | SANAD asked for 25-35 words; trim only after a full sentence | Fixed, live rerun 9/9 |
| 6 | 2026-11-27 | Console: linear velocity set on a kinematic body | A carried bag's velocity was reset | Reset only for non-kinematic bodies | Fixed |
| 7 | 2026-12-10 | Abu Fahad let go of the hand every few seconds | Player speed cap was higher than his speed | Cap and catch-up speed changed | Fixed |
| 8 | 2026-12-10 | People showed a T-pose in review shots | Only in editor screenshots (Play mode was fine) | Shots sample the animation | Closed |
| 9 | 2026-12-10 | Arabic text showed as squares | No Arabic font in the fallback list | Noto Sans Arabic added as a TMP fallback font | Fixed |
| 10 | 2026-12-10 | "routine is null" x4 in the Console | Socket interactors switched on and off by the editor during reload | Sockets added disabled, turned on at Start | Fixed |
| 11 | 2026-12-10 | The first intro build had no intro | Unity compiled before the last script was saved | The build now checks that scripts are compiled | Fixed |
| 12 | 2026-12-11 | Offline answer too long for the VR panel (269 > 220) | Long text | Shortened (now at most 214) | Fixed, tests pass |
| 13 | 2026-12-11 | Text on the start screen looked slanted | The screen was tilted 10 degrees | Screen made upright | Fixed, confirmed 2026-12-12 |
| 14 | 2026-12-11 | Orange "sunset" band at the horizon in the intro | Thicker sky atmosphere and a lower sun during the storm | Sun angle kept; sky made darker and greyer | Fixed, confirmed 2026-12-12 |
| 15 | 2026-12-11 | The carried sandbag covered half the PC screen | Hold point too close and high | Held lower, further right and further away | Fixed; Task 6 completed in the final run |
| 16 | 2026-12-11 | Live SANAD said the driver waits "on his crate" | Old fact in the field guide (crate removed in Stage 12a) | `knowledge.py`: he stands against the pharmacy wall | Fixed, backend 35 passed |
| 17 | 2026-12-12 | Flood and rain sounds heard in the calm part of the intro | The rain loop sat on the audio object, which the intro did not mute; muting also had short gaps | Every scene sound muted from the first frame until the game appears; only the intro's own sounds and the thunder play | Fixed, confirmed in Play |
| 18 | 2026-12-12 | The fast-water and doorway sounds could stay silent after the intro | Hiding their objects stopped the sounds, and nothing started them again | They start again when their objects come back | Fixed, confirmed in Play |
| 19 | 2026-12-12 | SANAD radio too close, narrow and tall; it covered the view | Built 0.64 x 0.84 m and shown 0.85 m away | Wide and short, lower right, farther away, buttons in one row | Fixed, confirmed in Play |
| 20 | 2026-12-12 | Typing on the radio went back to the menu | Typed keys were collected all the time, so an old Esc from freeing the mouse cancelled the typing | Keys are collected only while typing, old keys are dropped; Esc, Tab and E do nothing else while typing | Fixed, confirmed in Play |
| 21 | 2026-12-12 | The orange TYPE button on the radio had no label | Not found; the label existed in the scene but was not drawn | Label code rewritten (fixed size); TYPE now orange with a black label, like Abu Fahad's panel | Fixed, confirmed in Play |
| 22 | 2026-12-12 | Radio answer text too small; the yellow hint covered the last line | The answer area was too short, so long answers shrank and ran under the hint | Taller answer area with bigger text, clipped at its own edge; the hint below it | Fixed, confirmed in Play |
| 23 | 2026-12-12 | Labels 3 and 4 on the radio smaller than the others | Each label shrank on its own to fit | Short labels ("3 POWER", "4 DRIVER") at one fixed size | Fixed, confirmed in Play |
| 24 | 2026-12-12 | Radio buttons cut off at the bottom of the screen; the hint line empty | Placement was calculated, not measured (the buttons stand out towards the camera); the hint text was taller than its strip and was clipped | The radio is measured on screen and moved fully inside; taller hint strip without clipping | Fixed, confirmed in Play |
| 25 | 2026-12-12 | The lifebuoy was lost after a missed throw | After a miss it was dropped loose at the player's feet, where it could fall into the current | A miss stays on the rope; hold the mouse button or E (VR: trigger) to pull it back | Fixed, confirmed in Play |
| 26 | 2026-12-12 | SANAD used compass directions ("walk west along the south pavement") | The field guide described the places with compass words | Field guide, mock and offline answers use visible landmarks and left / right; new rule: no compass words | Fixed, confirmed in Play; backend 35 passed |
