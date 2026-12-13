# Team Documentation - Flood Response VR

CS732 Virtual Reality, King Abdulaziz University (KAU)  
Team: Reem Mohammed, Mona Al-Kharraz  
Date: 2026-12-13

## 1. Member roles

There is no team lead. Both members worked on every part of the project and took decisions together. The table shows where each member put most of the work.

| Member | Main focus | Shared with the other member |
|---|---|---|
| Reem Mohammed | Project idea; first version of the game; Unity packages and libraries; Claude API connection (SANAD backend); realistic city and characters; review of every stage; final testing, documents and demo video | Scenario, direction, testing, decisions |
| Mona Al-Kharraz | Final scenario "Flash flood in the old market street" in Unity (stages 1-13); Abu Fahad AI character; play tests and review shots after each stage; test documents and live AI runs | Scenario, direction, testing, decisions |

## 2. Task board (final state, 2026-12-12)

**Done**

| Task | Who | Date |
|---|---|---|
| Idea presented to the instructor and approved | Both | 2026-11-19 |
| Proposal written | Both | 2026-11-19 |
| First version: Unity project, mission logic, interactions, desktop rig, tests | Reem Mohammed | 2026-11-19 |
| SANAD backend with the Claude API (mock and live modes), backend tests | Reem Mohammed | 2026-11-19 |
| Unity packages and assets: XR Interaction Toolkit, OpenXR, CITY pack, Urban City Buildings Pack, Rocketbox characters | Reem Mohammed | 2026-11-19 to 2026-11-23 |
| New scenario in the market street: layout, power board, lifebuoy rescue, sandbags | Mona Al-Kharraz | 2026-11-24 to 2026-11-26 |
| Abu Fahad AI character with server rules and prompt-injection safety | Mona Al-Kharraz | 2026-11-27 |
| Feedback rounds on the new scenario (task order, one start table, 7 tasks) | Reem Mohammed | 2026-12-07 to 2026-12-11 |
| Changes from the feedback, intro, water, fixes | Mona Al-Kharraz | 2026-12-09 to 2026-12-11 |
| Final fixes: intro sounds, SANAD radio, lifebuoy pull-back, landmarks in SANAD answers | Mona Al-Kharraz | 2026-12-12 |
| Live AI test run (SANAD 11/11, Abu Fahad 26/26) | Mona Al-Kharraz | 2026-12-11 |
| Final full runs, performance log, test evidence | Reem Mohammed | 2026-12-12 |
| Technical report, README, demo video | Both | 2026-12-12 |
| Final Windows build | Both | 2026-12-13 |

**To do**

| Task | Who |
|---|---|
| Create the GitHub repository and push the project | Reem Mohammed |
| Publish one LinkedIn post each | Both |
| Final submission on Blackboard | Both |

## 3. Dated progress log

