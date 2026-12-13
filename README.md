# Flood Response VR - "Flash flood in the old market street"

A short training game about flash-flood safety, built in Unity for VR, with an AI assistant (SANAD) and an AI character (Abu Fahad).
CS732 Virtual Reality, King Abdulaziz University (KAU).

> **Platform note:** the project is built with the XR Interaction Toolkit for Meta Quest, but no headset was available to the team. All development, testing and the demo use the **desktop version** (keyboard and mouse) that is part of the project. The course brief allows this as a documented alternative.

---

## Overview

The player is a Civil Defense volunteer. A flash flood hits an old market street. In 20 minutes the player must make the scene safe, help two people, and protect the safe building. The game teaches three main rules: **electricity first**, **never walk into moving water**, and **move to higher ground**.

- Built for **Meta Quest** (XR Interaction Toolkit, OpenXR); **demonstrated on a PC** (keyboard and mouse), see the platform note above.
- **SANAD**, an AI assistant on the radio, answers safety questions about the current task.
- **Abu Fahad**, an AI shop owner, must be convinced to leave. The server's rules, not the AI, decide if he agrees.
- Everything also works **offline**, with fixed rules inside the game.

## Scenario

A calm-day intro shows the street. A storm builds up, and then the flood starts. A shop's power board sparks in the water. Abu Fahad, an old shop owner, does not want to leave. A young driver is stuck on the roof of his car in deep, fast water. The main flood wave arrives in about 20 minutes.

**The 7 tasks:**

1. Choose the first hazard on the start table (the answer is ELECTRICAL), then press START RESPONSE.
2. Cut the power at the shop board: breakers C, then B, then A.
3. Convince Abu Fahad to leave: be respectful and give a real reason.
4. Walk him by the hand to the ambulance, away from the strong water.
5. Take the lifebuoy from the truck, throw it from the pharmacy pavement, and pull the driver out.
6. Block both pharmacy doorways with 2 filled sandbags at each door.
7. Go back to the driver and go up to the pharmacy terrace together.

**Scoring:** +15 per task, +5 per correct decision, -5 per mistake, +10 if done in under 6 minutes. Perfect run: 160. Ranks S 130+, A 110+, B 85+, C 55+. The mission fails at 20 minutes.

The full task flow is in [04_Report/Diagrams.md](04_Report/Diagrams.md).

## Team

| Member | Role |
|---|---|
| Reem Mohammed | Scenario and design, Unity implementation, AI, visual direction, testing (shared) |
| Mona Al-Kharraz | Scenario and design, Unity implementation, AI, visual direction, testing (shared) |

Both members worked together on every part; there is no single lead.

## Repository structure

| Folder | Content |
|---|---|
| `02_UnityProject/FloodResponseVR` | Unity project |
| `03_AIBackend` | SANAD AI server (Python, FastAPI) |
| `04_Report` | Proposal, technical report, diagrams, progress log, asset credits, presentation outline |
| `05_Testing` | Test plan, test results, AI test cases, usability and performance sheets |
| `tools` | Live AI test script, sound generator |
| `docs/screenshots` | Screenshots of the final build |
| `HANDOVER.md` | Step-by-step setup guide |

## Versions

| Item | Version |
|---|---|
| Unity | 2022.3.62f3 (Built-in render pipeline) |
| XR Interaction Toolkit | 2.6.4 |
| OpenXR Plugin | 1.13.0 |
| Oculus XR Plugin | 4.4.0 |
| XR Plugin Management | 4.5.0 |
| Input System | 1.11.2 |
| TextMeshPro | 3.0.6 |
| Python (AI server) | 3.12 or newer |

## Setup and run

### 1. Unity

1. Install Unity **2022.3.62f3** (add Android Build Support for the Quest).
2. Open `02_UnityProject/FloodResponseVR` in Unity Hub. The first import takes a while.
3. Import the two Asset Store packs from your own Asset Store account (they are not in this repository; see [Asset credits](04_Report/Asset_Credits.md)).
4. Run **Flood Response > 2. Build Demo Scene**. It builds and opens `Assets/Scenes/FloodResponse_City.unity`.
5. Press **Play** to run the desktop version. (A Quest build is possible with **Flood Response > 1. Configure Project Settings (Quest)** and **3. Build Android APK (Quest)**, but it was not used or tested by the team.)

### 2. AI server

1. Install Python and tick "Add Python to PATH".
2. Double-click `START_AI_SERVER.bat`. The first run creates `.venv` and installs the packages.
3. Check http://127.0.0.1:8000/health in a browser.

### 3. Your own API key (not in the repository)

Copy `03_AIBackend/.env.example` to `03_AIBackend/.env` and set:

```
MODE=live
ANTHROPIC_API_KEY=your-own-key
```

`MODE=mock` gives rule-based answers with no key and no cost. Never commit `.env`; it is in `.gitignore`.

More detail: [HANDOVER.md](HANDOVER.md).

## Controls

Desktop version (used for the demo). The same actions are mapped to the Quest controllers in the project, but were not tested on a headset.

