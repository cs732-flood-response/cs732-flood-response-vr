# AR/MR Extension Design

CS732 Virtual Reality, King Abdulaziz University (KAU)  
Team: Reem Mohammed, Mona Al-Kharraz  
Status: **not implemented**; proposed as the mixed-reality extension of the project, for the instructor's approval.

The course makes AR/MR optional but asks for an extension design when it is not implemented. This is our design for a mixed-reality version of "Flash flood in the old market street".

## 1. Concept: "Flood drill in the classroom"

The same 7 tasks are played in a real room with the Meta Quest 3 passthrough camera. Instead of the virtual street, the player sees the real classroom, and the mission stations are placed as holograms on real tables, walls and the floor:

| Task | Station in mixed reality |
|---|---|
| 1. Choose the first hazard | The start table screen and its three buttons, placed on a real table |
| 2. Cut the power | The sparking shop power board with breakers A, B and C, placed on a real wall |
| 3-4. Convince and escort Abu Fahad | Abu Fahad stands at the real door; the ambulance is a floor marker in a corner of the room |
| 5. Rescue the driver | The car and the driver in a "danger zone" on the floor that the player must not enter; the lifebuoy is thrown from the edge |
| 6. Sandbags | The sandbag pile and two marked doorway spots on the floor |
| 7. Move up | A "safe floor" marker; the end fade and the results screen |

SANAD stays on the radio, and Abu Fahad keeps the same AI conversation and server rules.

## 2. Why it fits the project

- A school or a volunteer centre can run the flood drill in any classroom, without a large free VR space.
- Walking in a real room removes artificial movement, so it is more comfortable for new users.
- Other students can watch the drill on a screen (cast) and discuss the decisions.

## 3. Technical plan

| Item | Approach |
|---|---|
| Packages | OpenXR Meta feature group (passthrough, scene understanding) and AR Foundation 5 with the OpenXR provider |
| Placement | Quest 3: tables, walls and floor from the room scan (scene understanding). Quest 2: manual placement on the guardian floor |
| Anchors | Spatial anchors for the 6 stations, saved per room so a teacher sets the room up once |
| Rendering | Passthrough layer behind the scene; the street, sky and city turned off; the flood shown only as a thin water layer on the floor |
| Gameplay | No change to the mission logic, scoring, SANAD or Abu Fahad: they do not depend on the street layout |
| Fallback | If passthrough is not available or not allowed, the game runs the normal VR street |

## 4. Human factors

- No smooth locomotion: the player walks in the room; the guardian boundary stays on.
- Holograms are kept at least 0.5 m from walls, and their brightness is limited over the passthrough image.
- Rain is reduced to a light overlay, so the player can always see real obstacles.

## 5. Effort estimate

About one developer-week: 2 days for passthrough and placement, 1 day for anchors, 1 day for visuals, and 1 day for testing on Quest 3 and the Quest 2 fallback.
