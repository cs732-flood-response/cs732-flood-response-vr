# LinkedIn Posts

One individual post per student, as required. Each post states the project and the problem, the VR and AI features, the student's own contribution, the testing, 3 screenshots, the demo video and the link to the team GitHub repository.

**Before publishing:** create the GitHub repository first, then check that the link below opens.

---

## Post 1 - Reem Mohammed

**Images to attach:** `docs/screenshots/03_start_table_alert.png`, `docs/screenshots/06_abu_fahad_refuses.png`, `docs/screenshots/09_lifebuoy_throw.png`

**Text:**

I'm pleased to share our CS 732 Virtual Reality project at King Abdulaziz University: Flood Response VR - "Flash flood in the old market street".

Flash floods are a real risk in our cities, and many people do not know the basic rules: electricity first, never walk into moving water, and move to higher ground. We developed a Unity-based VR training simulation where the player is a Civil Defense volunteer with 20 minutes before the main flood wave arrives. The player chooses the first hazard, cuts the power at a flooded shop in the right breaker order, convinces an old shop owner to leave, walks him to the ambulance, rescues a driver from his car with a lifebuoy, blocks the pharmacy doors with sandbags, and moves everyone to the safe floor.

The project has two AI features built on the Claude API. SANAD is a safety assistant on the player's radio that knows the current task and gives short guidance. Abu Fahad is an AI character the player must convince with respect and a real reason; the server rules decide when he agrees, so prompt tricks do not work. Both keep working offline with built-in rules, and no API key is stored in the game.

My contribution: I brought the idea and started the project. I built the first version of the game in Unity (mission logic, interactions, desktop controls and the first tests), set up the Unity packages and libraries (XR Interaction Toolkit, OpenXR, the city assets and the Microsoft Rocketbox characters), and connected the game to the Claude API through a Python FastAPI backend with live, mock and offline modes. I reviewed each development stage, ran the final tests and performance measurements, and prepared the documentation and the demo video.

We tested the project with 44 Unity unit tests, 35 backend tests, a live AI test run (all SANAD and Abu Fahad cases passed, including 12 prompt-injection attempts), full play-throughs and a per-second performance log.

Teammate: Mona Al-Kharraz
Demo video: https://youtu.be/WPKTzYLZNBs
Repository: https://github.com/cs732-flood-response/cs732-flood-response-vr

#VirtualReality #Unity #XR #AI #Claude #CivilDefense #CS732 #KAU

---

## Post 2 - Mona Al-Kharraz

**Images to attach:** `docs/screenshots/04_live_power_board.png`, `docs/screenshots/08_abu_fahad_at_ambulance.png`, `docs/screenshots/11_results_rank_A.png`

**Text:**

I'm pleased to share our CS 732 Virtual Reality project at King Abdulaziz University: Flood Response VR - "Flash flood in the old market street".

We developed a Unity-based VR training simulation that teaches flood-safety rules. The player is a Civil Defense volunteer in a flooded market street with 7 tasks and 20 minutes: cut the power at a live electrical board, convince and escort an old shop owner, rescue a driver with a lifebuoy, block the pharmacy doors with sandbags, and reach the safe floor. Wrong choices are explained right away, so the player learns from every mistake.

The project uses the Claude API for two AI features: SANAD, a task-aware safety assistant on the radio, and Abu Fahad, an AI character who only agrees to leave when the player shows respect and gives a real reason. The server, not the AI model, decides when he is convinced, and both features have an offline fallback.

My contribution: I developed the first version into the final scenario over 13 stages. I built the live power board, the lifebuoy rescue, the sandbag barrier and the water entering the pharmacy, the escort by the hand, the calm-day intro and the water and cloud shaders. I made Abu Fahad an AI character with a conversation panel and a backend endpoint that rejects prompt-injection attempts. I also wrote a review-shots tool that captures about 100 screenshots after each stage, and I ran the play tests and the live AI tests.

We tested the project with unit and backend tests, a live AI test run (all cases passed, including 12 prompt-injection attempts), and play tests after every development stage.

Teammate: Reem Mohammed
Demo video: https://youtu.be/WPKTzYLZNBs
Repository: https://github.com/cs732-flood-response/cs732-flood-response-vr

#VirtualReality #Unity #XR #AI #GameDev #CivilDefense #CS732 #KAU

---

## Published post links

| Student | Date published | Post URL |
|---|---|---|
| Reem Mohammed | [TO FILL] | [TO FILL] |
| Mona Al-Kharraz | [TO FILL] | [TO FILL] |
