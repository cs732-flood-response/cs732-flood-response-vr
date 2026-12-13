# Handover - Flood Response VR ("Flash flood in the old market street")

Hi Reem, this file tells you how to open, build and run the project, what you must add yourself, and what changed since you last saw it.

---

## Changes since the 11 December zip

All of these were made on 12 December 2026. Mona Al-Kharraz checked every one in Play on the PC on the same day.

**What you must do after unzipping:** start the AI server again (`START_AI_SERVER.bat`), so SANAD uses the new field guide. The scene in this zip was rebuilt and saved on 12 December, so you do not need to build it again. Just open it.

- **Intro sounds (Stage 13h).** The calm day is quiet: only birds, leaves in a light wind and a soft distant street hum. The wind and a distant thunder come only in the storm part (views 3 and 4). The flood sounds (rain, the fast water at the car, the water pouring into the pharmacy, the sparks) start only when the game appears. The siren is the same as before: it starts after START, from the vehicle, and gets quieter as you walk away.
- **Typing on the SANAD radio (Stage 13i).** Press T and type: every key now goes into the text. Enter sends, Esc cancels. Before, old keys pressed while walking could cancel or send the question by mistake. The same fix is in the start table and in Abu Fahad's typing.
- **SANAD radio layout (Stages 13i to 13k).** The radio is wide and short and sits in the lower-right corner. It is always fully on screen, also in a small game window. The answer text is bigger, and the key hint ("T: type a question, Enter: send, Esc: cancel, R: close") is below it. The buttons are in one row: 1 NEXT, 2 BAG, 3 POWER, 4 DRIVER in blue, and T TYPE in orange (for your own question).
- **Lifebuoy after a miss (Stage 13j).** A missed throw stays tied to the rope. Hold the mouse button or E (VR: the trigger) to pull it back. On the PC it comes back into your hand; in VR it stops in front of you to grab. Then throw again. It goes back to the truck only if you walk more than 18 m away from it.
- **SANAD without compass directions (Stage 13k).** SANAD no longer says north, south, east or west. It names what you can see: the yellow arrow, the "ABU FAHAD - GENERAL STORE" sign, the red PHARMACY sign, the red crescent, the Civil Defense truck, the ambulance, and the buildings on your left or right.
- **Tests.** Backend tests: 35 passed. Unity EditMode tests: all passed. The live AI test (11 December) was run before the new field guide; a new live run is still to do.

**Changed files:**

| Stage | Files |
|---|---|
| 13h - intro sounds | `Assets/Scripts/Intro/IntroSequence.cs`, `Assets/Scripts/Intro/IntroAmbience.cs`, `Assets/Scripts/Audio/AudioManager.cs`, `Assets/Scripts/Audio/RushingWater.cs`, `Assets/Scripts/Interaction/EntranceInflow.cs` |
| 13i - radio typing and layout | `Assets/Scripts/Player/DesktopTextInput.cs`, `Assets/Scripts/UI/SanadRadio.cs`, `Assets/Scripts/UI/AIQuestionPanel.cs`, `Assets/Scripts/UI/ConversationPanel.cs`, `Assets/Scripts/Player/DesktopRig.cs`, `Assets/Scripts/Interaction/DriverNPC.cs`, `Assets/Editor/SceneBuilder.City.cs` |
| 13j - radio text, lifebuoy | `Assets/Editor/SceneBuilder.City.cs`, `Assets/Scripts/UI/SanadRadio.cs`, `Assets/Scripts/Interaction/Lifebuoy.cs`, `Assets/Scripts/Player/DesktopRig.cs` |
| 13k - radio on screen, orange TYPE, no compass words | `Assets/Scripts/UI/SanadRadio.cs`, `Assets/Editor/SceneBuilder.City.cs`, `Assets/Scripts/AI/FallbackKnowledgeBase.cs`, `03_AIBackend/app/knowledge.py`, `03_AIBackend/app/mock_ai.py` |
| Scene | `Assets/Scenes/FloodResponse_City.unity` (rebuilt and saved on 12 December) |
| Documents | `HANDOVER.md`, `04_Report/Progress_Log.md`, `05_Testing/Test_Results.md`, `05_Testing/Test_Plan.md`, `05_Testing/AI_Test_Cases.md` |

