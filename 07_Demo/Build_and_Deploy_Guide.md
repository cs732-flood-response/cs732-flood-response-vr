# Build and Deploy Guide (Meta Quest 2/3) and Desktop Alternative

**Note:** no headset was available to the team, so sections D and F were not used. All testing and the demo used the desktop version (section C).

## A. One-time PC setup
1. Install **Unity Hub** and **Unity 2022.3 LTS** (tested target 2022.3.62f3; the older 2022.3.50f1 carries a security alert, use 2022.3.62f3 or later) with modules: *Android Build Support*, *OpenJDK*, *Android SDK & NDK Tools*. If the Hub shows "Missing Editor Version", choose the latest 2022.3 LTS and install it, or select an installed Unity 6000.x and accept the upgrade (both supported).
2. Install **Meta Quest Developer Hub (MQDH)** or just `adb`; enable **Developer Mode** on the headset via the Meta Horizon phone app; connect by USB and accept the "Allow USB debugging" prompt in the headset.
3. Install Python 3.11+ for the SANAD backend.

## B. Open and configure the project
1. Unity Hub > Open > `02_UnityProject/FloodResponseVR`. Wait for package import (XRI 2.6.4, OpenXR 1.13, XR Management 4.5, Input System 1.11). If asked to enable the new Input System backends, choose **Yes** (restart).
2. Window > Package Manager > *XR Interaction Toolkit* > Samples > **Import "Starter Assets"**.
3. Menu **Flood Response > 1. Configure Project Settings (Quest)**.
4. Edit > Project Settings > **XR Plug-in Management** > Android tab > tick **OpenXR**. Under OpenXR: *Interaction Profiles* add **Oculus Touch Controller Profile**; *OpenXR Feature Groups* enable **Meta Quest Support**. (Standalone tab: tick OpenXR too if you will use Quest Link.)
5. Menu **Flood Response > 2. Build Demo Scene** -> builds the scene (`Assets/Scenes/FloodResponse_City.unity` when the CITY package is imported) and adds it to Build Settings.
6. Window > General > **Test Runner** > EditMode > Run All (44 tests should pass).

## C. Run without a headset (documented alternative)
Press **Play** in the Editor. With no XR device the `RigSelector` enables the desktop rig after 1 s: W A S D move, the mouse looks, Shift runs, E or left click interacts, click again to drop. R opens the SANAD radio (1-4 ready questions, T to type your own), H shows the task details. Alternatively use the XRI **XR Device Simulator** (Starter Assets) to emulate controllers. **Flood Response > 4. Build Windows Desktop Test Player** produces a standalone .exe for demos on a PC.

## D. Build and install on Quest
1. File > Build Settings > Platform **Android** > Switch Platform. Texture compression ASTC.
2. Menu **Flood Response > 3. Build Android APK (Quest)** -> `Builds/FloodResponseVR.apk` (first IL2CPP build takes 10-20 minutes).
3. Install: `adb install -r Builds/FloodResponseVR.apk` (or drag the APK into MQDH).
4. In the headset: Library > **Unknown Sources** > *Flood Response VR*.

## E. Connect the AI backend
1. On the PC: `cd 03_AIBackend` then `.\run.ps1` (Windows) or `./run.sh`. The script prints the LAN URL, e.g. `http://192.168.1.50:8000`.
2. Allow inbound TCP 8000 in Windows Firewall (private network). Headset and PC must be on the same Wi-Fi.
3. Put the URL in `Assets/Resources/Config/ai_config.json` (`backendUrl`) and rebuild, or keep the default and set your PC to that IP.
4. Verify from the headset browser: `http://<pc-ip>:8000/health` returns `{"status":"ok",...}`.
5. For live LLM answers: edit `03_AIBackend/.env`: `MODE=live`, `ANTHROPIC_API_KEY=<key>` (never commit this file).

## F. Collecting evidence from the device
```
adb pull /sdcard/Android/data/com.kau.floodresponse/files/ai_log.csv      05_Testing/evidence/
adb pull /sdcard/Android/data/com.kau.floodresponse/files/perf_log.csv    05_Testing/evidence/
adb pull /sdcard/Android/data/com.kau.floodresponse/files/results_log.txt 05_Testing/evidence/
adb shell screencap -p /sdcard/shot.png && adb pull /sdcard/shot.png docs/screenshots/
```
Screen recording: Quest menu > Camera > Record video, then `adb pull /sdcard/Oculus/VideoShots/`.

## G. Troubleshooting
| Symptom | Fix |
|---|---|
| Compile errors mentioning `XRBaseController` or namespaces `Interactors`/`Interactables` | XRI 3.x was resolved. Pin `com.unity.xr.interaction.toolkit` to `2.6.4` in `Packages/manifest.json`. |
| Scene has no XR rig / warning "XR rig prefab not found" | Import Starter Assets (step B2) and rebuild the scene. |
| Controllers visible but cannot select | OpenXR interaction profile missing (step B4), or XR Interaction Manager inactive: make sure `[XR Rig] XR Interaction Setup` is active in the Hierarchy. |
| Black screen in headset | OpenXR not enabled for Android; or Vulkan unsupported on an old OS: move OpenGLES3 first in Graphics APIs. |
| SANAD always says "[SANAD offline ...]" | Backend not reachable: check firewall, same Wi-Fi, URL in `ai_config.json`; test `/health` from the headset browser. |
| Text looks blurry | Keep 4x MSAA; check `WorldTextPanel` scale was not changed; increase font size rather than scaling canvases. |
| Legacy input error on desktop | Project Settings > Player > Active Input Handling = **Both**. |
