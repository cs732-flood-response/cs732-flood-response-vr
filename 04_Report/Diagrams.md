# Diagrams

Both diagrams are written in Mermaid. GitHub shows them as pictures. To get PNG files, paste each block into https://mermaid.live and export.

## 1. System architecture

```mermaid
flowchart LR
    subgraph APP["Unity app (Meta Quest or PC) - Unity 2022.3.62f3, XR Interaction Toolkit 2.6.4"]
        RIG["RigSelector<br/>XR Origin (headset)<br/>or Desktop rig (keyboard + mouse)"]
        MISSION["MissionManager<br/>MissionScorer<br/>DecisionValidator"]
        TASKS["Task objects<br/>start table, breakers,<br/>Abu Fahad, lifebuoy,<br/>sandbags, terrace"]
        UI["World-space UI<br/>top bar, SANAD radio,<br/>conversation panel, results"]
        CLIENT["AIClient<br/>(timeout 8 s)"]
        OFFLINE["Offline fallback<br/>FallbackKnowledgeBase (SANAD)<br/>AbuFahadRules (Abu Fahad)"]
    end

    subgraph SERVER["SANAD AI server - Python, FastAPI (03_AIBackend)"]
        ASK["POST /api/ask<br/>SANAD assistant"]
        NPC["POST /api/npc/abu-fahad<br/>Abu Fahad character"]
        GUIDE["Field guide + phase guidance<br/>(knowledge.py, mock_ai.py)"]
        RULES["Server rules for Abu Fahad<br/>(abu_fahad.py): trust, injection,<br/>JSON validation, turn limit"]
        LOG[("ai_backend_log.csv")]
    end

    CLAUDE[("Claude API<br/>SANAD: claude-opus-5-5<br/>Abu Fahad: claude-haiku-5-5")]

    RIG --> TASKS
    TASKS --> MISSION
    MISSION --> UI
    UI --> CLIENT
    CLIENT -- "question + mission context (JSON)" --> ASK
    CLIENT -- "player message (JSON)" --> NPC
    ASK --> GUIDE
    NPC --> RULES
    ASK -- "MODE=live" --> CLAUDE
    NPC -- "MODE=live" --> CLAUDE
    ASK --> LOG
    NPC --> LOG
    CLIENT -. "server down or timeout" .-> OFFLINE
```

## 2. Task flow

```mermaid
flowchart TD
    INTRO["Calm-day intro: 4 views, storm builds up<br/>(skip: Space / Enter, A / X)"] --> START["Start table: read the alert,<br/>press START RESPONSE<br/>(20-minute timer starts)"]
    START --> T1{"Task 1<br/>Choose the first hazard"}
    T1 -- "DRAIN or CAR:<br/>mistake, 30 s penalty" --> T1
    T1 -- "ELECTRICAL" --> T2{"Task 2<br/>Cut the power:<br/>breakers C, B, A"}
    T2 -- "wrong order:<br/>mistake, handles reset" --> T2
    T2 -- "power off" --> T3{"Task 3<br/>Convince Abu Fahad<br/>(presets or typed words)"}
    T3 -- "order, threat or weak plea:<br/>mistake, he refuses" --> T3
    T3 -- "respect + real reason<br/>(trust 2)" --> T4["Task 4<br/>Walk him by the hand<br/>to the ambulance"]
    T4 -. "into the strong water:<br/>he lets go, mistake" .-> T4
    T4 --> T5["Task 5<br/>Lifebuoy from the truck,<br/>throw from the pharmacy pavement,<br/>pull the driver out"]
    T5 -. "wading into the fast water:<br/>pushed back, mistake" .-> T5
    T5 --> T6{"Task 6<br/>2 filled sandbags<br/>at each pharmacy door"}
    T6 -- "torn or empty bag:<br/>rejected, mistake" --> T6
    T6 -- "4 filled bags placed" --> T7["Task 7<br/>Back to the driver,<br/>go up to the terrace together"]
    T7 --> DONE["Fade: 'Taking everyone upstairs...'<br/>Results in front of the player"]
    START -. "timer reaches 20 min<br/>at any task" .-> FAIL["Mission failed:<br/>the water rose too high"]
    DONE --> RESTART["RESTART (or Enter)"]
    FAIL --> RESTART
    RESTART --> START
```