(Unity paths are inside `02_UnityProject/FloodResponseVR`.)

---

## 1. What is in this folder

| Folder | What it is |
|---|---|
| `02_UnityProject\FloodResponseVR` | The Unity project (the game) |
| `03_AIBackend` | The SANAD AI server (Python). The game asks it questions. |
| `05_Testing` | Test cases and test notes |
| `START_AI_SERVER.bat` | Double-click this to start the AI server |
| `04_Report` | Proposal, technical report, diagrams, progress log, asset credits, presentation outline |
Not included in the zip (Unity or Python makes them again by itself): `Library`, `Temp`, `Logs`, `obj`, `Builds`, `UserSettings`, `.venv`. Also not included: backups, review shots, playtest screenshots, and the `.env` file with the API key.

---

## 2. Open the project in Unity

1. Install **Unity 2022.3.62f3** with Unity Hub. Use exactly this version. For the Quest, also add **Android Build Support** (with OpenJDK and Android SDK & NDK).
2. In Unity Hub: **Add > Add project from disk** and choose the folder `02_UnityProject\FloodResponseVR`.
3. Open it. **The first time takes a long time** (often 10-30 minutes), because Unity rebuilds the `Library` folder. This is normal.
4. If Unity asks about the new Input System or to restart, say **Yes**.

## 3. Build the scene

In the Unity menu bar:

1. **Flood Response > 2. Build Demo Scene**. This builds the whole city scene (`Assets/Scenes/FloodResponse_City.unity`) and opens it. It takes a few minutes. Please run it once after opening the project, even if the scene is already there.
2. Check the **Console** window: there should be no red errors.
3. Press **Play** to test on the PC (keyboard and mouse).

For the headset:
- **Flood Response > 1. Configure Project Settings (Quest)** sets up the project for Quest (run it once).
- **Flood Response > 3. Build Android APK (Quest)** makes the APK.
- **Flood Response > 4. Build Windows Desktop Test Player** makes a PC version.

---

## 4. Run the AI server (SANAD and Abu Fahad)

You need **Python 3.12** (from python.org; tick **"Add Python to PATH"** when you install it).

1. Double-click **`START_AI_SERVER.bat`** (in the main folder).
2. The first time it creates `.venv` and installs the packages. This takes a few minutes.
3. Keep the black window open while you play. Close it to stop the server.
4. To check it works, open http://127.0.0.1:8000/health in a browser.

The game works without the server too: SANAD then uses its short offline field guide, and Abu Fahad uses fixed rules.

**Quest headset:** the server window shows a line like `A Quest headset uses: http://192.168.x.x:8000`. Put that address in `02_UnityProject\FloodResponseVR\Assets\Resources\Config\ai_config.json` (`backendUrl`), then build the APK. The PC and the Quest must be on the same Wi-Fi. On the PC alone, keep `http://127.0.0.1:8000`.

---

## 5. What you must add yourself: your own `.env` file

The API key is **not** in the zip, on purpose. Make your own:

1. In `03_AIBackend`, copy `.env.example` and name the copy `.env`. (Starting the server once also makes this copy for you.)
2. Open `.env` in Notepad and set:
   ```
   MODE=live
   ANTHROPIC_API_KEY=your-own-key-here
   ```
3. Save it and start the server again.

- `MODE=live` uses the real Claude AI (it needs your key and uses your API credit).
- `MODE=mock` uses rule-based answers, with no key and no cost. It is good for a quick demo.
- If the key is empty, the server falls back to mock mode by itself. The server window shows which mode it is in.
- **Never share the `.env` file or put it on GitHub.** It is already listed in `.gitignore`.

---

## 6. Controls