| Date | Member | Work done |
|---|---|---|
| 2026-10-22 | Reem Mohammed | First framework on a space-station idea (kept only as a reference). |
| 2026-11-19 | Both | Instructor feedback: choose an idea closer to our community. Flood response idea chosen, presented and approved. Proposal written. |
| 2026-11-19 | Reem Mohammed | First version of the game in Unity: mission logic, interactions, desktop rig, XR bridges, scene builder, first unit tests. Packages set to Unity 2022.3 LTS, XR Interaction Toolkit 2.6.4, OpenXR 1.13. |
| 2026-11-19 | Reem Mohammed | SANAD backend with FastAPI and the Claude API (mock and live modes, Arabic and English, 911 redirect), first backend tests. 10 sound clips generated. Diagrams drawn. |
| 2026-11-23 | Reem Mohammed | After the first play test: on-screen guide, crosshair aiming, 20-minute timer, post-processing. CITY package imported and the mission placed along its main street. |
| 2026-11-23 | Reem Mohammed | Realistic Microsoft Rocketbox characters; Urban City Buildings Pack with a Built-in shader for its materials; Arabic text support; SANAD live mode fixes. |
| 2026-11-24 | Mona Al-Kharraz | Stage 1: new scenario "Flash flood in the old market street": shop, pharmacy, stalled car, start point. Review shots added. |
| 2026-11-25 | Mona Al-Kharraz | Stages 1c-4: layout decisions, new mission phases, live electrical board with sparks, lifebuoy rescue of the driver. |
| 2026-11-26 | Mona Al-Kharraz | Stage 5: sandbag barrier, water coming into the pharmacy, sound fixes. |
| 2026-11-27 | Mona Al-Kharraz | Stages 6-8: Abu Fahad as an AI character (server decides "convinced", injection safety, turn limit), ending with fade and results, play-test fixes, test documents. |
| 2026-12-07 | Mona Al-Kharraz | Stage 9: 2 filled bags per pharmacy door, flood spreads into side lots. Video sent to Reem Mohammed for feedback. |
| 2026-12-09 | Both | Stage 10: changes from Reem Mohammed's feedback: new task order, escort by the hand to the ambulance, small top bar. |
| 2026-12-10 | Mona Al-Kharraz | Stages 10c-12c: play-test fixes, pharmacy moved next to the shop, water shader, Arabic font fix, car foam, calm-day intro. |
| 2026-12-11 | Both | Stage 13: second round of Reem Mohammed's feedback: one start table, 7 tasks, results in front of the player. Tests: Unity all passed, backend 35 passed. |
| 2026-12-11 | Mona Al-Kharraz | Live AI run (SANAD 11/11, Abu Fahad 26/26). Handover file and project zip sent to Reem Mohammed. |
| 2026-12-12 | Mona Al-Kharraz | Stages 13h-13k: quiet calm-day intro sounds, typing and layout of the SANAD radio, the lifebuoy pulled back after a missed throw, SANAD naming landmarks instead of compass directions. All checked in Play; second handover zip. |
| 2026-12-12 | Reem Mohammed | Review of the handover; documents updated for the final version; two full runs (rank A and rank S) and performance log; test evidence; demo video published on YouTube. |
| 2026-12-13 | Both | Final Windows desktop build of the last version; backend tests on the final code: 35 passed. |

## 4. Version control and backups

- **Dated backups:** a copy of the project was saved before every development stage, named by stage (`stage1` to `stage13k`, and `docs_2026-12-11` and `docs_2026-12-12` for the documents). The stage names are in the progress log above. The backups stay on the development PC and are not part of this submission because of their size.
- **Handover zips:** the project was passed between the members as dated zip files (first version 2026-11-19, handovers on 2026-12-11 and 2026-12-12).
- **GitHub:** the final project is published in the team repository (see folder 09). The `.gitignore` keeps out the API key file (`.env`), Unity's generated folders and the paid asset pack.

## 5. Individual contribution statements

### Reem Mohammed

I brought the idea of the project and started the work. I built the first version of the game in Unity: the mission logic, the interactions, the desktop controls and the first tests. I installed and set up the Unity packages and libraries (XR Interaction Toolkit, OpenXR, the city packs and the Rocketbox characters), and I connected the game to the Claude API through the SANAD backend, with mock and live modes and an offline fallback. After Mona Al-Kharraz moved the game to the new market-street scenario, I reviewed each stage and gave the feedback that set the final task order and the single start table. At the end I ran the final tests, measured the performance, and prepared the documents and the demo video.

### Mona Al-Kharraz

Starting from the first version, I developed the final scenario, "Flash flood in the old market street", in 13 stages. I built the new parts of the game: the live power board with sparks, the lifebuoy rescue and the driver, the sandbag barrier and the water coming into the pharmacy, the escort of Abu Fahad by the hand, the calm-day intro, the SANAD radio, the fade at the end, and the water and cloud shaders. I made Abu Fahad an AI character, with a conversation panel in the game and a backend endpoint where the server rules decide when he is convinced and prompt-injection attempts are rejected. I wrote a review-shots tool that captures about 100 screenshots and a layout report after every stage, and I used it with play tests to find and fix problems. I added unit and backend tests for the new parts, wrote the test documents and ran the live AI tests.
