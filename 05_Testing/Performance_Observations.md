# Performance Observations

Updated 2026-12-12. Measured on a team PC with the final version of the game (desktop mode). No headset was available, so there are no Quest numbers.

## 1. How it was measured

`PerformanceMonitor.cs` records, every second, the average FPS, the worst frame time and the allocated memory, together with the current mission phase. It writes `perf_log.csv` when the mission ends. The file used here is from the full run on 2026-12-12 at 17:00 (all 7 tasks, 2:44 mission time). A copy is in `logs/perf_log_2026-12-12.csv`.

The first 3 seconds (scene loading, under 6 fps) are left out of the numbers below.

## 2. Results for the whole run

| Measure | Value |
|---|---|
| Samples (one per second) | 203 |
| Average fps | 116 |
| Median fps | 128 |
| Lowest fps (one second) | 40.5 |
| Highest fps | 192.9 |
| Worst single frame | 69.0 ms |
| Seconds below 60 fps | 50 of 203 |
| Seconds below 30 fps | 0 |
| Allocated memory | 1055 to 1096 MB, no growth over the run |

## 3. Results per task

| Phase | Seconds | Avg fps | Lowest fps | Worst frame (ms) |
|---|---|---|---|---|
| Intro and start table (NotStarted) | 20 | 102 | 43 | 35.9 |
| Task 1: choose the hazard (Assess) | 2 | 176 | 174 | 22.9 |
| Task 2: cut the power (IsolatePower) | 19 | 70 | 40 | 37.6 |
| Task 3: convince Abu Fahad (ConvinceOwner) | 8 | 137 | 69 | 27.7 |
| Task 4: escort Abu Fahad (EscortOwner) | 49 | 157 | 42 | 61.7 |
| Task 5: rescue the driver (RescueDriver) | 35 | 68 | 41 | 69.0 |
| Task 6: sandbags (BuildBarrier) | 47 | 131 | 49 | 30.1 |
| Task 7: move up (MoveUp) | 4 | 170 | 122 | 26.4 |
| Results screen (Complete) | 19 | 96 | 50 | 49.6 |

## 4. Observations

- The game never dropped below 30 fps, and the average was well above 60 fps.
- The frame rate drops to about 40-45 fps when the view looks down the flooded street: at the shop power board (sparks, rain and the street behind) and at the car rescue (strong current, foam and splashes). These are the heaviest parts of the scene.
- When the player faces a building or the pavement, the frame rate goes back above 150 fps.
- Memory stayed between 1055 and 1096 MB for the whole run. It did not grow, so there is no sign of a memory leak.
- A few single frames took 50-69 ms (for example when the driver is pulled from the car). The player did not notice a stop.
- For a future Quest version (target 72 fps), the flooded street view would need the optimisations below.

## 5. What is in the scene

| Item | Details |
|---|---|
| Buildings | Urban City Buildings Pack facades + the CITY pack city around them |
| People | Rocketbox avatars: Abu Fahad, the driver, the paramedic, and 4 people in the intro |
| Water | One flood water surface with a custom shader, a strong-current layer and foam at the car, water coming into the pharmacy |
| Particles | Rain, splashes, sparks, mist (soft particle materials) |
| Sky | Procedural sky; cloud dome in the intro only |
| UI | World-space panels (start screen, SANAD radio, conversation, results, top bar) |

## 6. Optimisation ideas

- Fewer rain particles.
- Smaller water surface or fewer foam layers at the car.
- Occlusion culling for the city.
- Turn off objects far from the mission street.
