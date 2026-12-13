# Project Proposal - Flood Response VR

**Course:** CS732 Virtual Reality, King Abdulaziz University (KAU)  
**Team:** Reem Mohammed, Mona Al-Kharraz  
**Date:** 2026-12-11 (final version of the scenario)  
**Approval:** the flood-response idea (a Civil Defense volunteer during a flash flood) was presented to the instructor and approved before development began. This document describes the final version of that scenario.

## 1. Title

**Flood Response VR: "Flash flood in the old market street"**

## 2. Story

A sudden flash flood hits an old market street. The water rises fast. A shop's power board is sparking in the water. An old shop owner, Abu Fahad, does not want to leave his shop. A young driver is stuck on the roof of his car in deep, fast water. The main flood wave will arrive in about 20 minutes.

The player is a Civil Defense volunteer. The player must make the scene safe, help both people, and protect the pharmacy, which is the safe building, before the wave comes.

The game starts with a short calm-day intro; a storm builds up, then the flood starts.

## 3. Target user and role

- **Target users:** new volunteers and students who want basic flood-safety training. No gaming experience is needed.
- **Role in the game:** a Civil Defense volunteer who arrives at the start point (a table, a Civil Defense truck and an ambulance).
- **Setting:** a Saudi city street. The texts are in English. SANAD can answer in Arabic when the AI server is live.
- **Platform:** the project is built in Unity for Meta Quest (XR Interaction Toolkit, OpenXR), but no headset is available to the team. The demonstration and all testing use the **desktop version** (keyboard and mouse) that is part of the project. The brief allows this as a documented alternative.

## 4. Objective and the 7 tasks

**Objective:** finish all 7 tasks safely before the 20-minute timer ends.

1. **Choose the first hazard** on the start table (DRAIN, ELECTRICAL or CAR). The right answer is ELECTRICAL.
2. **Cut the power** at the board on Abu Fahad's shop wall. Switch the breakers off in the order C, B, A.
3. **Convince Abu Fahad to leave.** Be respectful and give him a real safety reason.
4. **Walk him by the hand to the ambulance.** Keep him out of the strong water.
5. **Rescue the driver.** Take the lifebuoy from the truck, throw it from the pharmacy pavement, and pull him out.
6. **Block both pharmacy doorways** with 2 filled sandbags at each door.
7. **Go back to the driver** and go up to the pharmacy terrace together.

## 5. Rules

- Electricity first: nobody goes near the water at the shop before the power is off.
- Never walk into fast-moving water.
- Be respectful to Abu Fahad: no orders and no threats.
- Use only filled sandbags. Torn and empty bags do not work.
- The mission fails if the timer reaches 20 minutes.

## 6. Decisions, feedback and scoring

| Decision | Correct | Wrong choice and feedback |
|---|---|---|
| First hazard | ELECTRICAL | DRAIN or CAR: a short explanation, 1 mistake, 30 seconds lost |
| Breaker order | C, then B, then A | Wrong breaker: explanation, handles reset, 1 mistake |
| How to talk to Abu Fahad | Respect + a real reason | Order, threat or a plea without a reason: he refuses, 1 mistake |
| Escort route | Pavement, away from the car | Strong water: he lets go of your hand, 1 mistake |
| Reaching the driver | Throw the lifebuoy | Wading in: you are pushed back, 1 mistake |
| Sandbags | Filled bags | Torn or empty bag: rejected with a reason, 1 mistake |

**Scoring:** +15 for each task, +5 for each correct decision (9 in a perfect run), -5 for each mistake, and +10 if the mission is done in under 6 minutes. The score never goes below 0. A perfect fast run is **160** points. Ranks: S 130+, A 110+, B 85+, C 55+, D below 55.

## 7. Success and failure

- **Success:** all 7 tasks are done. The screen fades ("Taking everyone upstairs..."). The player and the driver are on the terrace, and Abu Fahad is safe with the ambulance crew. The results appear in front of the player.
- **Failure:** the 20-minute timer ends. The message says the water rose too high.
- In both cases the player can press **RESTART** and try again.

## 8. Interactions

- Move with W A S D and look with the mouse. Aim with the centre dot; E or a click selects.
- Press buttons on the start table.
- Switch the breakers on the shop board.
- Talk to Abu Fahad with 3 reply buttons, or type your own words.
- Hold Abu Fahad's hand and walk with him.
- Grab, throw and pull the lifebuoy.
- Carry sandbags and place them in the doorways.
- Ask SANAD on the radio (R key), and see task details (H key).

## 9. The AI role

- **SANAD** is an AI assistant on the player's radio. It answers short safety questions about the current task. It knows the mission phase, the completed tasks and the mistakes. It uses Claude (claude-opus-5-5).
- **Abu Fahad** is an AI character (claude-haiku-5-5). The AI only plays him and reports what the player's words contain. The **server rules decide** if he is convinced, so a trick message cannot make him agree.
- If the AI server is not available, both work **offline** with fixed rules inside the game.

## 10. Testing plan

- **Unity Edit Mode tests:** scoring, decision rules, offline answers, Abu Fahad's offline rules, and AI message formats.
- **Backend tests (pytest):** SANAD answers, Abu Fahad rules, prompt-injection attempts, JSON checks, and the turn limit. They run in mock mode, with no API cost.
- **Live AI tests:** a script that sends fixed questions to the live server.
- **Play tests** on the PC after each development stage, using review screenshots.
- **Usability test** with other people and **performance measurement** on the PC: planned after the final build (see `05_Testing`).

## 11. Team responsibilities

Reem Mohammed and Mona Al-Kharraz worked together on every part of the project: the scenario and design, the Unity implementation, the AI assistant and the AI character, the visual direction, and the testing. There is no single lead; decisions were taken together.