| | PC (keyboard and mouse) | Quest |
|---|---|---|
| Move | W A S D (or arrows), Shift = run | Left stick |
| Look / turn | Mouse | Right stick (or turn your head) |
| Use / select | E or left click (aim with the dot in the centre) | Trigger |
| Pick up / carry | Click on it, click again to place or drop it | Grip |
| SANAD radio (ask a question) | R | Y (left controller) |
| Task details | H | X (left controller) |
| Free the mouse cursor | Esc (Tab switches) | - |
| Skip the intro | Space or Enter | A or X |
| Restart at the end | Click RESTART or press Enter | Select RESTART |

---

## 7. The 7 tasks

The game starts with a short calm-day intro. A storm builds up, then the flood starts. The player stands at the **start table**: its screen shows the alert, the tasks and the controls.

1. **Choose the first hazard** with the buttons on the table (DRAIN / ELECTRICAL / CAR). The right answer is ELECTRICAL. Then press **START RESPONSE**.
2. **Cut the power** at the board on Abu Fahad's shop wall (go along the pavement).
3. **Convince Abu Fahad to leave.** Be respectful and give a real reason (talk with the buttons, or type your own words).
4. **Walk him by the hand to the ambulance.** Do not walk into the strong water near the car.
5. **Take the lifebuoy from the truck and rescue the driver** from the roof of the stalled car. Throw it from the pharmacy pavement.
6. **Block both pharmacy doorways:** 2 filled sandbags at each door. Do not use the torn or empty bags.
7. **Go back to the driver and go up to the terrace together.**

The results then appear in front of the player, with a RESTART button. A perfect run is 160 points (ranks: S 130+, A 110+, B 85+, C 55+).

---

## 8. What changed since you last saw it

**From your last feedback (Stage 13):**
- **One start table only.** The alert board and the Briefing step are gone, so there are now **7 tasks** (was 8). The table screen shows the alert, the tasks and the controls; after START it shows the hazard report. DRAIN / ELECTRICAL / CAR / START RESPONSE are the only buttons on the table.
- **Results and RESTART appear in front of the player**, wherever they are. On the PC, Enter also restarts. RESTART fades out and puts the player back at the start table.
- **Abu Fahad walks at a normal pace** (about 1.1 m/s), and his walking animation matches his speed.
- **The intro storm builds up slowly** over all 4 views: clear sky, then clouds gathering, a grey sky, then dark storm clouds, with lightning, thunder and the first rain only at the end.
- SANAD's offline and AI answers were updated for the new start table and the 7 tasks.

**Last fixes after that (Stages 13b-13e):**
- The start screen now stands upright (when tilted, the text looked slanted).
- Intro: no orange "sunset" glow at the horizon. The second view looks along the street, so you see the shops and the gathering clouds together.
- On the PC the carried sandbag is held lower and looks smaller, so you can see where you walk.
- Some offline SANAD answers were shortened to fit the VR panel.

**Earlier rounds (Stages 10-12, from your first feedback and our playtests):**
- New task order: power first, then Abu Fahad, then the driver, then the sandbags, then the terrace.
- Abu Fahad is led by the hand to the ambulance at the start point. He lets go if you walk into the strong water.
- The pharmacy (the safe building) is now on the same side of the street as the shop, so the whole rescue happens on one side.
- The water rises during the game. It is deep and dark round the car and shallower on the pavements.
- The driver falls into the water with a splash, is pulled to the pavement, and waits at the pharmacy wall.
- Small top bar only (task, score, time); details on H / X.
- New calm-day intro with people walking in the street.

---

## 9. If something goes wrong

- **Pink objects or many errors after opening:** wait until Unity finishes importing, then run **Flood Response > 2. Build Demo Scene** again.
- **SANAD gives only short "offline" answers:** the server is not running, or the address in `ai_config.json` is wrong.
- **The server says MOCK mode:** check `MODE=live` and your key in `.env`, then restart the server.
- **Python not found:** install Python 3.12 and tick "Add Python to PATH".
