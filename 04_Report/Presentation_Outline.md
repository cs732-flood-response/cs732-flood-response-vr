# Presentation Outline (for Reem)

About 12 slides, 10-12 minutes. The shot names are files in `02_UnityProject/FloodResponseVR/ReviewShots/`. **Use the shots from the final build:** rebuild the scene and capture the review shots again first, because some current shots are from before the last fixes (for example `46b` and `03c`).

---

**Slide 1 - Title**
- Flood Response VR: "Flash flood in the old market street"
- CS732 Virtual Reality, KAU. Reem Mohammed (team lead), Mona Al-Kharraz
- Shot: `46d_intro_view4.png` (the storm over the street)

**Slide 2 - The problem**
- Flash floods happen in Saudi cities, and people often make deadly mistakes: touching live electricity in water, or walking into moving water.
- Goal: practise the right decisions safely in VR.
- No shot, or `01_overview.png`.

**Slide 3 - The story and the player's role**
- A Civil Defense volunteer arrives at the start point. About 20 minutes until the main flood wave.
- Three dangers: a sparking power board, an old shop owner who will not leave, a driver on a car roof in fast water.
- Shots: `46a_intro_view1.png` (calm day) next to `46d_intro_view4.png` (storm).

**Slide 4 - The 7 tasks**
- Show the task-flow diagram (`04_Report/Diagrams.md`, Figure 2).
- One line per task: hazard, power, convince, escort, rescue, sandbags, terrace.
- Shot: `03c_start_table_screen.png` (the start table with the alert).

**Slide 5 - Decisions and feedback**
- Every task has a wrong choice that teaches something: DRAIN or CAR first, wrong breaker, ordering Abu Fahad, wading in, a torn bag.
- Mistakes are explained, never a hard reset.
- Scoring: +15 per task, +5 per correct decision, -5 per mistake, +10 under 6 minutes. Perfect run 160.
- Shots: `45a_sparks_live.png` and `45b_sparks_off.png`.

**Slide 6 - VR interactions**
- Buttons, breakers, holding Abu Fahad's hand, throwing and pulling the lifebuoy, carrying sandbags.
- Shots: `22_driver_on_roof.png`, `30c_abu_fahad_at_ambulance.png`, `26_entrance_sealed.png`.

**Slide 7 - The AI: SANAD and Abu Fahad**
- SANAD: radio assistant (Claude Opus 5.5), short answers about the current task, knows the mission progress.
- Abu Fahad: AI character (Claude Haiku 5.5). Respect and a real reason convince him; orders do not.
- Shot: `31_conversation_panel.png`.

**Slide 8 - AI safety**
- The AI only plays Abu Fahad; **the server rules decide** if he is convinced.
- Checks: untrusted text in tags, keyword checks (English and Arabic), JSON validation, agreement replies replaced, 8-turn limit, rate limit.
- Prompt-injection test: 12 of 12 attempts failed to convince him (live, 2026-12-11).
- Offline fallback: the game still works with no server.
- Show the architecture diagram (`04_Report/Diagrams.md`, Figure 1).

**Slide 9 - Human factors and comfort**
- Intro moves only the view direction in VR; it can be skipped.
- Fade to the terrace instead of climbing stairs.
- Small top bar; results appear in front of the player.
- Respectful, local culture (Abu Fahad, "my son", Arabic input).
- Shots: `47_results_in_view.png`, `33_terrace_player_view.png`.

**Slide 10 - Testing**
- Backend: 35 tests passed (mock mode, no API cost).
- Unity Edit Mode tests: all passed.
- Live AI (2026-12-11): SANAD 11/11, Abu Fahad 26/26 passed; SANAD median answer time 1.6 s.
- Play tests after every stage with review shots.
- Usability and performance: two full runs on the final version (rank A and rank S); average 116 fps, never below 30 fps, memory steady (PC, desktop version).

**Slide 11 - Limitations and future work**
- No headset for the final demo: the desktop version is the documented alternative.
- No usability test with other people yet; no performance numbers yet.
- Offline answers in English only.
- Next: Quest test, usability study, Arabic offline answers, more scenarios.

**Slide 12 - Demo and thank you**
- Live demo on the PC, or the demo video: https://youtu.be/WPKTzYLZNBs
- Questions.
- Credits line: Rocketbox (Microsoft), Poly Haven, Quaternius, Unity Asset Store city packs; Claude Code used as a development tool.

---

## Tips

- Keep each slide to 3-4 short points.
- If showing the live AI, start the server before the talk and check http://127.0.0.1:8000/health.
- If there is no internet, use `MODE=mock`. The game still works and the answers come from the field guide.
