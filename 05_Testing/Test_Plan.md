# Test Plan - Flood Response VR ("Flash flood in the old market street")

Updated 2026-12-12 for the final version (7 tasks, one start table). The test IDs are used in `Test_Results.md`.

**Platform:** the game was built for Meta Quest, but no headset was available to the team. All manual testing was done on a PC with the desktop version (keyboard and mouse). The VR-only checks are listed at the end of section 4 and were not run.

## 1. Test levels

| Level | Tool | Where |
|---|---|---|
| Unit tests (C#) | Unity Test Runner, Edit Mode (NUnit) | `Assets/Tests/EditMode` (5 test files) |
| Backend tests | pytest + FastAPI TestClient, always in mock mode (no API calls) | `03_AIBackend/tests/test_api.py` (35 tests) |
| Live AI tests | `tools/live_ai_test.py` (server in live mode) | `AI_Test_Cases.md`, `AI_Live_Test_Output.md` |
| Scene layout | **Flood Response > Capture Review Shots** (screenshots + `build_layout.txt` + `review_report.txt`) | `02_UnityProject/FloodResponseVR/ReviewShots` |
| Functional, PC | By hand: Play mode in the Unity Editor and the Windows build, desktop rig | F-xx below |
| Usability | Team play tests by Reem Mohammed and Mona Al-Kharraz (no outside participants) | `Usability_Observations.md` |
| Performance | `PerformanceMonitor` (`perf_log.csv`) in the Windows build + Unity Stats window | `Performance_Observations.md` |

## 2. Unit tests (Unity Edit Mode)

| ID | Test file | What it checks |
|---|---|---|
| U-1 | `DecisionValidatorTests` | Only ELECTRICAL, filled bags and the breaker order C-B-A are correct; the feedback explains why; lower-case breaker letters work |
| U-2 | `MissionScorerTests` | Perfect run 160 (7 tasks 105 + 9 correct decisions 45 + time bonus 10), 150 without the bonus; -5 per mistake; never below 0; ranks S 130 / A 110 / B 85 / C 55; 7 tasks in total |
| U-3 | `FallbackKnowledgeBaseTests` | Offline SANAD answers (wading, sandbags, breakers, who first, next step per phase); null-safe; every answer at most 220 characters |
| U-4 | `AIModelsTests` | The JSON field names match the server; the game never sends "convinced"; replies parse; safe config defaults |
| U-5 | `AbuFahadRulesTests` | Offline Abu Fahad: respect + reason twice convinces; orders and threats lower trust (not below 0); off-topic and injection change nothing; Arabic is understood; turn limit; only the respectful preset convinces |

## 3. Backend tests (pytest)

Run `python -m pytest -q` in `03_AIBackend`. The tests cover: the health check; SANAD AI-1 to AI-11 in mock mode; input validation; logging; word trimming after complete sentences; the rate limit (429); the phase's next step in the live prompt; Abu Fahad NPC-1 to NPC-7 (rules, prompt injection, turn limit, separate conversations); model JSON validation; a model reply that sounds like agreement is replaced; keyword checks catch an injection the model missed; a model failure falls back to the rules.

## 4. Functional checklist (PC)

| ID | Step | Pass when |
|---|---|---|
| F-01 | Start the game | The calm-day intro plays (4 views); the storm builds up; thunder and the first rain come at the end; the intro can be skipped (Space / Enter) |
| F-02 | After the intro | The player stands at the start table; the screen shows the alert, the 7 tasks and the controls; the top bar says "Read the alert, press START" |
| F-03 | Press a hazard button before START | Message: read the alert, then press START RESPONSE first |
| F-04 | Press START RESPONSE | Siren; the timer starts; top bar shows Task 1 |
| F-05 | Press DRAIN or CAR | Explanation "electricity first"; 1 mistake; 30 s penalty |
| F-06 | Press ELECTRICAL | Task 1 done; the screen shows "RESPONSE IN PROGRESS"; Task 2 |
| F-07 | Shop board: switch a wrong breaker first | Explanation; handles reset; 1 mistake |
| F-08 | Switch C, B, A | Sparks get smaller and stop; "Power isolated"; Task 2 done; Abu Fahad steps out |
| F-09 | Talk to Abu Fahad: the order preset | He refuses; 1 mistake |
| F-10 | Talk to Abu Fahad: the respectful preset (or typed words with respect + a reason, twice) | He agrees; Task 3 done |
| F-11 | Take his hand and walk to the ambulance along the pavement | He walks with the player at a normal pace; Task 4 done when he reaches the ambulance |
| F-12 | While holding his hand, walk into the strong water | He lets go; notice how to take his hand again; 1 mistake (only once) |
| F-13 | Take the lifebuoy from the truck | Task 5 step 2 shown |
| F-14 | Walk into the fast water near the car | Warning; pushed back; 1 mistake |
| F-15 | Throw the lifebuoy from the pharmacy pavement and pull | The driver catches it, drops into the water, is pulled to the pavement; Task 5 done |
| F-16 | Try the torn bag and the empty bag in a doorway | Rejected with the reason; 1 mistake each |
| F-17 | Place 2 filled bags at each pharmacy door | The water coming in drops; Task 6 done after 4 bags |
| F-18 | Go back to the driver and walk to the pharmacy entrance | Fade "Taking everyone upstairs..."; player and driver on the terrace; results in front of the player; Task 7 done |
| F-19 | Press RESTART (or Enter on the PC) | Fade; everything resets; the player is back at the start table |
| F-20 | Let the timer reach 20 minutes | "Mission failed"; RESTART works |
| F-21 | SANAD radio (R, then a question button 1-4): ask "What should I do next?" | An answer for the current task within 8 s |
| F-22 | Stop the AI server, then ask SANAD and type to Abu Fahad | "[SANAD offline - field guide]" answer; Abu Fahad answers by the offline rules; no error |
| F-23 | PC: carry a sandbag | The bag sits low in the bottom-right corner; the path ahead is visible |
| F-24 | Watch the intro (do not skip) | Views 1-2: only birds, leaves and a soft street hum; no rain, water, sparks or siren. Wind and thunder only in views 3-4. Flood sounds start when the game appears |
| F-25 | PC: press R, then T, type a question with R, H, E, T, 1-4 and WASD in it, press Enter | Every letter appears, the player does not move, nothing else happens; Enter sends; Esc cancels back to the radio menu |
| F-26 | PC: open the radio in a small game window; ask question 1 | The whole radio is on screen (buttons, labels, the yellow hint); the answer is readable and not covered; TYPE is orange |
| F-27 | Throw the lifebuoy and miss | "Missed - pull the rope back and throw again." Holding the mouse button or E (VR: trigger) pulls it back; it stays on the rope when you let go |
| F-28 | Ask SANAD "What should I do next?" in each task | No north, south, east or west; it names signs, the truck, the ambulance, the yellow arrow or left / right |

VR-only checks, **not run (no headset)**: haptic pulses on the controllers, comfort of the intro view in the headset, and reading the panels from 1-3 m in VR.

## 5. Entry and exit criteria

- **Entry:** no compile errors; scene built with **Flood Response > 2. Build Demo Scene**; server `/health` returns `ok`.
- **Exit:** all unit and backend tests pass; F-01 to F-28 pass on the PC; one full run on the final Windows build; a live AI run on the current version (done 2026-12-11: SANAD 11/11, Abu Fahad 26/26); usability and performance sheets filled.