| Action | Keyboard and mouse |
|---|---|
| Move | W A S D, Shift = run |
| Look / turn | Mouse |
| Use / select | E or left click (aim with the centre dot) |
| Grab / carry | Click, click again to place or drop |
| SANAD radio | R opens it; 1-4 ask a ready question; T types your own (Enter sends, Esc cancels) |
| Pull the lifebuoy rope | Hold the left mouse button or E |
| Task details | H |
| Free the cursor | Esc |
| Skip the intro | Space or Enter |
| Restart at the end | RESTART button or Enter |

## Screenshots

Taken during a full play-through of the final build on the PC (Unity Editor, desktop version, 2026-12-12). All files are in `docs/screenshots/`.

| | |
|---|---|
| ![Calm-day intro](docs/screenshots/01_intro_calm_day.png) The calm-day intro: people in the street before the storm | ![Intro street view](docs/screenshots/02_intro_street_view.png) The intro looks along the market street |
| ![Start table](docs/screenshots/03_start_table_alert.png) The start table: the alert, the 7 tasks and the controls | ![Live power board](docs/screenshots/04_live_power_board.png) Task 1-2: the live board sparking in the water |
| ![Breakers isolated](docs/screenshots/05_breakers_isolated.png) Task 2 done: breakers C, B, A off, "OFF - SAFE" | ![Abu Fahad refuses](docs/screenshots/06_abu_fahad_refuses.png) Task 3: Abu Fahad refuses to leave his shop |
| ![Abu Fahad and the street](docs/screenshots/07_abu_fahad_and_street.png) The flooded street, the stalled car and the driver | ![Abu Fahad at the ambulance](docs/screenshots/08_abu_fahad_at_ambulance.png) Task 4 done: Abu Fahad safe at the ambulance |
| ![Lifebuoy throw](docs/screenshots/09_lifebuoy_throw.png) Task 5: throwing the lifebuoy to the driver | ![Sandbags](docs/screenshots/10_sandbags_pharmacy.png) Task 6: the sandbag pile at the pharmacy doors |
| ![Results](docs/screenshots/11_results_rank_A.png) The end: 7/7 objectives, score 115, rank A, RESTART | |

**Demo video (YouTube, 10:54):** https://youtu.be/WPKTzYLZNBs

## AI design

The system architecture diagram is in [04_Report/Diagrams.md](04_Report/Diagrams.md) (Figure 1).

- **SANAD** (`POST /api/ask`, `claude-opus-5-5`): short answers (25-35 words) from a fixed field guide. Each question carries the mission phase, the completed tasks and the mistakes. Out-of-scope questions get the current task. Real emergencies are sent to 911.
- **Abu Fahad** (`POST /api/npc/abu-fahad`, `claude-haiku-5-5`): the AI plays him and reports what the message contains. The **server** decides with fixed rules: respect + a real reason = trust +1, an order or threat = -1, an injection or off-topic line = no change, trust 2 = convinced.
- **Safety checks on the server:** untrusted player text in tags, keyword checks in English and Arabic, JSON validation, replies that sound like agreement are replaced, at most 8 turns, a rate limit, and a log of every question.
- **Offline fallback:** if the server is down or slower than 8 seconds, the game uses `FallbackKnowledgeBase.cs` (SANAD) and `AbuFahadRules.cs` (Abu Fahad). The server also has a mock mode.

Details: [Technical report](04_Report/Technical_Report.md), section 5.

## Tests

| Suite | How to run | Last result |
|---|---|---|
| Unity Edit Mode (5 test files) | Window > General > Test Runner > EditMode > Run All | All passed (2026-12-11) |
| Backend (mock mode, no API cost) | `python -m pytest -q` in `03_AIBackend` | 35 passed (2026-12-11) |
| Live AI | `python tools/live_ai_test.py` with the server in live mode | SANAD 11/11 and Abu Fahad 26/26 passed (2026-12-11) |

AI test cases, including prompt-injection tests: [05_Testing/AI_Test_Cases.md](05_Testing/AI_Test_Cases.md).

## Limitations

- No headset was available to the team, so the project was never run on a Meta Quest. The demo uses the desktop version (keyboard and mouse) built into the project (`RigSelector`, `DesktopRig`). The XR Device Simulator was not used.
- Usability was evaluated only by the two team members through repeated play tests after every development stage (see `05_Testing`); no test with external participants was done.
- Performance was measured on the PC only (see `05_Testing/Performance_Observations.md`).
- Offline SANAD answers are in English only.
- The live AI needs internet access and a paid API key.
- The city art packs are from the Unity Asset Store and are not in this repository.

## Contributions

Both members worked together on every part of the project: the scenario and design, the Unity implementation, the AI assistant and the AI character, the visual direction, and the testing. Roles, the task board, the dated progress log and the individual statements are in [04_Report/Team_Documentation.md](04_Report/Team_Documentation.md).

We used Claude Code (an AI coding assistant) as a development tool.

## Asset credits

See [04_Report/Asset_Credits.md](04_Report/Asset_Credits.md). In short: Urban City Buildings Pack (Chandan Kumar Singh) and the CITY package (Unity Asset Store, not redistributed), Microsoft Rocketbox avatars (MIT), Poly Haven models (CC0), Quaternius packs (CC0), Noto Sans Arabic (OFL). All sounds were made by the team.

## Licence

Our code: see `LICENSE`. Third-party assets keep their own licences (see the asset credits).
