using System.Collections.Generic;
using System.IO;
using System.Text;
using FloodResponse.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Renders review screenshots of the mission areas from fixed cameras (placed relative to the task objects) and writes
    /// a layout report: ground contact of every station (floating / sinking) and whether each interactable can be reached
    /// by an aim ray from where a player can stand. Output goes to &lt;project&gt;/ReviewShots (outside Assets).
    /// </summary>
    public static class ReviewShots
    {
        const int Width = 1280, Height = 720;

        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ReviewShots"));

        public static void WriteText(string fileName, string text)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, fileName), text);
        }

        struct Shot
        {
            public string name; public Vector3 pos, look; public bool ortho; public float size, fov;
        }

        [MenuItem("Flood Response/Capture Review Shots", priority = 70)]
        public static void Capture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Capture Review Shots", "Stop Play mode first, then run this menu item again.", "OK");
                return;
            }
            Directory.CreateDirectory(Folder);
            foreach (var f in Directory.GetFiles(Folder, "*.png")) File.Delete(f);
            Physics.SyncTransforms();

            var report = new StringBuilder();
            report.AppendLine("Review shots  " + SceneManager.GetActiveScene().path + "  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            report.AppendLine();

            var shots = PlanShots(report);
            // particles (sparks, rain, spray, water inflow) do not run in the editor: simulate them for a moment so they show
            var systems = Object.FindObjectsOfType<ParticleSystem>();
            foreach (var ps in systems)
                if (ps.gameObject.activeInHierarchy && ps.main.playOnAwake) ps.Simulate(1.2f, false, true);   // not the on-demand ones (torn-bag leak)
            var hazard = Object.FindObjectOfType<ElectricHazard>();
            if (hazard != null && hazard.sparks != null) hazard.sparks.Emit(40);          // one burst, as in play
            if (hazard != null && hazard.waterArcs != null) hazard.waterArcs.Emit(6);
            // characters: animations do not run in the editor either - pose them with their first animation (idle)
            var animators = new List<Animator>();
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith("[")) animators.AddRange(root.GetComponentsInChildren<Animator>());
            foreach (var a in animators) if (a.runtimeAnimatorController != null) { a.Rebind(); a.Update(0.5f); }
            int ok = 0;
            foreach (var s in shots) if (Render(s)) ok++;
            // the driver sitting on his crate at the pharmacy door (what he does after the rescue)
            var drv = Object.FindObjectOfType<DriverNPC>();
            if (drv != null && drv.seat != null && drv.animator != null)
            {
                Vector3 p0 = drv.transform.position; Quaternion r0 = drv.transform.rotation;
                drv.transform.SetPositionAndRotation(drv.seat.position, drv.seat.rotation);
                // Stage 11c: the animator does not pose him in the editor (he stood in a T-pose): a clip is sampled instead.
                // Stage 12a: he stands at the wall - the idle clip (the arm-holding hand IK only runs in play)
                AnimationClip sitClip = null;
                if (drv.animator.runtimeAnimatorController != null)
                    foreach (var ac in drv.animator.runtimeAnimatorController.animationClips)
                        if (ac != null && ac.name.ToLowerInvariant().Contains("idle")) { sitClip = ac; break; }
                bool hasSit = sitClip != null, sampling = false;
                if (hasSit)
                {
                    AnimationMode.StartAnimationMode(); sampling = true;
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(drv.animator.gameObject, sitClip, sitClip.length * 0.5f);
                    AnimationMode.EndSampling();
                    drv.FitCrateToPose();
                }
                Vector3 sp = drv.seat.position, sf = drv.seat.forward;
                // Stage 10g: the lifebuoy lies on the ground beside him (as DriverNPC.PutBuoyDown does in play), for the shot only
                var ring = Object.FindObjectOfType<Lifebuoy>();
                Transform ringParent = null; Vector3 ringPos = Vector3.zero; Quaternion ringRot = Quaternion.identity;
                if (ring != null)
                {
                    ringParent = ring.transform.parent; ringPos = ring.transform.position; ringRot = ring.transform.rotation;
                    Vector3 rs = -drv.seat.right; rs.y = 0f; rs.Normalize();
                    ring.transform.SetPositionAndRotation(sp + rs * 0.75f + sf * 0.2f + Vector3.up * 0.07f, Quaternion.identity);
                }
                var seated = new Shot { name = "24_driver_at_wall", pos = sp + sf * 2.6f + Vector3.up * 1.3f - drv.seat.right * 0.8f, look = sp + Vector3.up * 0.9f, fov = 55f };
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (Stage 12a: driver standing against the pharmacy wall, idle pose{3} (Stage 12c: no arm-holding); lifebuoy beside him)", seated.name, V(seated.pos), V(seated.look), hasSit ? "" : " - NO IDLE CLIP"));
                if (Render(seated)) ok++;
                // Stage 11c: from the side too (is he sitting ON the crate, feet on the ground?)
                var seatedSide = new Shot { name = "24b_driver_at_wall_side", pos = sp + sf * 1.4f + drv.seat.right * 2.4f + Vector3.up * 1.3f, look = sp + Vector3.up * 0.9f, fov = 55f };
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (Stage 12a: from the side - his back close to the wall, not through it)", seatedSide.name, V(seatedSide.pos), V(seatedSide.look)));
                if (Render(seatedSide)) ok++;
                if (ring != null) ring.transform.SetPositionAndRotation(ringPos, ringRot);
                drv.RestoreCrate();
                if (sampling) AnimationMode.StopAnimationMode();
                drv.transform.SetPositionAndRotation(p0, r0);
                drv.animator.Rebind(); drv.animator.Update(0.5f);
            }
            ok += Stage5Shots(report, hazard);
            ok += Stage6Shots(report);
            ok += Stage7Shots(report);
            ok += Stage8Shots(report);
            ok += Stage10Shots(report);
            ok += Stage10hShots(report);
            ok += Stage13Shots(report);
            // the same board and shop after the power is isolated (switched back to live afterwards)
            if (hazard != null)
            {
                hazard.SetLive(false);
                var after = new List<Shot>();
                var shopM = Find("Shop Facade Marker"); var boardT = Find("Distribution Board");
                if (shopM != null)
                {
                    Vector3 p = shopM.position, o = shopM.forward;
                    after.Add(new Shot { name = "06b_shop_front_isolated", pos = p + o * 12f + Vector3.up * 2.6f, look = p + Vector3.up * 2.4f, fov = 60f });
                    if (boardT != null)
                    {
                        Vector3 b = new Vector3(boardT.position.x, p.y, p.z);
                        after.Add(new Shot { name = "07b_board_isolated", pos = b + o * 2.6f + Vector3.up * 1.65f, look = b + Vector3.up * 1.5f, fov = 60f });
                    }
                }
                foreach (var s in after) { report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (power isolated)", s.name, V(s.pos), V(s.look))); if (Render(s)) ok++; }
                hazard.SetLive(true);
            }
            foreach (var ps in systems) if (ps != null) ps.Clear(true);
            report.AppendLine();
            GroundChecks(report);
            RayChecks(report);

            File.WriteAllText(Path.Combine(Folder, "review_report.txt"), report.ToString());
            Debug.Log("[Review Shots] " + ok + " screenshot(s) and review_report.txt saved to " + Folder);
        }

        // ------------------------------------------------------------------ cameras
        static List<Shot> PlanShots(StringBuilder report)
        {
            var list = new List<Shot>();
            var cmd = Find("Start Table");                  // Stage 13: the one start table (screen, hazard buttons, START)
            var board = Find("Distribution Board");
            var barrier = Find("Pharmacy Entrance Barrier");
            var pile = Find("Sandbag Pile");
            var shop = Find("Shop Facade Marker");          // markers: at the wall, on the street; forward = out of the wall
            var door = Find("Shop Door Marker");
            var pharm = Find("Pharmacy Facade Marker");
            var terrace = Find("Terrace Marker");           // centre of the terrace floor
            var spot = Find("Terrace Spot (player)");       // where the end fade puts the player
            var car = Find("Stalled Car");
            var sit = cmd;                                  // Stage 13: the hazard choice is on the start table
            var drain = Find("Blocked Drain");

            var centres = new List<Vector3>();
            if (cmd != null) centres.Add(cmd.position);
            if (shop != null) centres.Add(shop.position);
            if (pharm != null) centres.Add(pharm.position);
            if (centres.Count > 0)
            {
                Vector3 c = Vector3.zero; foreach (var p in centres) c += p; c /= centres.Count;
                float span = 20f; foreach (var p in centres) span = Mathf.Max(span, Mathf.Abs(p.x - c.x) * 2f + 20f);
                // street centre line (z = 10): high above the road at the west end, looking east down the street
                const float streetZ = 10f;
                Add(list, "01_overview", new Vector3(c.x - span * 0.7f, c.y + 22f, streetZ), new Vector3(c.x + 4f, c.y, streetZ - 4f), 65f);
                AddOrtho(list, "02_topdown_street", new Vector3(c.x, c.y + 150f, streetZ - 6f), span * 0.45f);
            }
            Vector3 up = Vector3.up, east = Vector3.right;
            // staging orientation: the command post faces away from the side its screens are read from (n)
            Vector3 sn = cmd != null ? -cmd.forward : Vector3.forward; sn.y = 0f; sn.Normalize();
            Vector3 sr = Vector3.Cross(up, sn);
            if (cmd != null)
            {
                // Stage 10d: the old start point (corner lot east of the shop, south side of the street). The table at the
                // lot's street corner, read from the north (the spawn, 2.2 m in front of it); the truck and the ambulance
                // further into the lot, south-east of the table
                Vector3 p = cmd.position, spawn = p + sn * 2.0f;                      // Stage 13: the spawn faces the table's middle
                var truckT = Find("Civil Defense Vehicle"); var ambT = Find("Ambulance");
                Vector3 vehMid = truckT != null && ambT != null ? (truckT.position + ambT.position) / 2f : p - sn * 8f + east * 8f;
                Add(list, "03_staging_from_spawn", spawn + up * 1.65f, p - sn * 4f + up * 0.9f, 70f);
                // Stage 13: the table's one screen (alert, briefing, controls) with the hazard buttons and START, read up close
                Add(list, "03c_start_table_screen", p + sn * 1.3f + up * 1.7f, p + up * 1.55f, 65f);
                // Stage 10g: from the start point east over the cross street - the flood covers it and then fades out
                Add(list, "03b_flood_end_east", spawn + sn * 2f + up * 1.65f, spawn + east * 25f + sn * 4f + up * 0.2f, 70f);
                Add(list, "04_staging_from_street", p + sn * 12f + east * 2f + up * 4.5f, (p + vehMid) / 2f + up * 0.6f, 65f);
                // Stage 10f: from the lot front (Abu Fahad's line), looking at the backs of the truck and the ambulance
                Add(list, "04b_staging_vehicles", vehMid + sn * 9f + east * 2f + up * 1.9f, vehMid + up * 1.0f, 70f);
                Vector3 topC = (p + vehMid) / 2f;
                AddOrtho(list, "05_staging_topdown", topC + up * 60f, Mathf.Max(10f, Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(vehMid.x, 0f, vehMid.z)) * 0.5f + 6f));
            }
            if (shop != null)
            {
                Vector3 p = shop.position, o = shop.forward;                       // o: towards the street
                Vector3 d = door != null ? door.position : p;
                Add(list, "06_shop_front", p + o * 12f + up * 2.6f, p + up * 2.4f, 60f);
                if (board != null)
                {
                    Vector3 b = new Vector3(board.position.x, p.y, p.z);
                    Add(list, "07_board_closeup", b + o * 2.6f + up * 1.65f, b + up * 1.5f, 60f);
                }
                Add(list, "08_shop_from_east", d + east * 13f + o * 5f + up * 1.9f, d + o * 0.5f + up * 1.6f, 60f);
                Add(list, "09_shop_from_west", d - east * 13f + o * 5f + up * 1.9f, d + o * 0.5f + up * 1.6f, 60f);
                AddOrtho(list, "10_shop_topdown", p + up * 60f + o * 2f, 10f);
            }
            if (pharm != null)
            {
                Vector3 p = pharm.position, o = pharm.forward;
                Add(list, "11_pharmacy_front", p + o * 13f + up * 3.0f, p + up * 3.0f, 60f);
                if (barrier != null)
                {
                    Vector3 m = pile != null ? (pile.position + barrier.position) / 2f : barrier.position;
                    m = new Vector3(m.x, p.y, p.z);
                    Add(list, "12_pharmacy_entrance_barrier", m + o * 5f + up * 1.8f, m + up * 0.8f, 60f);
                }
                if (barrier != null)
                {
                    // the whole barrier across the pharmacy front, from the middle of the road
                    Vector3 m = new Vector3(barrier.position.x, p.y, p.z);
                    Add(list, "13_pharmacy_barrier_full", m + o * 8f + up * 2.2f, m + up * 0.6f, 65f);
                }
                Transform from = spot != null ? spot : terrace;
                if (from != null)
                    Add(list, "14_view_from_terrace", from.position + up * 1.65f, from.position + o * 12f - up * 3.5f, 70f);
                AddOrtho(list, "15_pharmacy_topdown", p + up * 60f + o * 2.5f, 10f);
            }
            if (car != null && shop != null)
            {
                Vector3 c = car.position;
                Vector3 eye = new Vector3(c.x - 3f, shop.position.y + 1.65f, shop.position.z + shop.forward.z * 3.5f);
                Add(list, "16_street_car_from_pavement", eye, c + up * 0.7f, 60f);
            }
            if (cmd != null && terrace != null)
            {
                // can the player pick out the safe building from the staging area?
                Vector3 eye = cmd.position + sn * 2.0f + up * 1.65f;                  // the spawn
                Add(list, "18_safe_building_from_staging", eye, terrace.position + up * 1.5f, 50f);
            }
            if (sit != null)
            {
                // the player at the situation console turns towards the street: shop with the board and drain, and the car
                Vector3 eye = sit.position + sn * 1.0f + up * 1.65f;
                if (board != null) Add(list, "19_console_view_shop", eye, board.position + up * 1.3f, 70f);
                if (car != null) Add(list, "20_console_view_car", eye, car.position + up * 0.8f, 70f);
            }
            var driver = Find("Driver"); var buoy = Find("Lifebuoy");
            if (driver != null)
            {
                // the driver on the car roof, seen from the pharmacy pavement where the player throws from
                Vector3 dp = driver.position;
                Vector3 eye = new Vector3(dp.x - 2.5f, dp.y - 0.2f, dp.z + 7f);
                Add(list, "22_driver_on_roof", eye, dp + up * 1.0f, 55f);
            }
            if (buoy != null)
                Add(list, "23_lifebuoy_on_truck", buoy.position + buoy.up * 2.6f + up * 0.3f, buoy.position, 55f);   // the ring's up = out of the truck's side
            if (cmd != null && car != null)
            {
                // high over the street east of the car, looking west: the car, the crossing and the staging lot together
                Add(list, "21_staging_and_street_wide", car.position + east * 12f + up * 9f, (cmd.position + car.position) / 2f, 70f);
            }
            // Stage 10e: Abu Fahad's walk next to the houses: door, the house line, the turn into the lot, the rear step
            // (points: door, house line..., line end, turn, in front of the step, step)
            var route = Object.FindObjectOfType<EscortRoute>();
            if (route != null && route.points != null && route.points.Length >= 6)
            {
                var rp = route.points;
                Vector3 a = rp[1], lineEnd = rp[rp.Length - 4], e = rp[rp.Length - 1];
                Vector3 mid = (rp[0] + e) / 2f;
                float half = Mathf.Max(Mathf.Abs(rp[0].x - e.x), Mathf.Abs(rp[0].z - e.z) * 1.8f);
                AddOrtho(list, "21b_abu_route_topdown", mid + up * 80f, Mathf.Max(12f, half * 0.32f + 6f));
                Vector3 along = lineEnd - a; along.y = 0f; along = along.sqrMagnitude > 0.01f ? along.normalized : east;
                // from in front of his door, looking along the house line
                Add(list, "21c_route_from_shop", a - along * 1.5f + up * 1.65f, a + along * 15f + up * 0.6f, 65f);
                // half way, looking on along the houses
                Vector3 m = route.PointAt(route.Length * 0.4f, out Vector3 md); md.y = 0f; md = md.sqrMagnitude > 0.01f ? md.normalized : along;
                Add(list, "21d_route_along_houses", m - md * 1.5f + up * 1.65f, m + md * 12f + up * 0.6f, 65f);
                // the end of the house line, looking into the start point at the ambulance's rear step (the table beside it)
                Add(list, "21e_route_into_start", lineEnd - along * 2f + up * 1.65f, e + up * 0.8f, 70f);
            }
            else report.AppendLine("shots 21b-e: Abu Fahad's route (EscortRoute) missing");
            foreach (var s in list) report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}{3}", s.name, V(s.pos), V(s.look), s.ortho ? "  (top-down, north = up)" : ""));
            if (list.Count == 0) report.AppendLine("No mission objects found: open FloodResponse_City.unity (or FloodResponse.unity) first.");
            return list;
        }

        /// <summary>
        /// Stage 13: the results panel with its RESTART button, as the player sees it on the terrace at the end (sample
        /// text; hidden again afterwards).
        /// </summary>
        static int Stage13Shots(StringBuilder report)
        {
            int n = ScreenSlantTest(report);
            return n + ResultsShot(report);
        }

        /// <summary>
        /// Stage 13b: the start screen's text looked slanted on its right side (03/03c). What TMP itself says about each
        /// character (italic style, a fallback font), then the screen shot three ways: flat without the back plate, tilted
        /// without it, flat with it - put back as built afterwards.
        /// </summary>
        static int ScreenSlantTest(StringBuilder report)
        {
            var table = Find("Start Table");
            var screen = table != null ? table.Find("Screen") : null;
            var back = table != null ? table.Find("Screen back") : null;
            var panel = screen != null ? screen.GetComponent<FloodResponse.UI.WorldTextPanel>() : null;
            if (panel == null || panel.text == null) { report.AppendLine("03d-f screen test SKIPPED: no Start Table screen"); return 0; }

            var tmp = panel.text; tmp.ForceMeshUpdate();
            var info = tmp.textInfo; int italic = 0, fallback = 0, visible = 0; var fonts = new HashSet<string>();
            for (int i = 0; i < info.characterCount; i++)
            {
                var c = info.characterInfo[i]; if (!c.isVisible) continue;
                visible++;
                if ((c.style & TMPro.FontStyles.Italic) != 0) italic++;
                if (c.fontAsset != null && c.fontAsset != tmp.font) { fallback++; fonts.Add(c.fontAsset.name); }
            }
            report.AppendLine(string.Format("START SCREEN TEXT: font {0}, style {1}, size {2:F1} (auto {3:F1}..{4:F1}), {5} visible characters: {6} italic, {7} from a fallback font{8}; sub-meshes {9}; material {10}",
                                            tmp.font != null ? tmp.font.name : "none", tmp.fontStyle, tmp.fontSize, tmp.fontSizeMin, tmp.fontSizeMax, visible, italic, fallback,
                                            fonts.Count > 0 ? " (" + string.Join(", ", fonts) + ")" : "", info.materialCount,
                                            tmp.fontSharedMaterial != null ? tmp.fontSharedMaterial.name + " / " + tmp.fontSharedMaterial.shader.name : "none"));

            var sn = -table.forward; sn.y = 0f; sn.Normalize();
            Vector3 eye = table.position + sn * 1.3f + Vector3.up * 1.7f, look = table.position + Vector3.up * 1.55f;
            var rot = screen.localRotation; var backR = back != null ? back.GetComponent<Renderer>() : null;
            var backRot = back != null ? back.localRotation : Quaternion.identity;
            int ok = 0;
            void Test(string name, bool flat, bool withBack, string note)
            {
                screen.localRotation = flat ? Quaternion.identity : rot;
                if (back != null) back.localRotation = flat ? Quaternion.identity : backRot;   // the plate turns with the screen
                if (backR != null) backR.enabled = withBack;
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (Stage 13b screen test: {3})", name, V(eye), V(look), note));
                if (Render(new Shot { name = name, pos = eye, look = look, fov = 65f })) ok++;
            }
            Test("03d_screen_flat_no_back", true, false, "not tilted, no back plate");
            Test("03e_screen_tilted_no_back", false, false, "tilted as built, no back plate");
            Test("03f_screen_flat_with_back", true, true, "not tilted, with the back plate");
            screen.localRotation = rot; if (back != null) back.localRotation = backRot; if (backR != null) backR.enabled = true;
            return ok;
        }

        static int ResultsShot(StringBuilder report)
        {
            var rs = Object.FindObjectOfType<FloodResponse.UI.ResultsScreen>(true);
            var spot = Find("Terrace Spot (player)");
            if (rs == null || rs.popup == null || spot == null)
            {
                report.AppendLine("47_results_in_view SKIPPED: " + (rs == null ? "no ResultsScreen" : rs.popup == null ? "no results panel (rebuild)" : "no terrace spot"));
                return 0;
            }
            var pop = rs.popup; bool was = pop.gameObject.activeSelf;
            Vector3 eye = spot.position + Vector3.up * 1.65f, f = spot.forward; f.y = 0f; f.Normalize();
            pop.gameObject.SetActive(true);
            pop.SetText("<b>RESPONSE COMPLETE - EVERYONE ON THE SAFE FLOOR</b>\n\nObjectives  7/7\n [x] (sample results for the review shot)\n\n" +
                        "SCORE  160   RANK S\n\nTo play again: click RESTART below or press ENTER.");
            pop.transform.SetPositionAndRotation(eye + f * 3f + Vector3.up * 0.1f, Quaternion.LookRotation(f));
            report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (Stage 13: results with RESTART in front of the player; RESTART button {3})",
                                            "47_results_in_view", V(eye), V(pop.transform.position), rs.popupRestart != null ? "ok" : "MISSING"));
            bool ok = Render(new Shot { name = "47_results_in_view", pos = eye, look = pop.transform.position - Vector3.up * 0.3f, fov = 60f });
            pop.gameObject.SetActive(was);
            return ok ? 1 : 0;
        }

        /// <summary>
        /// Stage 5 shots: the pharmacy entrance with every gap open (25) and finished (26, filled bags put in the gaps for
        /// the shot only), the torn bag (27) and its leak at a gap (27b), the mist at the car (28), the live water at the
        /// shop (29). Everything is put back afterwards.
        /// </summary>
        static int Stage5Shots(StringBuilder report, ElectricHazard hazard)
        {
            int ok = 0;
            Vector3 up = Vector3.up;
            void Shoot(Shot s, string note)
            {
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}{3}", s.name, V(s.pos), V(s.look), note));
                if (Render(s)) ok++;
            }
            var fx = Object.FindObjectOfType<EntranceInflow>();
            var barrierT = Find("Pharmacy Entrance Barrier"); var pharm = Find("Pharmacy Facade Marker");
            var gaps = Object.FindObjectsOfType<BarrierGap>();
            System.Array.Sort(gaps, (a, b) => string.CompareOrdinal(a.name, b.name));
            if (barrierT != null && pharm != null)
            {
                Vector3 o = pharm.forward; o.y = 0f; o.Normalize();
                Vector3 m = new Vector3(barrierT.position.x, pharm.position.y, pharm.position.z);
                // close, a little to the side and low, so the water over the gaps and on the doorway steps is seen
                var entrance = new Shot { pos = m + o * 3.6f + up * 1.45f + Vector3.Cross(up, o) * 1.2f, look = m + up * 0.25f + o * 0.2f, fov = 72f };
                Sandbag filled = null, torn = null;
                foreach (var b in Object.FindObjectsOfType<Sandbag>())
                {
                    if (b.state == FloodResponse.Core.SandbagState.Filled && filled == null) filled = b;
                    if (b.state == FloodResponse.Core.SandbagState.Torn) torn = b;
                }
                var temp = new List<GameObject>();
                // a copy of a filled bag in the given gaps, for the shot only
                void FillGaps(IEnumerable<BarrierGap> which)
                {
                    foreach (var t in temp) Object.DestroyImmediate(t);
                    temp.Clear();
                    if (filled == null) return;
                    foreach (var g in which)
                    {
                        var a = g.attachPoint != null ? g.attachPoint : g.transform;
                        var copy = Object.Instantiate(filled.gameObject, a.position, a.rotation);
                        copy.hideFlags = HideFlags.DontSave; temp.Add(copy);
                    }
                }
                foreach (var g in gaps) if (g.inflow != null) g.inflow.Simulate(1.2f, true, true);
                if (fx != null) fx.Preview(false);
                // markers follow the editor water: hide them where a bag is put for the shot
                void Markers(ICollection<BarrierGap> filledGaps)
                {
                    foreach (var g in gaps) if (g.marker != null) g.marker.SetActive(filledGaps == null || !filledGaps.Contains(g));
                }
                entrance.name = "25_entrance_doorways_open"; Markers(null);
                Shoot(entrance, "  (" + gaps.Length + " bag slots open, no bags; Stage 10h: water at the start level, so the pavement is still dry and nothing comes in - see 40c for minute 12)");
                // markers close up: the yellow outlines at the west door
                if (gaps.Length > 0)
                {
                    Vector3 gp = gaps[0].attachPoint != null ? gaps[0].attachPoint.position : gaps[0].transform.position;
                    Shoot(new Shot { name = "25a_slot_markers_closeup", pos = gp + o * 2.0f + up * 1.5f + Vector3.Cross(up, o) * 0.4f, look = gp + Vector3.Cross(up, o) * 0.35f, fov = 55f },
                          "  (yellow outlines where the bags go)");
                }
                // one bag at each door: each doorway lets in half its water
                var onePerDoor = new List<BarrierGap>();
                var doorsSeen = new HashSet<string>();
                foreach (var g in gaps) if (doorsSeen.Add(g.doorway)) onePerDoor.Add(g);
                FillGaps(onePerDoor); Markers(onePerDoor);
                if (fx != null) fx.Preview(onePerDoor);
                entrance.name = "25b_entrance_one_bag_per_door"; Shoot(entrance, "  (1 bag at each door for the shot: half the water at each door)");
                // the west door sealed (2 bags), the east door still open
                var west = new List<BarrierGap>(); foreach (var g in gaps) if (g.doorway == "West door") west.Add(g);
                FillGaps(west); Markers(west);
                if (fx != null) fx.Preview(west);
                entrance.name = "25c_entrance_west_sealed"; Shoot(entrance, "  (2 bags at the west door for the shot, east door open)");
                // finished: a bag on every slot, all entrance water stopped
                FillGaps(gaps); Markers(gaps);
                if (fx != null) fx.Preview(true);
                entrance.name = "26_entrance_sealed"; Shoot(entrance, "  (all 4 bags placed for the shot only)");
                FillGaps(new BarrierGap[0]); Markers(null);
                if (fx != null) fx.Preview(false);
                var pileT = Find("Sandbag Pile");
                if (pileT != null)
                {
                    // the pile on the lot, seen from the pharmacy pavement near the west door: can the player find it?
                    Vector3 pp = pileT.position;
                    Vector3 fromDoor = gaps.Length > 0 ? gaps[0].transform.position : m;
                    Vector3 dir = pp - fromDoor; dir.y = 0f;
                    Vector3 eye = fromDoor + o * 1.5f + up * 1.65f;
                    Shoot(new Shot { name = "26b_pile_on_lot_from_door", pos = eye, look = pp + up * 0.4f, fov = 65f }, string.Format("  (pile {0:F1} m from the west door slots)", dir.magnitude));
                    Shoot(new Shot { name = "26c_pile_closeup", pos = pp + pileT.forward * 2.6f + up * 1.7f, look = pp + up * 0.3f, fov = 60f }, "  (6 big bags: 4 filled, 1 torn, 1 empty)");
                }
                // late in the mission: the flood at its highest (end level), spread into the lot; a placed bag above it
                var weather = Object.FindObjectOfType<FloodResponse.Audio.WeatherController>();
                var spread = Object.FindObjectOfType<FloodSpread>();
                if (weather != null && weather.waterPlane != null)
                {
                    var wp = weather.waterPlane; Vector3 was = wp.position;
                    wp.position = new Vector3(was.x, weather.baseHeight + weather.endLevel, was.z);
                    if (spread != null) spread.Preview(1f, wp.position.y);
                    if (fx != null) fx.Preview(false);
                    if (pileT != null)
                    {
                        Vector3 pp = pileT.position;
                        // Stage 10d: the pile is back on the lot beside the pharmacy: from the pharmacy pavement in front of
                        // the lot, looking in over the pile and the lot water
                        Shoot(new Shot { name = "26d_lot_flooded_late", pos = new Vector3(pp.x - 1.5f, pp.y + 2.4f, pp.z - 6f),
                                         look = pp + Vector3.forward * 4f + up * 0.05f, fov = 70f },
                              string.Format("  (flood at its end level {0:F2} m, spread {1})", weather.endLevel, spread != null ? "fully into the lot" : "MISSING"));
                    }
                    if (west.Count > 0)
                    {
                        FillGaps(west); Markers(west);
                        if (fx != null) fx.Preview(west);
                        Vector3 gp = west[0].attachPoint != null ? west[0].attachPoint.position : west[0].transform.position;
                        Shoot(new Shot { name = "26e_bag_above_water", pos = gp + o * 2.2f + up * 0.45f + Vector3.Cross(up, o) * 0.8f, look = gp + up * 0.05f, fov = 55f },
                              string.Format("  (west door bags at the highest water: water {0:F2} m, bag top about {1:F2} m above the pavement)", weather.endLevel, SandbagMesh.RealHeight(true)));
                        FillGaps(new BarrierGap[0]); Markers(null);
                    }
                    wp.position = was;
                    if (spread != null) spread.Preview(0f, was.y);
                    if (fx != null) fx.Preview(false);
                }
                foreach (var g in gaps) if (g.inflow != null) g.inflow.Simulate(1.2f, true, true);
                if (torn != null)
                {
                    Vector3 tp = torn.transform.position;
                    if (torn.sandTrickle != null) torn.sandTrickle.Simulate(1.5f, true, true);
                    Shoot(new Shot { name = "27_torn_bag_closeup", pos = tp + o * 1.1f + up * 0.7f + Vector3.Cross(up, o) * 0.3f, look = tp + up * 0.05f, fov = 50f }, "  (sand trickling from the tear)");
                }
                if (gaps.Length > 0 && gaps[0].leakJet != null)
                {
                    var g0 = gaps[0]; Vector3 gp = g0.attachPoint != null ? g0.attachPoint.position : g0.transform.position;
                    g0.leakJet.Simulate(0.6f, true, true);
                    Shoot(new Shot { name = "27b_torn_bag_leak_at_gap", pos = gp + o * 1.8f + up * 0.9f + Vector3.Cross(up, o) * 1.0f, look = gp, fov = 55f }, "  (torn bag tried in " + g0.name + ")");
                    g0.leakJet.Clear(true);
                }
            }
            var mist = Find("Current spray (mist)");
            if (mist != null)
            {
                Vector3 sp = mist.position;
                Shoot(new Shot { name = "28_car_mist", pos = sp + new Vector3(4.5f, 1.2f, -5f), look = sp + up * 0.2f, fov = 55f }, "  (fine mist where the current hits the car)");
            }
            var shopM = Find("Shop Facade Marker"); var board = Find("Distribution Board");
            if (hazard != null && shopM != null && board != null)
            {
                Vector3 o = shopM.forward; o.y = 0f; o.Normalize();
                Vector3 b = new Vector3(board.position.x, shopM.position.y, shopM.position.z);
                if (hazard.waterArcs != null) hazard.waterArcs.Emit(25);
                if (hazard.sparks != null) hazard.sparks.Emit(30);
                // Stage 10h-2: the flickers now lie in the street water 1.2 m past the kerb - the camera stands further out
                // in the street and looks down across the kerb, so the board, the pavement and the kerb water are all in view
                Shoot(new Shot { name = "29_live_water_at_shop", pos = b + o * 9.5f + Vector3.right * 3.5f + up * 2.4f, look = b + o * 3.2f + up * 0.3f, fov = 62f }, "  (sparks + blue flickers on the kerb water, power on)");
            }
            return ok;
        }

        /// <summary>Stage 6: Abu Fahad in his doorway (30) and the conversation panel beside him, opened for the shot (31).</summary>
        static int Stage6Shots(StringBuilder report)
        {
            int ok = 0;
            var npc = Object.FindObjectOfType<AbuFahadNPC>();
            if (npc == null) { report.AppendLine("shot 30/31: no Abu Fahad in the scene"); return 0; }
            Vector3 up = Vector3.up, p = npc.transform.position, fwd = npc.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 side = Vector3.Cross(up, fwd);
            var s30 = new Shot { name = "30_abu_fahad_at_door", pos = p + fwd * 3.2f + side * 0.7f + up * 1.6f, look = p + up * 1.3f, fov = 55f };
            report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}", s30.name, V(s30.pos), V(s30.look)));
            if (Render(s30)) ok++;
            var cp = npc.conversation;
            if (cp != null && cp.panelRoot != null)
            {
                Vector3 cam = p + fwd * 2.9f + side * 0.5f + up * 1.65f;
                Vector3 panelPos = p + fwd * 0.8f + side * 1.15f + up * 1.5f;
                cp.Open(panelPos, FloodResponse.AI.AbuFahadRules.Presets);
                Vector3 look = panelPos - cam; look.y = 0f;
                cp.panelRoot.rotation = Quaternion.LookRotation(look);
                cp.ShowHis(FloodResponse.AI.AbuFahadRules.Opening);
                cp.ShowYou("(your own words appear here)");
                var s31 = new Shot { name = "31_conversation_panel", pos = cam, look = (p + panelPos) / 2f + up * 0.1f, fov = 62f };
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (panel opened for the shot)", s31.name, V(s31.pos), V(s31.look)));
                if (Render(s31)) ok++;
                cp.ShowYou("");
                cp.Close();
            }
            return ok;
        }

        /// <summary>
        /// Stage 7: the driver and Abu Fahad posed on their Terrace Spots (where the end fade puts them): the terrace from
        /// the street (32) and the volunteer's own view from the player spot over the railing (33). Put back afterwards.
        /// </summary>
        static int Stage7Shots(StringBuilder report)
        {
            int ok = 0;
            var pSpot = Find("Terrace Spot (player)"); var dSpot = Find("Terrace Spot (driver)"); var aSpot = Find("Terrace Spot (Abu Fahad)");
            if (pSpot == null) { report.AppendLine("shot 32/33: no Terrace Spot (player) in the scene"); return 0; }
            var drv = Object.FindObjectOfType<DriverNPC>(); var abu = Object.FindObjectOfType<AbuFahadNPC>();
            var moved = new List<(Transform t, Vector3 p, Quaternion r)>();
            void Pose(Component c, Transform spot)
            {
                if (c == null || spot == null) return;
                moved.Add((c.transform, c.transform.position, c.transform.rotation));
                c.transform.SetPositionAndRotation(spot.position, spot.rotation);
            }
            Pose(drv, dSpot);                                  // Stage 10: Abu Fahad stays at the ambulance, only the driver goes up
            try
            {
                Vector3 up = Vector3.up, p = pSpot.position, o = pSpot.forward; o.y = 0f; o.Normalize();
                Vector3 side = Vector3.Cross(up, o);
                var s32 = new Shot { name = "32_terrace_everyone", pos = p + o * 9f + side * 2.5f + up * 0.6f, look = p + up * 1.0f, fov = 55f };
                var s33 = new Shot { name = "33_terrace_player_view", pos = p + up * 1.6f, look = p + o * 6f + up * 0.2f, fov = 75f };
                var s33b = new Shot { name = "33b_terrace_side_view", pos = p - o * 0.3f + up * 1.6f, look = p + side * 2f + o * 0.4f + up * 1.1f, fov = 75f };
                foreach (var s in new[] { s32, s33, s33b })
                {
                    report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (driver posed on the terrace)", s.name, V(s.pos), V(s.look)));
                    if (Render(s)) ok++;
                }
            }
            finally { foreach (var m in moved) m.t.SetPositionAndRotation(m.p, m.r); }
            return ok;
        }

        /// <summary>
        /// Stage 8a: Abu Fahad waiting in his doorway away from the board before the power is cut (30b), and the driver
        /// walking on the pavement with the lifebuoy centred around his waist (24b, from the front and from the side).
        /// Everything is put back afterwards.
        /// </summary>
        static int Stage8Shots(StringBuilder report)
        {
            int ok = 0;
            Vector3 up = Vector3.up;
            var abu = Object.FindObjectOfType<AbuFahadNPC>();
            if (abu != null && abu.waitSpot != null)
            {
                Vector3 p0 = abu.transform.position; Quaternion r0 = abu.transform.rotation;
                abu.transform.SetPositionAndRotation(abu.waitSpot.position, abu.waitSpot.rotation);
                Vector3 p = abu.waitSpot.position, o = abu.waitSpot.forward; o.y = 0f; o.Normalize();
                var board = Find("Distribution Board");
                Vector3 mid = board != null ? new Vector3((p.x + board.position.x) / 2f, p.y, p.z) : p;
                var s = new Shot { name = "30b_abu_fahad_waiting", pos = mid + o * 5.5f + up * 1.7f, look = mid + up * 1.2f, fov = 60f };
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (Abu Fahad at his wait spot, {3:F1} m from the board)", s.name, V(s.pos), V(s.look),
                    board != null ? Mathf.Abs(p.x - board.position.x) : -1f));
                if (Render(s)) ok++;
                abu.transform.SetPositionAndRotation(p0, r0);
            }
            else report.AppendLine("shot 30b: no Abu Fahad wait spot");

            var drv = Object.FindObjectOfType<DriverNPC>(); var buoy = Object.FindObjectOfType<Lifebuoy>();
            if (drv != null && buoy != null && drv.seat != null)
            {
                Vector3 d0 = drv.transform.position; Quaternion dr0 = drv.transform.rotation;
                Transform b0p = buoy.transform.parent; Vector3 b0 = buoy.transform.position; Quaternion br0 = buoy.transform.rotation;
                // on the pavement 3 m along the facade from his seat (towards the barrier), walking towards the seat
                Vector3 pos = drv.seat.position + drv.seat.forward * 1.4f - drv.seat.right * 3f;
                Quaternion face = Quaternion.LookRotation(drv.seat.right);
                drv.transform.SetPositionAndRotation(pos, face);
                bool walk = false;
                if (drv.animator != null && drv.animator.runtimeAnimatorController != null)
                {
                    foreach (var par in drv.animator.parameters) if (par.name == "Walking") walk = true;
                    if (walk) { drv.animator.SetBool("Walking", true); drv.animator.Update(0.4f); drv.animator.Update(0.4f); }
                }
                // the same placement as DriverNPC.RingCentre: the spine bone, at least 0.85 m up, flat, turned with him
                Transform spine = drv.animator != null && drv.animator.isHuman ? drv.animator.GetBoneTransform(HumanBodyBones.Spine) : null;
                if (spine == null) foreach (var t in drv.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith(" Spine") || t.name == "Spine") { spine = t; break; }
                Vector3 c = spine != null ? new Vector3(spine.position.x, Mathf.Max(spine.position.y, pos.y + 0.85f), spine.position.z) : pos + up * 1f;
                buoy.transform.SetParent(null, true);
                buoy.transform.SetPositionAndRotation(c, Quaternion.Euler(0f, face.eulerAngles.y, 0f));
                Vector3 f = face * Vector3.forward, side = face * Vector3.right;
                var front = new Shot { name = "24b_driver_ring_front", pos = pos + f * 2.6f + up * 1.5f, look = pos + up * 1.0f, fov = 50f };
                var sideS = new Shot { name = "24c_driver_ring_side", pos = pos + side * 2.6f + up * 1.4f, look = pos + up * 1.0f, fov = 50f };
                foreach (var s in new[] { front, sideS })
                {
                    report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (driver walking{3}, ring at {4} - {5})", s.name, V(s.pos), V(s.look),
                        walk ? "" : " - NO WALK CLIP", V(c), spine != null ? "spine bone " + spine.name : "NO SPINE BONE, fallback height"));
                    if (Render(s)) ok++;
                }
                if (walk) { drv.animator.SetBool("Walking", false); drv.animator.Rebind(); drv.animator.Update(0.5f); }
                drv.transform.SetPositionAndRotation(d0, dr0);
                buoy.transform.SetParent(b0p, true); buoy.transform.SetPositionAndRotation(b0, br0);
            }
            else report.AppendLine("shot 24b/24c: driver, lifebuoy or seat missing");
            return ok;
        }

        /// <summary>
        /// Stage 10: the driver dropped into the deep water at the car, holding the lifebuoy (22b: how deep is it?), and
        /// Abu Fahad sitting on the ambulance's rear step with the paramedic (30c). Put back afterwards.
        /// </summary>
        static int Stage10Shots(StringBuilder report)
        {
            int ok = 0;
            Vector3 up = Vector3.up;
            var drv = Object.FindObjectOfType<DriverNPC>(); var buoy = Object.FindObjectOfType<Lifebuoy>();
            if (drv != null && drv.pullPath != null && drv.pullPath.Length > 1)
            {
                Vector3 d0 = drv.transform.position; Quaternion dr0 = drv.transform.rotation;
                Transform bp = buoy != null ? buoy.transform.parent : null; Vector3 b0 = buoy != null ? buoy.transform.position : Vector3.zero;
                Quaternion br0 = buoy != null ? buoy.transform.rotation : Quaternion.identity;
                Vector3 p = drv.pullPath[1];
                var weather = Object.FindObjectOfType<FloodResponse.Audio.WeatherController>();
                drv.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.forward));
                if (buoy != null) { buoy.transform.SetParent(null, true); buoy.transform.SetPositionAndRotation(p + up * 0.95f, Quaternion.identity); }
                var s = new Shot { name = "22b_driver_in_deep_water", pos = p + new Vector3(-2.5f, 1.5f, 5.5f), look = p + up * 0.6f, fov = 50f };
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (driver posed where he lands in the water, holding the ring; street water {3})", s.name, V(s.pos), V(s.look),
                    weather != null ? (weather.startLevel).ToString("F2") + " m at the start" : "?"));
                if (Render(s)) ok++;
                drv.transform.SetPositionAndRotation(d0, dr0);
                if (buoy != null) { buoy.transform.SetParent(bp, true); buoy.transform.SetPositionAndRotation(b0, br0); }
            }
            var abu = Object.FindObjectOfType<AbuFahadNPC>(); var route = Object.FindObjectOfType<EscortRoute>();
            if (abu != null && route != null && route.seat != null)
            {
                Vector3 a0 = abu.transform.position; Quaternion ar0 = abu.transform.rotation;
                abu.transform.SetPositionAndRotation(route.seat.position, route.seat.rotation);
                bool hasSit = false;
                if (abu.animator != null && abu.animator.runtimeAnimatorController != null)
                    foreach (var par in abu.animator.parameters) if (par.name == "Sitting") hasSit = true;
                if (hasSit) { abu.animator.SetBool("Sitting", true); abu.animator.Update(1f); abu.animator.Update(1f); }
                Vector3 sp = route.seat.position, sf = route.seat.forward;
                var s = new Shot { name = "30c_abu_fahad_at_ambulance", pos = sp + sf * 3.2f + Vector3.Cross(up, sf) * 1.2f + up * 1.5f, look = sp + up * 0.8f, fov = 60f };
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}  (Abu Fahad posed on the rear step{3})", s.name, V(s.pos), V(s.look), hasSit ? "" : " - NO SIT CLIP"));
                if (Render(s)) ok++;
                if (hasSit) { abu.animator.SetBool("Sitting", false); abu.animator.Rebind(); abu.animator.Update(0.5f); }
                abu.transform.SetPositionAndRotation(a0, ar0);
            }
            else report.AppendLine("shot 30c: Abu Fahad, the escort route or its seat missing");
            return ok;
        }

        static void Add(List<Shot> l, string name, Vector3 pos, Vector3 look, float fov) => l.Add(new Shot { name = name, pos = pos, look = look, fov = fov });
        /// <summary>
        /// Stage 10h (playtest): the pavements and the start lot dry at the start (only wet, puddles), the same places and
        /// the pharmacy doorways flooded at minute 12, the water seen from above at minute 12 (no square patches), and the
        /// driver's crate turned upside down.
        /// </summary>
        static int Stage10hShots(StringBuilder report)
        {
            int ok = 0;
            Vector3 up = Vector3.up;
            void Shoot(Shot s, string note)
            {
                report.AppendLine(string.Format("shot {0,-24} cam {1}  look {2}{3}", s.name, V(s.pos), V(s.look), note));
                if (Render(s)) ok++;
            }
            var weather = Object.FindObjectOfType<FloodResponse.Audio.WeatherController>();
            var spread = Object.FindObjectOfType<FloodSpread>();
            var fx = Object.FindObjectOfType<EntranceInflow>();
            var shopM = Find("Shop Facade Marker"); var pharm = Find("Pharmacy Facade Marker"); var cmd = Find("Start Table");
            var barrierT = Find("Pharmacy Entrance Barrier");
            if (weather == null || weather.waterPlane == null) { report.AppendLine("Stage 10h shots: no weather / flood water - skipped"); return 0; }
            var wp = weather.waterPlane; Vector3 was = wp.position;

            void Views(string suffix, string note)
            {
                if (shopM != null)
                {
                    // along the south pavement (Abu Fahad's walk), from in front of the shop towards the start point (east)
                    Vector3 p = shopM.position, o = shopM.forward; o.y = 0f; o.Normalize();
                    Shoot(new Shot { name = "40a_south_pavement_" + suffix, pos = p + o * 1.8f + up * 1.65f - Vector3.right * 3f, look = p + o * 1.8f + Vector3.right * 12f, fov = 65f }, note);
                }
                if (cmd != null)
                {
                    Vector3 c = cmd.position;
                    Shoot(new Shot { name = "40b_start_lot_" + suffix, pos = c + new Vector3(-2f, 1.9f, 4f), look = c + new Vector3(8f, 0f, -3f), fov = 70f }, note);
                }
                if (barrierT != null && pharm != null)
                {
                    Vector3 o = pharm.forward; o.y = 0f; o.Normalize();
                    Vector3 m = new Vector3(barrierT.position.x, pharm.position.y, pharm.position.z);
                    Shoot(new Shot { name = "40c_pharmacy_doors_" + suffix, pos = m + o * 4.5f + up * 1.7f, look = m + up * 0.3f, fov = 65f }, note);
                }
                PathViews(suffix, note);
            }
            // Stage 11b: Abu Fahad's raised path - along it from the shop end (eye height), and from the street side (the
            // boxes and stairs beside it, its edge stones under the water)
            void PathViews(string suffix, string note)
            {
                // (the path lies under the raised-walkway root, not under a [..] root: Find() does not look there)
                var rw = Find("Raised walkway (flood mission)"); Transform pt = null;
                if (rw != null) foreach (var t in rw.GetComponentsInChildren<Transform>(true)) if (t.name == "Path top") { pt = t; break; }
                var pr = pt != null ? pt.GetComponent<Renderer>() : null;
                if (pr == null) return;
                var b = pr.bounds; float top = b.max.y;
                Shoot(new Shot { name = "42a_path_along_" + suffix, pos = new Vector3(b.min.x - 1.5f, top + 1.65f, b.center.z), look = new Vector3(b.min.x + 14f, top, b.center.z), fov = 65f },
                      note + "  [the light path with dark edges, clearly visible under the shallow water, straight, beside the boxes and stairs]");
                Shoot(new Shot { name = "42b_path_from_street_" + suffix, pos = new Vector3(b.min.x + 9f, top + 2.6f, b.max.z + 6f), look = new Vector3(b.min.x + 13f, top, b.center.z), fov = 65f },
                      note + "  [the path on the street side of the boxes and stairs, nothing cut through]");
            }

            // Stage 10i: the strong current at the car, at the start (the scene as built): clearly deep and dangerous
            var car = Find("Stalled Car");
            if (car != null)
            {
                Vector3 cp = car.position;
                Shoot(new Shot { name = "40f_car_deep_water_start", pos = cp + new Vector3(-7f, 2.2f, -6.5f), look = cp + up * 0.5f, fov = 55f },
                      "  (Stage 11, start, from the south pavement: FLAT dark water over the car's tyres (car sunk into the road), foam; no hill of water)");
            }

            // Stage 11: the start (the scene as built): mid-shin water on the pavements, the grey path, the street deeper
            if (spread != null) spread.Preview(0f, was.y);
            if (fx != null) fx.Preview(false);
            Views("start", string.Format("  (start: street water {0:F2} m, pavements about 0.20 m (mid-shin), brown; Abu Fahad's raised path along the houses with about 8 cm on it; the start lot about 10 cm)", weather.startLevel));

            // minute 6 (Abu Fahad's walk)
            float t6 = 0.3f, lvl6 = weather.LevelAt(t6);
            wp.position = new Vector3(was.x, weather.baseHeight + lvl6, was.z);
            if (spread != null) spread.Preview(t6, wp.position.y);
            if (fx != null) fx.Preview(false);
            Views("min6", string.Format("  (minute 6: street water {0:F2} m, pavements a little deeper than at the start)", lvl6));

            // minute 12 of 20: the water is over the pavements and in the lots
            float t12 = 0.6f, lvl = weather.LevelAt(t12);
            wp.position = new Vector3(was.x, weather.baseHeight + lvl, was.z);
            if (spread != null) spread.Preview(t12, wp.position.y);
            if (fx != null) fx.Preview(false);
            Views("flooded_min12", string.Format("  (minute 12: street water {0:F2} m; pavements still below the knee; water coming in at the pharmacy doors)", lvl));
            // from above, minute 12: one even water colour and ripple, no square patches (shore band, lots, start lot)
            if (shopM != null && pharm != null)
            {
                Vector3 c = (shopM.position + pharm.position) / 2f;
                var topPos = new Vector3(c.x + 8f, c.y + 90f, 6f);
                Shoot(new Shot { name = "40d_topdown_water_min12", pos = topPos, look = topPos + Vector3.down, ortho = true, size = 30f },
                      "  (minute 12, from above: the water should be one even colour, no square patches)");
            }
            // Stage 11b: minute 20 (the end), the path only: the most water it ever has (still shallow)
            float lvl20 = weather.LevelAt(1f);
            wp.position = new Vector3(was.x, weather.baseHeight + lvl20, was.z);
            if (spread != null) spread.Preview(1f, wp.position.y);
            if (fx != null) fx.Preview(false);
            PathViews("min20", string.Format("  (minute 20, the end: street water {0:F2} m; about 0.26 m on the path)", lvl20));
            wp.position = was;
            if (spread != null) spread.Preview(0f, was.y);
            if (fx != null) fx.Preview(false);

            // the driver's crate, upside down (empty, the driver stays on the car roof in the editor)
            var crate = Find("Driver seat (crate)"); var seat = Find("Driver Seat");
            if (crate != null && seat != null)
            {
                Vector3 sp = seat.position, sf = seat.forward, sr = seat.right;
                Shoot(new Shot { name = "40e_driver_crate", pos = sp + sf * 1.6f + sr * 1.0f + up * 1.1f, look = sp + up * 0.25f, fov = 50f }, "  (crate upside down, closed side up)");
            }

            // Stage 11 (the swap): the pharmacy beside the shop on the south side, seen from the middle of the street, and
            // the throw from the south pavement to the driver on the car
            if (shopM != null && pharm != null)
            {
                Vector3 mid = (shopM.position + pharm.position) / 2f, o = pharm.forward; o.y = 0f; o.Normalize();
                Shoot(new Shot { name = "41a_south_row_shop_pharmacy", pos = mid + o * 11f + up * 2.4f, look = mid + up * 2.5f, fov = 72f },
                      "  (Stage 11: Abu Fahad's shop and the pharmacy side by side on the south side; the sandbag pile on the lot west of the pharmacy)");
            }
            var throwSpot = Find("Rescue Throw Spot"); var driverT = Find("Driver");
            if (throwSpot != null && driverT != null)
                Shoot(new Shot { name = "41b_throw_from_south_pavement", pos = throwSpot.position + up * 1.65f, look = driverT.position + up * 1.0f, fov = 60f },
                      "  (Stage 11: the player's view from the throw spot on the pharmacy (south) pavement to the driver on the car roof)");
            var pile = Find("Sandbag Pile");
            if (pile != null && pharm != null)
            {
                Vector3 o = pharm.forward; o.y = 0f; o.Normalize();
                Shoot(new Shot { name = "41c_pile_on_west_lot", pos = pile.position + o * 5f + up * 2.2f - Vector3.right * 2f, look = pile.position + up * 0.4f, fov = 60f },
                      "  (Stage 11: the bag pile lengthways on the narrow lot west of the pharmacy)");
            }

            // Stage 11c: one water surface - at the table (no second layer, no line), the lot beside the shop (shallow water,
            // no dry edge), the current fading from the car to the pharmacy kerb
            if (cmd != null)
            {
                Vector3 c = cmd.position;
                Shoot(new Shot { name = "43a_table_one_water", pos = c + new Vector3(1.5f, 1.6f, 2.5f), look = c + new Vector3(-4f, 0f, -2.5f), fov = 70f },
                      "  (Stage 11c: one water surface by the table - no second layer, no line; see-through where it is shallow)");
            }
            var raised = Find("Raised walkway (flood mission)");
            if (raised != null && shopM != null)
            {
                // the raised lot nearest to the shop (south side), seen from the pavement in front of it
                Transform best = null; float bd = float.MaxValue;
                foreach (Transform ch in raised)
                    if (ch.name.StartsWith("Raised south lot"))
                    {
                        float d = Mathf.Abs(ch.position.x - shopM.position.x);
                        if (d < bd) { bd = d; best = ch; }
                    }
                if (best != null)
                {
                    var lb = best.GetComponent<Renderer>().bounds;
                    Vector3 look = new Vector3(lb.center.x, lb.max.y, lb.center.z);
                    Shoot(new Shot { name = "43b_lot_beside_shop", pos = new Vector3(lb.center.x, lb.max.y + 1.7f, lb.max.z + 6f), look = look, fov = 70f },
                          string.Format("  (Stage 11c: the raised lot nearest the shop ({0}) - shallow water all over it, no dry part, no edge)", best.name));
                }
                else report.AppendLine("shot 43b_lot_beside_shop: no raised south lot found");
            }
            if (car != null && throwSpot != null)
            {
                Vector3 cp = car.position, tp = throwSpot.position;
                float midZ = (cp.z + tp.z) / 2f;
                Shoot(new Shot { name = "43c_current_car_to_pharmacy", pos = new Vector3(cp.x - 10f, cp.y + 2.4f, midZ), look = new Vector3(cp.x, wp.position.y, midZ), fov = 60f },
                      "  (Stage 11c: the current - strong at the car (dark, foam), calmer towards the pharmacy kerb)");
                var top = new Vector3(cp.x, cp.y + 40f, midZ);
                Shoot(new Shot { name = "43d_current_topdown", pos = top, look = top + Vector3.down, ortho = true, size = 9f },
                      "  (Stage 11c: from above - the foam and dark water fade from the car to the pharmacy kerb, no border)");
                // Stage 12a: the car standing in deep water - foam against its body, its lower part dimly under the water
                Shoot(new Shot { name = "44a_car_in_water_close", pos = new Vector3(cp.x + 3.5f, wp.position.y + 1.2f, tp.z), look = new Vector3(cp.x, wp.position.y + 0.2f, cp.z), fov = 55f },
                      "  (Stage 12a: low view from the pharmacy side - foam pressed against the body, the lower body dim under the water, no sharp cut)");
                var top2 = new Vector3(cp.x, cp.y + 25f, cp.z);
                Shoot(new Shot { name = "44b_car_foam_topdown", pos = top2, look = top2 + Vector3.down, ortho = true, size = 5f },
                      "  (Stage 12a: from above - the foam ring, widest upstream (east), the wake downstream (west))");
            }
            // Stage 12a: the rain and its splashes simulated for a second (in the editor particles do not run) - soft round
            // drops, no squares
            {
                var sims = new List<ParticleSystem>();
                foreach (var n in new[] { "Rain Splashes", "Rain (far)" })
                {
                    var t = Find(n); var ps = t != null ? t.GetComponent<ParticleSystem>() : null;
                    if (ps != null) { ps.Simulate(1.0f, true, true); sims.Add(ps); }
                }
                if (throwSpot != null && sims.Count > 0)
                {
                    Vector3 e = throwSpot.position + up * 1.65f;
                    Shoot(new Shot { name = "44c_rain_soft_drops", pos = e, look = e + new Vector3(0f, -0.9f, 4f), fov = 60f },
                          "  (Stage 12a: rain and splashes - soft round drops, no white squares)");
                }
                foreach (var ps in sims) ps.Clear(true);
            }
            // Stage 12a-2: the electric arcs on the water in front of the live board, then with the power cut
            {
                var hzd = Object.FindObjectOfType<FloodResponse.Interaction.ElectricHazard>();
                if (hzd != null && hzd.waterArcs != null)
                {
                    Vector3 c = hzd.waterArcs.transform.position;
                    var cam = new Vector3(c.x - 2.5f, c.y + 1.6f, c.z + 3.2f);
                    hzd.SetLive(true);
                    foreach (var ps in new[] { hzd.waterArcs, hzd.waterSparks })
                        if (ps != null) { ps.Simulate(0f, true, true); ps.Emit(12); ps.Simulate(0.03f, true, false); }
                    Shoot(new Shot { name = "45a_sparks_live", pos = cam, look = c, fov = 55f },
                          "  (Stage 12a-2: live board - thin jagged blue-white arcs flat on the water and tiny sparks, no round dots)");
                    hzd.SetLive(false);
                    Shoot(new Shot { name = "45b_sparks_off", pos = cam, look = c, fov = 55f },
                          "  (Stage 12a-2: power cut - no arcs, no sparks)");
                    hzd.SetLive(true);
                    foreach (var ps in new[] { hzd.waterArcs, hzd.waterSparks }) if (ps != null) ps.Clear(true);
                }
                else report.AppendLine("shot 45a/45b: SKIPPED - no electric hazard or water arcs");
            }
            // Stage 12b: the intro's four views on the calm day (applied for the shots, then put back)
            {
                var intro = Object.FindObjectOfType<FloodResponse.Intro.IntroSequence>(true);
                if (intro != null && intro.shotStart != null && intro.shotStart.Length > 0)
                {
                    intro.ApplyCalm(true);
                    string[] what = { "high over the street - clear sunny sky", "the shops, Abu Fahad and the pharmacy - clouds gathering",
                                      "the young man at his parked car - grey sky, dim light", "the street - dark storm clouds (lightning, thunder and rain come at the end)" };
                    for (int i = 0; i < intro.shotStart.Length; i++)
                    {
                        var t = intro.shotStart[i]; if (t == null) continue;
                        intro.PreviewView(i);                                       // Stage 13: the storm level near the end of this view
                        Shoot(new Shot { name = "46" + (char)('a' + i) + "_intro_view" + (i + 1), pos = t.position, look = t.position + t.forward * 10f, fov = 60f },
                              "  (Stage 13 intro, storm building up: " + (i < what.Length ? what[i] : "") + (intro.clouds != null ? "" : "; NO CLOUD LAYER") + ")");
                    }
                    intro.PreviewView(0);
                    // Stage 12c: the walkers' paths from above (bright lines), to see them bend round lamp posts and hydrants
                    var lines = new List<GameObject>();
                    var lineMat = new Material(Shader.Find("Sprites/Default"));
                    Vector3 lo = new Vector3(float.MaxValue, 0f, float.MaxValue), hi = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                    Color[] cols = { Color.magenta, Color.cyan, Color.yellow, Color.green };
                    int wi = 0;
                    foreach (var w in Object.FindObjectsOfType<FloodResponse.Intro.IntroWalker>(true))
                    {
                        if (w.path == null || w.path.Length < 2) continue;
                        var lg = new GameObject("Review path line") { hideFlags = HideFlags.DontSave };
                        var lr = lg.AddComponent<LineRenderer>();
                        lr.sharedMaterial = lineMat; lr.widthMultiplier = 0.12f; lr.positionCount = w.path.Length;
                        lr.startColor = lr.endColor = cols[wi++ % cols.Length];
                        for (int k = 0; k < w.path.Length; k++) { lr.SetPosition(k, w.path[k] + Vector3.up * 0.15f); lo = Vector3.Min(lo, w.path[k]); hi = Vector3.Max(hi, w.path[k]); }
                        lines.Add(lg);
                    }
                    if (lines.Count > 0)
                    {
                        Vector3 pathMid = (lo + hi) / 2f; float pathSize = Mathf.Max((hi.x - lo.x) * 0.5f * Height / (float)Width, (hi.z - lo.z) * 0.5f) + 3f;
                        Shoot(new Shot { name = "46e_intro_walker_paths", pos = new Vector3(pathMid.x, hi.y + 40f, pathMid.z), look = new Vector3(pathMid.x, hi.y, pathMid.z), ortho = true, size = pathSize },
                              "  (Stage 12c: the walkers' paths from above - they bend round lamp posts, hydrants and other props)");
                    }
                    foreach (var lg in lines) Object.DestroyImmediate(lg);
                    Object.DestroyImmediate(lineMat);
                    intro.ApplyCalm(false);
                }
                else report.AppendLine("shot 46a-d: SKIPPED - no intro in the scene");
            }
            return ok;
        }

        static void AddOrtho(List<Shot> l, string name, Vector3 pos, float size) => l.Add(new Shot { name = name, pos = pos, look = pos + Vector3.down, ortho = true, size = size });

        static bool Render(Shot s)
        {
            var go = new GameObject("Review Camera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            Texture2D tex = null;
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.nearClipPlane = 0.05f; cam.farClipPlane = 800f;
                cam.fieldOfView = s.fov > 0f ? s.fov : 60f;
                cam.orthographic = s.ortho; cam.orthographicSize = s.size;
                go.transform.position = s.pos;
                go.transform.rotation = s.ortho ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.LookRotation(s.look - s.pos);
                cam.targetTexture = rt;
                cam.depthTextureMode = DepthTextureMode.Depth;                       // Stage 11c: the flood water shader needs it
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                File.WriteAllBytes(Path.Combine(Folder, s.name + ".png"), tex.EncodeToPNG());
                return true;
            }
            catch (System.Exception e) { Debug.LogWarning("[Review Shots] " + s.name + ": " + e.Message); return false; }
            finally
            {
                if (tex != null) Object.DestroyImmediate(tex);
                rt.Release(); Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------------ ground contact
        static readonly string[] Grounded =
        {
            "Start Table", "Civil Defense Vehicle", "Ambulance", "Paramedic",
            "Pharmacy Entrance Barrier", "Sandbag Pile", "Stalled Car", "Blocked Drain",
        };   // the distribution board hangs on the wall (0.9 m up), so it is not in this list

        static void GroundChecks(StringBuilder report)
        {
            report.AppendLine("GROUND CONTACT  (gap = lowest point of the object minus the highest ground under its footprint; ok within -0.10 .. +0.05 m)");
            foreach (var name in Grounded)
            {
                var t = Find(name); if (t == null) continue;
                var b = ArtLibrary.RendererBounds(t.gameObject);
                float ground = float.NegativeInfinity; int found = 0;
                for (int i = 0; i < 5; i++)
                {
                    float fx = i == 0 ? 0f : (i % 2 == 0 ? 0.35f : -0.35f), fz = i == 0 ? 0f : (i < 3 ? 0.35f : -0.35f);
                    var start = new Vector3(b.center.x + fx * b.size.x, b.min.y + 0.6f, b.center.z + fz * b.size.z);
                    if (GroundBelow(start, t, out float y, skipStaging: true)) { ground = Mathf.Max(ground, y); found++; }
                }
                if (found == 0) { report.AppendLine(string.Format("  {0,-32} NO GROUND FOUND under it  (bottom y {1:F2})", name, b.min.y)); continue; }
                float gap = b.min.y - ground;
                string verdict = gap > 0.05f ? "FLOATING" : gap < -0.10f ? "SINKING" : "ok";
                report.AppendLine(string.Format("  {0,-32} {1,-9} gap {2,6:F2} m   centre {3}  size {4}", name, verdict, gap, V(b.center), V(b.size)));
            }
            report.AppendLine();
        }

        /// <summary>skipStaging: the ground contact check ignores the other staging objects (the ambulance step beside the
        /// paramedic, a vehicle beside the pile): they stand on the ground, they are not the ground.</summary>
        static bool GroundBelow(Vector3 start, Transform ignore, out float y, bool skipStaging = false)
        {
            y = 0f;
            var hits = Physics.RaycastAll(start, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                if (skipStaging && UnderStaging(h.collider.transform)) continue;
                y = h.point.y; return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ aim rays
        static void RayChecks(StringBuilder report)
        {
            report.AppendLine("AIM RAY CHECK  (eye 1.65 m above the ground, standing 1.2 m and 2.0 m away in 8 directions; a spot counts only if a");
            report.AppendLine("               player fits there; OK = the first thing the ray hits belongs to the interactable)");
            var proxies = Object.FindObjectsOfType<InteractableProxy>();
            var targets = new List<(Component target, List<Collider> cols, System.Func<Collider, bool> isTarget)>();
            foreach (var t in Object.FindObjectsOfType<InteractableBase>())
            {
                var cols = new List<Collider>(t.GetComponentsInChildren<Collider>());
                foreach (var p in proxies) if (p.target == t) cols.AddRange(p.GetComponentsInChildren<Collider>());
                var tt = t; targets.Add((t, cols, c => Resolve(c) == tt));
            }
            foreach (var g in Object.FindObjectsOfType<GrabbableItem>())        // sandbags: picked up by aiming at them
            {
                var gg = g; targets.Add((g, new List<Collider>(g.GetComponentsInChildren<Collider>()), c => c.GetComponentInParent<GrabbableItem>() == gg));
            }
            // the doorway bag slots lie flat on the ground and have no solid collider: a carried bag is placed in the open slot
            // nearest to where the player aims (within 3.5 m), so they need no aim check
            int slots = Object.FindObjectsOfType<BarrierGap>().Length;
            if (slots > 0) report.AppendLine("  " + slots + " doorway bag slots: placed by aiming near them within 3.5 m (no aim check needed)");
            foreach (var (target, cols, isTarget) in targets)
            {
                cols.RemoveAll(c => c == null || !c.enabled || c.isTrigger);
                string label = target.name + "  (" + (target.transform.parent != null ? target.transform.parent.name : "-") + ")";
                if (cols.Count == 0) { report.AppendLine(string.Format("  NO COLLIDER  {0}", label)); continue; }
                var own = target.GetComponent<Collider>();
                Vector3 aim = (own != null && own.enabled && !own.isTrigger ? own : cols[0]).bounds.center;

                int spots = 0, good = 0;
                var blockers = new Dictionary<string, int>();
                foreach (float d in new[] { 1.2f, 2.0f })
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * 45f * Mathf.Deg2Rad;
                        var foot = new Vector3(aim.x + Mathf.Sin(a) * d, aim.y + 1.5f, aim.z + Mathf.Cos(a) * d);
                        if (!GroundBelow(foot, null, out float gyy)) continue;
                        if (gyy > aim.y + 0.6f || gyy < aim.y - 3f) continue;                 // on a roof / far below
                        var eye = new Vector3(foot.x, gyy + 1.65f, foot.z);
                        if (Physics.CheckCapsule(new Vector3(foot.x, gyy + 0.45f, foot.z), new Vector3(foot.x, gyy + 1.55f, foot.z), 0.22f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        spots++;
                        Vector3 dir = aim - eye;
                        if (Physics.Raycast(eye, dir.normalized, out var hit, dir.magnitude + 0.5f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (isTarget(hit.collider)) good++;
                            else { string n = hit.collider.name + " / " + (hit.collider.transform.parent != null ? hit.collider.transform.parent.name : "-"); blockers[n] = blockers.TryGetValue(n, out var c) ? c + 1 : 1; }
                        }
                        else blockers["(nothing hit)"] = blockers.TryGetValue("(nothing hit)", out var c2) ? c2 + 1 : 1;
                    }
                string verdict = spots == 0 ? "NO STANDING SPOT" : good == 0 ? "BLOCKED" : "OK";
                var sb = new StringBuilder();
                foreach (var kv in blockers) sb.Append(kv.Key).Append(" x").Append(kv.Value).Append("; ");
                report.AppendLine(string.Format("  {0,-16} {1,2}/{2,-2} {3,-48} at {4}{5}", verdict, good, spots, label, V(aim), blockers.Count > 0 ? "   blocked by: " + sb : ""));
            }
            report.AppendLine();
        }

        static InteractableBase Resolve(Collider c)
        {
            var ii = c.GetComponentInParent<IInteractable>();
            if (ii is InteractableProxy p) return p.target;
            return ii as InteractableBase;
        }

        // ------------------------------------------------------------------ helpers
        static Transform Find(string name)
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root.transform;
                if (!root.name.StartsWith("[")) continue;                      // mission objects live under [..] roots
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            }
            return null;
        }

        static bool UnderStaging(Transform t)
        {
            for (; t != null; t = t.parent) if (t.name == "[Staging]" || t.name == "[Street Hazards]") return true;
            return false;
        }

        static string V(Vector3 v) => string.Format("({0:F1}, {1:F1}, {2:F1})", v.x, v.y, v.z);
    }
}
