using System.Collections.Generic;
using FloodResponse.Audio;
using FloodResponse.Core;
using FloodResponse.Interaction;
using FloodResponse.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
#if XRI_PRESENT
using FloodResponse.XR;
using UnityEngine.XR.Interaction.Toolkit;
#endif

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Places the mission "Flash flood in the old market street" inside the "CITY package" demo scene (255 pixel studios,
    /// Asset Store, free). The demo city's main east-west street (road centre z = 10) is the market street. Its buildings
    /// are replaced by Urban City Buildings (SceneBuilder.Urban). Everything we add is attached to the real facades.
    ///
    ///   staging         fixed on the raised dry lot at the corner east of the shop block (PlaceStaging): situation
    ///                   console, command post, SANAD and the alert board in a row in front of the vehicle
    ///         x ~ -267  Abu Fahad's shop: the real Urban building UB_04 on the south side (its own shop front and awnings).
    ///                   The distribution board is a small box on the wall pier between its two doors.
    ///                   The stalled car stands in the road between the shop and the pharmacy, the blocked drain at the kerb.
    ///         north     the safe building: the nearest Urban building UB_03 on the north side (it carries a PHARMACY board).
    ///                   Both doorways open: 2 bag slots each (4 bags) + a pile of 6 bags on the empty lot beside it; a first-floor terrace beside its fire escape
    ///                   (the safe floor: at the end everyone is placed there after a fade).
    /// </summary>
    public static partial class SceneBuilder
    {
        const string CityDemoScene = "Assets/POLYGON city pack/scene/DemoScene.unity";
        const string CityScenePath = "Assets/Scenes/FloodResponse_City.unity";

        const float StreetZ = 10f;          // road centre line
        const float DefaultGroundY = 69.66f; // street surface in the demo scene

        static float _groundY;

        static bool CityPackAvailable() => AssetDatabase.LoadAssetAtPath<SceneAsset>(CityDemoScene) != null;

        const float GroundProbeHeight = 1.5f;   // above street level: catches kerbs and sidewalks, never shop canopies or roofs

        /// <summary>
        /// World point on the street surface. The probe starts only 1.5 m above the street: starting high (as before) hit
        /// shop canopies and balconies near the facades, so props placed against a house floated at canopy height.
        /// Our own mission objects ([..] roots) are ignored. Falls back to the known street height.
        /// </summary>
        static Vector3 G(float x, float z, float up = 0f)
        {
            float y = _groundY, best = float.NegativeInfinity;
            var hits = Physics.RaycastAll(new Vector3(x, _groundY + GroundProbeHeight, z), Vector3.down, GroundProbeHeight + 6f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits) if (!IsOurs(h.collider.transform) && h.point.y > best) best = h.point.y;
            if (!float.IsNegativeInfinity(best)) y = best;
            return new Vector3(x, y + up, z);
        }

        static bool IsOurs(Transform t) => t.root.name.StartsWith("[");

        static void BuildCity()
        {
            EnsureTmpEssentials();
            Directory_Create("Assets/Scenes");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CityScenePath) != null) AssetDatabase.DeleteAsset(CityScenePath);
            if (!AssetDatabase.CopyAsset(CityDemoScene, CityScenePath))
            {
                EditorUtility.DisplayDialog("Build Demo Scene", "Could not copy the CITY package demo scene.", "OK");
                return;
            }
            var scene = EditorSceneManager.OpenScene(CityScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            _groundY = DefaultGroundY;
            if (Physics.Raycast(new Vector3(-305f, 150f, StreetZ), Vector3.down, out var h0, 300f, ~0, QueryTriggerInteraction.Ignore))
                _groundY = h0.point.y;

            CreateMaterials();
            BrightenCity();

            ArtLibrary.ResetIndex();
            _report.Clear();
            ArtLibrary.OnWarning = w => _report.Add("model: " + w);

            var systems = BuildSystems();

            Section("remove power lines", RemovePowerLines);
            Section("urban buildings", ReplaceStreetBuildings);
            Section("city mission", () => BuildCityMission(systems));
            Section("clear around consoles", ClearAroundStations);
            Section("prefill displays", PrefillDisplays);
            Section("rigs", () => BuildCityRigs(systems));
            Section("post-processing", () => SetupPostProcessing(systems));
            Section("soft particles", SoftenAllParticles);                    // Stage 12a: no square particles anywhere
            Section("cleanup", RemoveMissingScripts);
            // Stage 12b: say it loudly if the intro is not in the scene (the build report and the layout log)
            var introCheck = Object.FindObjectOfType<FloodResponse.Intro.IntroSequence>(true);
            if (introCheck == null) { _report.Add("intro: NOT in the scene (see the 'intro' build step) - the game will start without it"); LayoutLog("WARNING: INTRO MISSING - no IntroSequence in the scene"); }
            else LayoutLog(string.Format("INTRO CHECK: '{0}' in the scene, play intro {1}, {2} view(s), {3} hidden / {4} intro-only object(s)",
                                         introCheck.name, introCheck.playIntro ? "ON" : "OFF", introCheck.shotStart != null ? introCheck.shotStart.Length : 0,
                                         introCheck.hideDuringIntro.Length, introCheck.showDuringIntro.Length));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, CityScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(CityScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Flood Response] City scene built and saved to " + CityScenePath);
            try { ReviewShots.WriteText("build_layout.txt", "City build " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n" + _layoutLog); }
            catch (System.Exception e) { Debug.LogWarning("[Flood Response] could not write build_layout.txt: " + e.Message); }
            ShowReport();
        }

        /// <summary>
        /// Overcast flash-flood weather. The demo city's baked lightmaps are sunny (hard sun shadows), so they are not used:
        /// every city renderer is switched to realtime lighting (no lightmap, so nothing renders black), lit by a soft grey
        /// "sun" and grey ambient light. Grey overcast sky, grey reflections (no blue sky in wet surfaces) and light fog
        /// that hides the dry far distance. All of it is cheap enough for Quest (no baking, no extra cameras).
        /// </summary>
        static void BrightenCity()
        {
            Lightmapping.lightingDataAsset = null;
            int unbaked = 0;
            foreach (var r in Object.FindObjectsOfType<Renderer>(true))
                if (r.lightmapIndex >= 0 && r.lightmapIndex < 0xFFFE) { r.lightmapIndex = -1; unbaked++; }
            int probes = 0;
            foreach (var p in Object.FindObjectsOfType<ReflectionProbe>(true)) { p.enabled = false; probes++; }   // baked with a blue sky
            Debug.Log("[Flood Response] Overcast: " + unbaked + " renderers switched from baked to realtime light, " + probes + " reflection probes off.");

            if (_sky != null) RenderSettings.skybox = _sky;                                 // grey overcast sky (TextureFactory sky_side/sky_top)
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 30f; RenderSettings.fogEndDistance = 190f;
            RenderSettings.fogColor = new Color(0.63f, 0.65f, 0.68f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.67f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.53f, 0.54f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.31f, 0.30f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflection = OvercastReflection();
            RenderSettings.reflectionIntensity = 0.8f;

            Light sun = null;
            foreach (var l in Object.FindObjectsOfType<Light>(true))
                if (l.type == LightType.Directional && (sun == null || l.intensity > sun.intensity)) sun = l;
            if (sun == null)
            {
                sun = new GameObject("Sun (Directional)").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(62f, 30f, 0f);                        // high, diffuse light through clouds
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sun.intensity = 0.62f;
            sun.color = new Color(0.86f, 0.88f, 0.93f);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.3f;                    // faint overcast shadows
            RenderSettings.sun = sun;

            // matte consoles: the shiny metal looks black without reflections
            if (_metal != null) { _metal.SetFloat("_Metallic", 0.1f); _metal.SetFloat("_Glossiness", 0.35f); _metal.color = new Color(0.72f, 0.74f, 0.78f); EditorUtility.SetDirty(_metal); }
            if (_trim != null) { _trim.SetFloat("_Metallic", 0.1f); _trim.color = new Color(0.55f, 0.57f, 0.6f); EditorUtility.SetDirty(_trim); }
        }

        /// <summary>Small grey cube map: what wet ground and puddles reflect (the overcast sky).</summary>
        static Cubemap OvercastReflection()
        {
            string path = MatDir + "/OvercastReflection.cubemap";
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cube == null) { cube = new Cubemap(16, TextureFormat.RGBA32, false); AssetDatabase.CreateAsset(cube, path); }
            var px = new Color[16 * 16];
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
            {
                if (face == CubemapFace.Unknown) continue;
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        float up = face == CubemapFace.PositiveY ? 1f : face == CubemapFace.NegativeY ? 0f : 1f - y / 15f;   // row 0 = top
                        px[y * 16 + x] = Color.Lerp(new Color(0.36f, 0.37f, 0.38f), new Color(0.72f, 0.74f, 0.77f), up);
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply();
            EditorUtility.SetDirty(cube);
            return cube;
        }

        /// <summary>
        /// Rain on the whole city, not only around the player: the near rain (Rain) plus a wide, sparse layer of larger
        /// drops that follows the player and covers everything up to the fog (about 150 m). Cheap: one particle system.
        /// </summary>
        static void FarRain(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Rain (far)"); go.transform.SetParent(parent); go.transform.position = pos + Vector3.up * 12f;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.loop = true; main.startLifetime = 2.6f; main.startSpeed = 12f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            main.startColor = new Color(0.8f, 0.85f, 0.92f, 0.45f); main.maxParticles = 3500;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0.5f; main.prewarm = true;
            var em = ps.emission; em.rateOverTime = 1300f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.rotation = new Vector3(90f, 0f, 0f); sh.scale = new Vector3(150f, 150f, 0.5f);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 6f; r.velocityScale = 0.05f;
            r.sharedMaterial = _rain != null ? _rain : _water;
            go.AddComponent<RainFollower>();
        }

        /// <summary>
        /// Everything that is ground (roads, pavements, plazas, lawns) looks wet: each flat city renderer gets a darker,
        /// glossier copy of its material (Assets/Materials/Wet). Buildings, props and our own objects are not touched.
        /// </summary>
        static void WetGround(Vector3 centre, float radius)
        {
            if (!AssetDatabase.IsValidFolder(MatDir + "/Wet")) AssetDatabase.CreateFolder(MatDir, "Wet");
            var cache = new Dictionary<Material, Material>();
            int renderers = 0;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("[") || root.name == "Urban Buildings (street)") continue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var b = r.bounds;
                    if (b.size.y > 0.8f || Mathf.Max(b.size.x, b.size.z) < 2f) continue;                // flat and wide = ground
                    if (b.max.y > _groundY + 1.0f || b.min.y < _groundY - 1.5f) continue;               // at street level, not roofs
                    if (new Vector2(b.center.x - centre.x, b.center.z - centre.z).magnitude > radius) continue;
                    if (IsBuildingPart(r.transform)) continue;
                    var mats = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i]; if (m == null || AssetDatabase.GetAssetPath(m).Contains("/Wet/")) continue;
                        if (!cache.TryGetValue(m, out var wet)) { wet = WetCopy(m); cache[m] = wet; }
                        if (wet != null) { mats[i] = wet; changed = true; }
                    }
                    if (changed) { r.sharedMaterials = mats; renderers++; }
                }
            }
            LayoutLog(string.Format("wet ground: {0} ground renderers, {1} wet materials", renderers, cache.Count));
        }

        static Material WetCopy(Material src)
        {
            string safeName = string.Join("_", src.name.Split(System.IO.Path.GetInvalidFileNameChars()));
            int id = (AssetDatabase.GetAssetPath(src) + "/" + src.name).GetHashCode() & 0xFFFF;     // same name, different source: different copy
            string path = MatDir + "/Wet/" + safeName + "_" + id.ToString("x4") + "_wet.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            else { m.shader = src.shader; m.CopyPropertiesFromMaterial(src); }
            if (m.HasProperty("_Color")) { var c = src.GetColor("_Color"); m.SetColor("_Color", new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.62f, c.a)); }
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", Mathf.Max(src.GetFloat("_Glossiness"), 0.72f));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Max(src.GetFloat("_Smoothness"), 0.72f));
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 0.8f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
            EditorUtility.SetDirty(m);
            _wetToDry[m] = src;                                                  // Stage 12c: the intro's dry street
            return m;
        }

        /// <summary>Stage 12c: every wet ground material made in this build and the dry material it was made from (the
        /// calm-day intro puts the dry ones back while it runs).</summary>
        static readonly Dictionary<Material, Material> _wetToDry = new Dictionary<Material, Material>();

        /// <summary>Flat dark glossy puddles scattered on the dry ground (not in the flooded street, not on our stations).</summary>
        static void Puddles(Transform parent, Vector3 centre, float radius, Rect flooded, Rect keepClear, int count, float size = 1f, string name = "Puddles",
                            float minAboveStreet = float.NegativeInfinity)
        {
            var root = new GameObject(name).transform; root.SetParent(parent);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Puddle.mat");
            if (mat == null) { mat = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(mat, MatDir + "/Puddle.mat"); }
            mat.color = new Color(0.17f, 0.18f, 0.19f); mat.SetFloat("_Metallic", 0.15f); mat.SetFloat("_Glossiness", 0.95f);
            EditorUtility.SetDirty(mat);
            var rnd = new System.Random(11);
            int placed = 0;
            // Stage 10h-2: never under or against a mission object (crate, bag slots, table...): the bag slots and the
            // driver's seat (with the lifebuoy he puts down beside it) are kept clear by name, everything else by its collider
            var avoid = new List<(Vector3 p, float r)>();
            foreach (var g in Object.FindObjectsOfType<BarrierGap>()) avoid.Add((g.transform.position, 1.2f));
            var seatGo = GameObject.Find("Driver Seat"); if (seatGo != null) avoid.Add((seatGo.transform.position, 1.8f));
            for (int tries = 0; tries < count * 25 && placed < count; tries++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rnd.NextDouble()) * radius;
                float x = centre.x + Mathf.Cos(a) * d, z = centre.z + Mathf.Sin(a) * d;
                if (flooded.Contains(new Vector2(x, z)) || keepClear.Contains(new Vector2(x, z))) continue;
                RaycastHit best = default; bool ok = false;
                foreach (var h in Physics.RaycastAll(new Vector3(x, _groundY + 2f, z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
                    if (!IsOurs(h.collider.transform) && (!ok || h.point.y > best.point.y)) { best = h; ok = true; }
                if (!ok || best.normal.y < 0.97f || best.point.y > _groundY + 0.6f) continue;
                if (best.point.y < _groundY + minAboveStreet) continue;                         // only on the raised pavements / lot
                var c = best.collider.bounds;
                if (Mathf.Max(c.size.x, c.size.z) < 2f) continue;                                  // on a prop, not the ground
                float yaw = rnd.Next(0, 180);
                var scale = new Vector3((0.8f + (float)rnd.NextDouble() * 2.2f) * size, 0.003f, (0.6f + (float)rnd.NextDouble() * 1.4f) * size);
                float pr = Mathf.Max(scale.x, scale.z) / 2f;
                bool near = false;
                foreach (var av in avoid) { var off = av.p - best.point; off.y = 0f; if (off.magnitude < av.r + pr) { near = true; break; } }
                if (!near)
                    foreach (var col in Physics.OverlapSphere(best.point + Vector3.up * 0.3f, pr + 0.5f, ~0, QueryTriggerInteraction.Ignore))
                        if (IsOurs(col.transform) && Mathf.Max(col.bounds.size.x, col.bounds.size.z) < 4f) { near = true; break; }   // a prop, not a floor
                if (near) continue;
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder); p.name = "Puddle"; p.transform.SetParent(root);
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.position = best.point + Vector3.up * 0.018f;                     // above the wet film on the staging lot
                p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                p.transform.localScale = scale;
                var r = p.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p.isStatic = true;
                placed++;
            }
            LayoutLog(name.ToLowerInvariant() + ": " + placed + " on the dry ground");
        }

        static void Directory_Create(string path) { if (!AssetDatabase.IsValidFolder(path)) System.IO.Directory.CreateDirectory(path); }

        const float ShopTargetX = -267f;    // Abu Fahad's shop: the south-side Urban building UB_04 best covering this x
        const string ShopPrefab = "UB_04", SafePrefab = "UB_03";

        /// <summary>Stage 11: the side of the street the pharmacy is on (+1 north, -1 south); set by SwapPharmacyToSouth.</summary>
        static int _pharmSide = 1;

        /// <summary>
        /// Stage 11 (item 7): the whole rescue on one side of the street. The south building right west of the shop (UB_11)
        /// and the north pharmacy building (UB_03) change places: a fresh UB_03 goes into the south slot - its east edge on
        /// the old building's east edge (against the shop), its front on the old front line, turned to the street - and the
        /// other prefab goes into the north slot (west edge and front line kept). Returns the new pharmacy building, or
        /// null (and the pharmacy stays north) when a building is missing.
        /// </summary>
        static Transform SwapPharmacyToSouth()
        {
            _pharmSide = 1;
            var urban = GameObject.Find("Urban Buildings (street)");
            if (urban == null) { LayoutLog("WARNING: building swap: no Urban street buildings - the pharmacy stays on the north side"); return null; }
            var shop = PickBuilding(-1, ShopTargetX, ShopPrefab, 8f);
            if (shop == null) { LayoutLog("WARNING: building swap: no shop building - no swap"); return null; }
            var sb = ArtLibrary.RendererBounds(shop.gameObject);
            Transform west = null; Bounds wb = default; float bestGap = 3f;
            foreach (var (t, b) in StreetBuildings(-1))
            {
                if (t == shop || b.center.x >= sb.center.x) continue;
                float gap = Mathf.Abs(sb.min.x - b.max.x);
                if (gap < bestGap) { bestGap = gap; west = t; wb = b; }
            }
            var north = PickBuilding(+1, sb.center.x, SafePrefab, 8f);
            if (west == null || north == null) { LayoutLog("WARNING: building swap: no building right west of the shop or no north pharmacy - no swap"); return null; }
            var nb = ArtLibrary.RendererBounds(north.gameObject);
            string westPrefab = west.name.Replace("Urban Building ", "").Trim();
            var pPharm = LoadUrbanPrefab(SafePrefab); var pOther = LoadUrbanPrefab(westPrefab);
            if (pPharm == null || pOther == null) { LayoutLog("WARNING: building swap: prefab " + (pPharm == null ? SafePrefab : westPrefab) + " not found - no swap"); return null; }
            float southEast = wb.max.x, southFront = wb.max.z, northWest = nb.min.x, northFront = nb.min.z;
            Object.DestroyImmediate(west.gameObject); Object.DestroyImmediate(north.gameObject);
            var pharm = PlaceUrban(pPharm, urban.transform, true, southEast, southFront, true);
            var other = PlaceUrban(pOther, urban.transform, false, northWest, northFront, false);
            var pb = ArtLibrary.RendererBounds(pharm); var ob = ArtLibrary.RendererBounds(other);
            LayoutLog(string.Format("BUILDING SWAP (Stage 11): pharmacy {0} now SOUTH x {1:F1}..{2:F1} (was north x {3:F1}..{4:F1}); {5} now NORTH x {6:F1}..{7:F1} (was south x {8:F1}..{9:F1}); shop x {10:F1}..{11:F1}",
                                    SafePrefab, pb.min.x, pb.max.x, nb.min.x, nb.max.x, westPrefab, ob.min.x, ob.max.x, wb.min.x, wb.max.x, sb.min.x, sb.max.x));
            if (pb.max.x > sb.min.x + 0.3f) LayoutLog(string.Format("WARNING: building swap: the pharmacy overlaps the shop by {0:F1} m", pb.max.x - sb.min.x));
            _pharmSide = -1;
            Physics.SyncTransforms();
            return pharm.transform;
        }

        static GameObject LoadUrbanPrefab(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { UrbanRoot + "/Urban City Buildings" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.Contains("Mobile_Prefab") || System.IO.Path.GetFileNameWithoutExtension(p) != name) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) return go;
            }
            return null;
        }

        /// <summary>An Urban building facing the street, one edge on 'edgeX' (east edge if alignEast, else west), front on 'front'.</summary>
        static GameObject PlaceUrban(GameObject prefab, Transform parent, bool south, float edgeX, float front, bool alignEast)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = "Urban Building " + prefab.name;
            FaceStreet(inst, south);
            var ib = ArtLibrary.RendererBounds(inst);
            float dx = alignEast ? edgeX - ib.max.x : edgeX - ib.min.x;
            float cx = ib.center.x + dx;
            float groundY = G(cx, south ? front + 1.2f : front - 1.2f).y;
            inst.transform.position += new Vector3(dx, groundY - ib.min.y, south ? front - ib.max.z : front - ib.min.z);
            PrepareUrbanInstance(inst);
            GameObjectUtility.SetStaticEditorFlags(inst, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return inst;
        }

        static void BuildCityMission(Systems s)
        {
            var env = new GameObject("[Flood Mission]").transform;
            _layoutLog.Clear();
            _wetToDry.Clear();
            Physics.SyncTransforms();

            // Stage 11 (item 7): the pharmacy moves to the south side, right west of the shop (swapped with that building)
            Transform swapped = null;
            Section("building swap", () => swapped = SwapPharmacyToSouth());
            Physics.SyncTransforms();
            LogStreetBuildings();

            var shopBuilding = PickBuilding(-1, ShopTargetX, ShopPrefab, 8f);
            float shopX = shopBuilding != null ? ArtLibrary.RendererBounds(shopBuilding.gameObject).center.x : ShopTargetX;
            var safeBuilding = swapped != null ? swapped : PickBuilding(_pharmSide, shopX, SafePrefab, 8f);
            float safeX = safeBuilding != null ? ArtLibrary.RendererBounds(safeBuilding.gameObject).center.x : shopX;
            Section("street signs", () => SwitchOffStreetSigns(safeBuilding));

            ClearCityClutter(new Rect(shopX - 16f, StreetZ - 18f, 32f, 16f));             // south sidewalk at the shop (before measuring it)
            if (_pharmSide > 0) ClearCityClutter(new Rect(safeX - 18f, StreetZ + 2f, 36f, 16f));   // north sidewalk at the safe building
            else ClearCityClutter(new Rect(safeX - 18f, StreetZ - 18f, 36f, 16f));                 // Stage 11: south, beside the shop

            // ---------------------------------------------------------------- raised pavements (Stage 10g)
            // The street is the lowest ground; the pavements (and later the start lot) are raised to kerb height, so the
            // water is deepest in the street and ankle deep on the pavements. Done first: everything else stands on them.
            Section("raised pavements", () => RaiseWalkways());
            Physics.SyncTransforms();
            Section("raised side lots", () => RaiseSideLots());                   // Stage 11c: shallow water on every lot
            Physics.SyncTransforms();

            // ---------------------------------------------------------------- water and rain over the street
            // Stage 10g: the whole street between the two cross streets and over them (the lot and the shore band are
            // added after the staging lot is known, ExtendFloodWater)
            // Stage 11c (playtest: two water layers with a line between them near the table): ONE water surface for the
            // street, the pavements, the start lot and all the lots and alleys beside the street, at one height. Its far
            // edges fade out; where the ground stands above it, the ground hides it; where the water is shallow the flood
            // water shader makes it see-through (no lot pieces, shore band or spreading patches any more)
            var water = BuildFloodWaterMesh(env);
            // Stage 11b: built at the start level (not 5 cm), so the editor, the review shots and everything placed on the
            // water during the build match the first frame of play
            water.transform.position = new Vector3((_wx0 + _wx1) / 2f, _groundY + _paveH + PaveStartDepth, (_wz0 + _wz1) / 2f);
            // the same ripple size as before (the old 120 x 26 m plane): the mesh's UVs run 0..1 over the street area
            _water.mainTextureScale = new Vector2((_wx1 - _wx0) / 120f, (_wz1 - _wz0) / 26f); EditorUtility.SetDirty(_water);
            water.AddComponent<WaterFlow>();
            s.Weather.waterPlane = water.transform;
            s.Weather.baseHeight = _groundY;
            // Stage 10h: one flat water surface, below the raised pavements and lots until minute 10 (they stay dry), then
            // over them up to 15 cm (the final values are set by SetFloodLevelToStep)
            s.Weather.startLevel = _paveH + PaveStartDepth; s.Weather.kerbLevel = -1f;          // Stage 11: wet from the start
            s.Weather.endLevel = _paveH + PaveMaxDepth;
            Splashes(env, water.transform);
            Section("debris", () => Debris(env, water.transform));

            // invisible safety floor just under the street, in case a street tile has no collider
            var safety = Box("Safety floor (invisible)", env, Vector3.zero, new Vector3(_wx1 - _wx0 + 10f, 0.2f, 40f), _grey, isStatic: true);
            safety.transform.position = new Vector3((_wx0 + _wx1) / 2f, _groundY - 0.25f, StreetZ);
            Object.DestroyImmediate(safety.GetComponent<MeshRenderer>());

            // ---------------------------------------------------------------- Abu Fahad's shop (real building, south side)
            var shopRoot = new GameObject("[Abu Fahad Shop]").transform; shopRoot.SetParent(env);
            ShopLayout shop = null;
            Section("abu fahad shop", () => shop = BuildShop(shopRoot, shopBuilding));
            if (shop != null) Section("electric hazard", () => BuildElectricHazard(shopRoot, shop, water.transform));

            // ---------------------------------------------------------------- safe building (real building, north side)
            var safeRoot = new GameObject("[Safe Building]").transform; safeRoot.SetParent(env);
            SafeLayout safe = null;
            _pharmacyStepTop = float.NaN; _doorBagTop = float.NaN;
            Section("safe building", () => safe = BuildSafeBuilding(safeRoot, safeBuilding));
            // the entrance water: keep the waterline on the flood surface, and set the flood so it stays just below the
            // pharmacy step and keeps rising (Task 5: the barrier is needed before the wave arrives)
            var inflowFxs = safeRoot.GetComponentsInChildren<EntranceInflow>(true);
            foreach (var fx in inflowFxs) fx.water = water.transform;
            Section("flood level", () => SetFloodLevelToStep(s.Weather, safe));
            { var wpos = water.transform.position; wpos.y = _groundY + s.Weather.startLevel; water.transform.position = wpos; }   // Stage 11b: at the start level
            // (the flood spread over the lots is set up after the staging lot is cleared, below)

            // ---------------------------------------------------------------- street hazards
            var hz = new GameObject("[Street Hazards]").transform; hz.SetParent(env);
            float doorX = shop != null ? shop.doorX : shopX;
            float entX = safe != null ? safe.entranceX : safeX;
            float carX = (doorX + entX) / 2f, carZ = StreetZ - 0.6f;
            Section("stalled car", () =>
            {
                // a little sunk into the road (Stage 10): the deep water around it covers the sills, above knee height
                var car = ArtLibrary.Place(hz, G(carX, carZ, -CarSink), 78f, 1.5f, 1, true, "Stalled Car", "normalcar1", "normalcar2", "taxi", "car");
                if (car == null) Box("Stalled Car", hz, Vector3.zero, new Vector3(4.2f, 1.4f, 1.8f), _grey).transform.position = G(carX, carZ, 0.7f - CarSink);
                LayoutLog(string.Format("stalled car at x {0:F1}, z {1:F1} (between shop door x {2:F1} and safe entrance x {3:F1})", carX, carZ, doorX, entX));
            });
            Section("strong current", () => BuildStrongCurrent(hz, water.transform, G(carX, carZ)));
            Section("driver", () => BuildDriver(hz, safe));
            float drainX = shop != null ? (shop.boardX + shop.doorX) / 2f : doorX;
            float drainZ = KerbZ(drainX, -1) + 0.45f;                            // in the road gutter, just in front of the south kerb
            Section("blocked drain", () => BuildBlockedDrain(hz, drainX, drainZ));

            // ---------------------------------------------------------------- staging: the old start point (Stage 10d/10e)
            // The lot east of the shop, on the shop's side of the street (chosen by the user, round 1d; back after the
            // Stage 10 playtest): the Civil Defense truck and the ambulance side by side, backs to the street (Stage 10f sketch; lifebuoy on the truck's back), the
            // ambulance in the old row with its crew (Abu Fahad stays there), and one table (START / RESTART / results +
            // situation console) with the alert board beside it, inside the lot and clear of Abu Fahad's route (Stage 10e).
            // The SANAD table is gone (SANAD is on the radio).
            Physics.SyncTransforms();
            Vector3 carT = G(carX, carZ, 0.8f), drainT = G(drainX, drainZ, 0.35f);
            Vector3 boardT = shop != null ? new Vector3(shop.boardX, shop.groundY + 1.3f, shop.f.Z(0.3f)) : carT;
            PlaceStaging(carT, boardT, drainT);
            var foot = StageFootprint();
            // Stage 10e: the whole lot is cleared of loose city props (cart, barrels, umbrella, rubbish bags), from just west
            // of the tall building's east wall to the lot's east edge, from behind the truck to the street water
            var lotRect = Rect.MinMaxRect(_stage.x - 10.4f, _stage.z - 7f, _stage.x + 12.6f, _stage.z + 11f);
            ClearCityClutter(lotRect);
            int lotProps = ClearLotProps(lotRect);
            LayoutLog(string.Format("  staging: {0} loose city prop(s) removed from the lot (x {1:F1}..{2:F1}, z {3:F1}..{4:F1})",
                                    lotProps, lotRect.xMin, lotRect.xMax, lotRect.yMin, lotRect.yMax));
            // Stage 10g: the start lot is raised to the pavement height too (its front strip already is), then covered by
            // the flood water (Stage 10h: under the lot's top until minute 10) with a sloping shore at its edges
            Section("raised start lot", () =>
            {
                // Stage 11b (user): about 10 cm above the pavement, so the start lot has only shallow water (10 -> 28 cm)
                float m2 = RaiseGround(Rect.MinMaxRect(lotRect.xMin, lotRect.yMin, Mathf.Min(lotRect.xMax, _raiseX1), -4.5f), "start lot", _paveH + StartLotRise);
                LayoutLog(string.Format("  start lot raised {0:F2} m above the pavement ({1:F2} m above the street): {2:F0} m2", StartLotRise, _paveH + StartLotRise, m2));
            });
            Physics.SyncTransforms();
            _stage = new Vector3(_stage.x, G(_stage.x, _stage.z).y, _stage.z);
            // Stage 11c: no separate lot water or shore band - the one water surface already covers the lot
            var st = new GameObject("[Staging]").transform; st.SetParent(env);
            _spawnSet = false;
            // Stage 10e order: the vehicles, then Abu Fahad's route next to the houses, then the table and the alert board
            // inside the lot, clear of both
            (Transform seat, Bounds truck, Bounds amb) veh = (null, default, default);
            Section("staging vehicles", () => veh = BuildStartVehicles(st, s));
            Physics.SyncTransforms();
            EscortRoute escort = null;
            if (shop != null && veh.seat != null) Section("escort route", () => escort = BuildEscortRoute(env, shop, veh.seat));
            Physics.SyncTransforms();
            Section("staging table", () => PlaceStartTable(st, escort, veh.truck, veh.amb, carT, boardT, drainT));
            // Stage 11c: no spreading water patches on the lots - they are raised (shallow) and under the one water surface
            Physics.SyncTransforms();

            // ---------------------------------------------------------------- wet city: dark glossy ground and puddles
            // Stage 11c: the whole area of the one water surface - no wet film or puddle under it (a second see-through
            // layer under the water showed as a line near the table)
            var floodRect = _waterRect;
            Section("wet ground", () => WetGround(new Vector3(-272f, _groundY, StreetZ), 170f));
            Section("wet staging ground", () => WetUnder(foot));
            // Stage 11c: no wet film on the start lot - it is under the one water surface now
            Section("wet ground around staging", () => WetAroundStaging(env, _stage, floodRect, 45f));
            Section("puddles", () => Puddles(env, new Vector3(-272f, _groundY, StreetZ), 75f, floodRect, foot, 70));
            // (Stage 11: no puddles on the pavements and the start lot any more - they are under the flood from the start)
            Section("outskirts ground", () => OutskirtsGround(env, _stage));
            // rain starts over the staging area (where the player spawns) and then follows the player
            Rain(env, new Vector3(_stage.x, _stage.y + 14f, _stage.z), 50f, 50f);
            FarRain(env, new Vector3(_stage.x, _stage.y + 14f, _stage.z));

            // ---------------------------------------------------------------- location zones for SANAD
            Zone(env, "Staging area", G(_stage.x, _stage.z));
            Zone(env, "Market street", G((carX + doorX) / 2f, StreetZ));
            Zone(env, "Abu Fahad's shop", G(doorX, shop != null ? shop.f.Z(2f) : StreetZ - 6f));
            Zone(env, "Pharmacy (safe floor)", G(entX, safe != null ? safe.f.Z(2f) : StreetZ + _pharmSide * 6f));
            if (safe != null) Section("crescent aim", () => AimCrescent(safeRoot, _stage, safe.f));

            // ---------------------------------------------------------------- the pharmacy entrance ends the mission
            // (Stage 7: when the player and both residents are here, fade to black and place everyone on the terrace)
            var zone = Object.FindObjectOfType<AssemblyPointZone>();
            if (zone != null)
            {
                zone.name = "[Pharmacy Entrance Zone]";
                if (safe != null)
                {
                    zone.transform.position = safe.entranceZoneCentre;
                    zone.halfExtents = safe.entranceZoneHalf;
                }
                else zone.transform.position = G(safeX, StreetZ + _pharmSide * 6f);
            }

            // ---------------------------------------------------------------- the lifebuoy on the back of the truck (task 6)
            Section("lifebuoy", () => BuildLifebuoy(st, hz.Find("Driver") != null ? hz.Find("Driver").GetComponent<DriverNPC>() : null, water.transform));

            // ---------------------------------------------------------------- Abu Fahad in his shop doorway (tasks 4 and 5)
            if (shop != null) Section("abu fahad", () => BuildAbuFahad(shopRoot, shop));

            // ---------------------------------------------------------------- Stage 12b: the calm-day intro before the game
            if (shop != null && safe != null) Section("intro", () => BuildIntro(env, hz, shopRoot, safeRoot, shop, safe, water.transform));

            // ---------------------------------------------------------------- Task 8: the player and the driver up to the terrace
            if (zone != null) Section("move up", () => SetupMoveUp(zone, safeRoot, hz));

            // ---------------------------------------------------------------- SANAD on the radio (R on desktop, Y on the left VR controller)
            Section("sanad radio", () => BuildSanadRadio(s));

            if (s.Siren == null) s.Siren = s.Root.AddComponent<SirenController>();
            s.Siren.beaconLights = s.Beacons.ToArray();

            // Stage 10h (playtest: "a white see-through panel leaning near the driver"): every visible object near his seat
            var seatGo = GameObject.Find("Driver Seat");
            if (seatGo != null) Section("objects near the driver seat", () => LogObjectsNear(seatGo.transform.position, 2.5f, "the driver seat"));
        }

        /// <summary>
        /// Stage 12b: the intro (IntroSequence, once per session, about 18 s): the calm day before the flood. Built here:
        /// - the young man's car PARKED at the north kerb (user: not in the middle of the street, at another spot than
        ///   where it stalls later), a copy of the stalled car without its effects, on a free stretch of the kerb lane;
        /// - the young man (the driver's model) walking out along the pavement to his car;
        /// - three passers-by on the pavements;
        /// - four slow views (start / end points, their rotation = the view direction);
        /// - what the calm day hides: the flood water (with the foam, current and arcs on it), the stalled car, the
        ///   driver, the debris, the live board's effects, the water pouring into the pharmacy doors;
        /// - a bright procedural sky (CalmSky.mat) and the sounds (IntroAmbience).
        /// Everything shown only in the intro starts switched off, so RESTART and a skipped intro never show it.
        /// </summary>
        /// <summary>
        /// Stage 13 (Reem): the intro's cloud layer - a dome 300 m across over the market street with a drifting cloud
        /// layer (FloodResponse/IntroClouds, generated tiling noise). IntroSequence makes the clouds gather and darken with the
        /// storm level. Switched off outside the intro.
        /// </summary>
        static Renderer BuildIntroClouds(Transform parent, Vector3 centre)
        {
            var sh = Shader.Find("FloodResponse/IntroClouds");
            if (sh == null) { LayoutLog("  WARNING: intro clouds: shader FloodResponse/IntroClouds not found (Assets/Shaders/IntroClouds.shader) - no clouds"); return null; }
            string texPath = MatDir + "/IntroCloudNoise.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                // tiling value-noise fBm (5 octaves), stretched a little so the clouds are wider than deep
                const int N = 256; var px = new Color[N * N]; var rnd = new System.Random(1213);
                int[] periods = { 4, 8, 16, 32, 64 }; float[] amps = { 0.5f, 0.25f, 0.13f, 0.07f, 0.05f };
                var lattices = new float[periods.Length][];
                for (int o = 0; o < periods.Length; o++) { int p = periods[o]; lattices[o] = new float[p * p]; for (int i = 0; i < p * p; i++) lattices[o][i] = (float)rnd.NextDouble(); }
                float Smooth(float t) => t * t * (3f - 2f * t);
                float min = float.MaxValue, max = float.MinValue; var raw = new float[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float v = 0f;
                        for (int o = 0; o < periods.Length; o++)
                        {
                            int p = periods[o]; float fx = x / (float)N * p, fy = y / (float)N * p;
                            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy); float tx = Smooth(fx - x0), ty = Smooth(fy - y0);
                            float L(int a, int b) => lattices[o][((b % p + p) % p) * p + ((a % p + p) % p)];
                            v += amps[o] * Mathf.Lerp(Mathf.Lerp(L(x0, y0), L(x0 + 1, y0), tx), Mathf.Lerp(L(x0, y0 + 1), L(x0 + 1, y0 + 1), tx), ty);
                        }
                        raw[y * N + x] = v; min = Mathf.Min(min, v); max = Mathf.Max(max, v);
                    }
                for (int i = 0; i < raw.Length; i++) { float v = (raw[i] - min) / Mathf.Max(0.0001f, max - min); px[i] = new Color(v, v, v, 1f); }
                tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Intro cloud noise", wrapMode = TextureWrapMode.Repeat };
                tex.SetPixels(px); tex.Apply(true);
                AssetDatabase.CreateAsset(tex, texPath);
            }
            string matPath = MatDir + "/IntroClouds.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); } else mat.shader = sh;
            mat.SetTexture("_MainTex", tex);
            EditorUtility.SetDirty(mat);

            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "Intro clouds (dome)";
            Object.DestroyImmediate(dome.GetComponent<Collider>());
            dome.transform.SetParent(parent, false);
            dome.transform.position = centre;
            dome.transform.localScale = Vector3.one * 300f;                          // radius 150 m: inside the far clip (220 m)
            var r = dome.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            dome.SetActive(false);                                                   // only the intro shows it
            LayoutLog(string.Format("  intro clouds: dome 300 m across at x {0:F1}, z {1:F1} (clear at first; gather and darken view by view)", centre.x, centre.z));
            return r;
        }

        static void BuildIntro(Transform env, Transform hz, Transform shopRoot, Transform safeRoot, ShopLayout shop, SafeLayout safe, Transform water)
        {
            var root = new GameObject("[Intro]").transform; root.SetParent(env);
            var intro = root.gameObject.AddComponent<FloodResponse.Intro.IntroSequence>();
            intro.ambience = root.gameObject.AddComponent<FloodResponse.Intro.IntroAmbience>();
            intro.sun = RenderSettings.sun;
            float midX = (shop.doorX + safe.entranceX) / 2f;
            float gy = G(midX, StreetZ).y;
            var shown = new List<GameObject>();

            // ---- the parked car: a copy of the stalled car, turned along the street, at the north kerb
            var carT = hz.Find("Stalled Car");
            float px = midX + 12f, pz = StreetZ + 3f; GameObject parked = null;
            if (carT != null)
            {
                parked = Object.Instantiate(carT.gameObject, root);
                parked.name = "Intro parked car (young man's)";
                foreach (var ps in parked.GetComponentsInChildren<ParticleSystem>(true)) if (ps != null && ps.gameObject != parked) Object.DestroyImmediate(ps.gameObject);
                foreach (var mb in parked.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.DestroyImmediate(mb);
                foreach (var t in parked.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                parked.transform.rotation = Quaternion.Euler(0f, 12f, 0f) * carT.rotation;     // built at 78 deg: now along the street
                var pb = ArtLibrary.RendererBounds(parked);
                float halfL = pb.extents.x, halfW = pb.extents.z;
                string where = "WARNING: no free kerb stretch found - default spot";
                foreach (float off in new[] { 12f, -12f, 15f, -15f, 18f, -18f, 21f, -21f, 9f, -9f })
                {
                    float x = midX + off;
                    if (Mathf.Abs(x - carT.position.x) < 7f) continue;
                    float kerb = KerbZ(x, 1), z = kerb - 0.25f - halfW;
                    float y = G(x, z).y;
                    if (y > gy + 0.06f) continue;                                    // not on the road
                    bool blocked = false;
                    foreach (var c in Physics.OverlapBox(new Vector3(x, y + 0.95f, z), new Vector3(halfL + 0.4f, 0.6f, halfW + 0.05f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (!c.transform.IsChildOf(parked.transform)) { blocked = true; break; }
                    if (blocked) continue;
                    px = x; pz = z; where = string.Format("{0:+0;-0} m from the middle of the scene street", off); break;
                }
                pb = ArtLibrary.RendererBounds(parked);
                float ground = G(px, pz).y;
                parked.transform.position += new Vector3(px - pb.center.x, ground - pb.min.y, pz - pb.center.z);
                shown.Add(parked);
                LayoutLog(string.Format("INTRO (Stage 12b): parked car at x {0:F1}, z {1:F1} (north kerb lane, {2}); the stall spot is x {3:F1}", px, pz, where, carT.position.x));
            }
            float kerbN = KerbZ(px, 1);

            // ---- hidden on the calm day (worked out first: the passers-by's paths ignore what is hidden)
            var hide = new List<GameObject> { water.gameObject };
            var debris = env.Find("[Floating Debris]"); if (debris != null) hide.Add(debris.gameObject);
            foreach (Transform c in hz)
            {
                string n = c.name.ToLowerInvariant();
                if (c.name == "Stalled Car" || c.name == "Driver" || n.Contains("current") || n.Contains("mist") || n.Contains("spray") || n.Contains("splash")) hide.Add(c.gameObject);
                // Stage 12c (playtest: flood debris in the calm street): the blocked drain's rubbish (the drain cover stays)
                if (c.name == "Blocked Drain")
                    foreach (Transform d in c) if (!d.name.ToLowerInvariant().Contains("cover")) hide.Add(d.gameObject);
            }
            var hzr = shopRoot.Find("Electric Hazard (live board)"); if (hzr != null) hide.Add(hzr.gameObject);
            foreach (var fx in safeRoot.GetComponentsInChildren<EntranceInflow>(true)) if (!hide.Contains(fx.gameObject)) hide.Add(fx.gameObject);
            // Stage 12c: the puddles and wet patches (the calm street is dry), and any of our objects called debris, rubbish...
            foreach (Transform c in env)
            {
                string n = c.name.ToLowerInvariant();
                if (c != root && (n.StartsWith("puddles") || n.StartsWith("wet film")) && !hide.Contains(c.gameObject)) hide.Add(c.gameObject);
            }
            string[] junk = { "debris", "rubbish", "trash", "garbage", "litter", "plank", "newspaper", "cardboard", "bottle", "paper" };
            string[] notJunk = { "bin", "can", "container", "dumpster", "skip", "basket" };   // bins stand there on a normal day too
            bool IsJunk(string n) { foreach (var k in notJunk) if (n.Contains(k)) return false; foreach (var k in junk) if (n.Contains(k)) return true; return false; }
            bool InHide(Transform t) { for (; t != null; t = t.parent) if (hide.Contains(t.gameObject)) return true; return false; }
            foreach (var t in env.GetComponentsInChildren<Transform>(true))
                if (t != env && !t.IsChildOf(root) && IsJunk(t.name.ToLowerInvariant()) && !InHide(t)) hide.Add(t.gameObject);
            // the city pack's own litter lying on the street and pavements around the mission (small, near the ground)
            var streetArea = Rect.MinMaxRect(midX - 60f, StreetZ - 14f, midX + 60f, StreetZ + 14f);
            int cityLitter = 0;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name.StartsWith("[") || go.name == "Urban Buildings (street)") continue;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (!IsJunk(t.name.ToLowerInvariant()) || InHide(t) || !streetArea.Contains(new Vector2(t.position.x, t.position.z))) continue;
                    var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                    Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    if (b.size.magnitude > 3f || b.min.y > gy + 1.5f) continue;     // small and lying low
                    hide.Add(t.gameObject); cityLitter++;
                }
            }
            LayoutLog(string.Format("  intro: {0} city litter object(s) hidden on the calm day", cityLitter));

            // ---- obstacles for the walkers (Stage 12c, playtest: they walked through lamp posts and hydrants): everything
            // visible standing on the ground near the pavements that is not a building, not flat and not hidden in the
            // intro - by its visible bounds (many city props have no collider)
            var obstacles = new List<Rect>(); var obstacleNames = new List<string>();
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                if (r is ParticleSystemRenderer || !r.enabled) continue;
                var t = r.transform;
                if (t.IsChildOf(root) || InHide(t)) continue;
                var b = r.bounds;
                if (!streetArea.Contains(new Vector2(b.center.x, b.center.z))) continue;
                if (b.size.y < 0.35f || Mathf.Max(b.size.x, b.size.z) > 3f) continue;      // flat ground, or a building / vehicle-size block
                if (b.min.y > gy + 1.2f) continue;                                          // hanging signs, awnings, balconies
                if (Mathf.Abs(b.center.z - StreetZ) < 3.5f) continue;                       // the road itself (the walkers stay on the pavements)
                obstacles.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));
                obstacleNames.Add(t.name);
            }
            const float Clear = 0.35f;
            bool Free(float x, float z, out string hit)
            {
                hit = null;
                for (int i = 0; i < obstacles.Count; i++)
                {
                    var o = obstacles[i];
                    float cx = Mathf.Clamp(x, o.xMin, o.xMax), cz = Mathf.Clamp(z, o.yMin, o.yMax);
                    if ((cx - x) * (cx - x) + (cz - z) * (cz - z) < Clear * Clear) { hit = obstacleNames[i]; return false; }
                }
                return true;
            }
            // a walk along the pavement on 'side' (+1 north, -1 south), 'fromKerb' metres in from the kerb, bending round
            // what stands in the way (points every 0.5 m, sidesteps ramped over 1 m, kept between the kerb and the houses)
            Vector3[] Walk(float x0, float x1, int side, float fromKerb, out string note)
            {
                float step = 0.5f; int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(x1 - x0) / step));
                var xs = new float[n + 1]; var off = new float[n + 1]; var lo = new float[n + 1]; var hi = new float[n + 1]; var basez = new float[n + 1];
                var avoided = new HashSet<string>(); int stuck = 0;
                float[] tries = { 0f, 0.3f, -0.3f, 0.6f, -0.6f, 0.9f, -0.9f, 1.2f, -1.2f };
                for (int i = 0; i <= n; i++)
                {
                    float x = Mathf.Lerp(x0, x1, i / (float)n); xs[i] = x;
                    float kerb = KerbZ(x, side);
                    float house = WallHit(x, side, out float wz) ? wz : kerb + side * 4f;
                    float zKerb = kerb + side * 0.35f, zHouse = house - side * 0.4f;
                    lo[i] = Mathf.Min(zKerb, zHouse); hi[i] = Mathf.Max(zKerb, zHouse);
                    basez[i] = Mathf.Clamp(kerb + side * fromKerb, lo[i], hi[i]);
                    off[i] = float.NaN;
                    foreach (var d in tries)
                    {
                        float z = basez[i] + d; if (z < lo[i] || z > hi[i]) continue;
                        if (Free(x, z, out string h)) { off[i] = d; break; }
                        avoided.Add(h);
                    }
                    if (float.IsNaN(off[i])) { off[i] = i > 0 ? off[i - 1] : 0f; stuck++; }
                }
                // ramp the sidesteps: each point takes the largest sidestep within 1 m around it (same direction)
                var smooth = new float[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float best = off[i];
                    for (int k = Mathf.Max(0, i - 2); k <= Mathf.Min(n, i + 2); k++)
                        if (Mathf.Abs(off[k]) > Mathf.Abs(best) && Mathf.Sign(off[k]) == Mathf.Sign(best == 0f ? off[k] : best)) best = off[k];
                    float z = Mathf.Clamp(basez[i] + best, lo[i], hi[i]);
                    smooth[i] = Free(xs[i], z, out _) ? best : off[i];                 // never ramp into something
                }
                var pts = new Vector3[n + 1];
                for (int i = 0; i <= n; i++) pts[i] = G(xs[i], Mathf.Clamp(basez[i] + smooth[i], lo[i], hi[i]));
                int blocked = 0; foreach (var p in pts) if (!Free(p.x, p.z, out _)) blocked++;
                note = string.Format("{0} obstacle(s) walked round{1}{2}", avoided.Count, avoided.Count > 0 ? " (" + string.Join(", ", avoided) + ")" : "",
                                     blocked > 0 ? string.Format("; WARNING: {0} point(s) still too close to something (no room on the pavement)", blocked) : "");
                return pts;
            }

            // ---- people: Rocketbox only (Stage 12c, playtest: the woman and the boy slid along without moving their legs -
            // they were models from another pack without a humanoid skeleton, so the shared idle/walk clips could not move
            // them). A person whose model cannot play the clips is left out.
            GameObject Person(string name, string model, string ctrl, bool female, float height, Vector3[] path, float delay, float speed, float endYaw, string note,
                              Color? top = null, Color? trousers = null, Color? hair = null)
            {
                var m = ArtLibrary.Place(root, path[0], 0f, height, 1, false, name, true, model);
                if (m == null) { LayoutLog("  WARNING: intro person " + name + ": model " + model + " not found - left out"); return null; }
                FixRocketboxMaterials(m);
                if (top.HasValue) DressCharacter(m, "Intro_" + name.Replace(' ', '_'), top.Value, trousers ?? Color.grey, hair ?? Color.black);
                var anim = SetupClipAnimator(m, ctrl, female ? "f_idle_neutral_01" : "m_idle_neutral_01", female ? "f_walk_neutral" : "m_walk_neutral");
                bool human = anim != null && anim.avatar != null && anim.avatar.isHuman && anim.avatar.isValid;
                if (!human)
                {
                    LayoutLog("  WARNING: intro person " + name + ": model " + model + " has no humanoid skeleton (the walk clip cannot move it) - left out");
                    Object.DestroyImmediate(m); return null;
                }
                var w = m.AddComponent<FloodResponse.Intro.IntroWalker>();
                w.path = path; w.delay = delay; w.speed = speed; w.endYaw = endYaw; w.animator = anim;
                if (path.Length > 1) { var d = path[1] - path[0]; d.y = 0f; if (d.sqrMagnitude > 0.001f) m.transform.rotation = Quaternion.LookRotation(d); }
                shown.Add(m);
                LayoutLog(string.Format("  intro person {0} ({1}, humanoid ok): {2} points from ({3:F1}, {4:F1}) to ({5:F1}, {6:F1}), starts after {7:F1} s; {8}", name, model, path.Length,
                                        path[0].x, path[0].z, path[path.Length - 1].x, path[path.Length - 1].z, delay, note));
                return m;
            }
            // the young man: along the pavement to the pavement side of his car, then turns to it (180 = facing the road)
            {
                var yp = Walk(px + 4.6f, px + 0.4f, 1, 1.5f, out string yn);
                var list = new List<Vector3>(yp) { G(px + 0.4f, kerbN + 0.45f) };
                Person("Intro young man (driver)", "male_adult_18", "Rocketbox_IntroDriver", false, 1.78f, list.ToArray(), 8.5f, 1.1f, 180f, yn);
            }
            // a mother and her son side by side on the north pavement (she nearer the houses), a woman on the south pavement
            {
                var pm = Walk(midX - 16f, midX + 14f, 1, 1.6f, out string nm);
                var pb = Walk(midX - 16f, midX + 14f, 1, 0.9f, out string nb);
                Person("Intro passer-by (woman)", "female_adult_14", "Rocketbox_IntroWoman", true, 1.66f, pm, 0f, 1.0f, 90f, nm,
                       new Color(0.55f, 0.24f, 0.3f), new Color(0.2f, 0.2f, 0.28f), new Color(0.12f, 0.08f, 0.06f));
                Person("Intro passer-by (boy)", "male_child_01", "Rocketbox_IntroBoy", false, 1.3f, pb, 0f, 1.0f, 90f, nb);
                var ps = Walk(shop.doorX + 14f, midX - 16f, -1, 1.0f, out string ns);
                Person("Intro passer-by (woman 2)", "female_adult_14", "Rocketbox_IntroWoman2", true, 1.64f, ps, 0.5f, 1.1f, 270f, ns,
                       new Color(0.2f, 0.4f, 0.55f), new Color(0.75f, 0.72f, 0.66f), new Color(0.2f, 0.14f, 0.1f));
            }
            float kN = KerbZ(midX, 1);

            // ---- the four views (all moves slow and level; VR uses only the heading)
            Transform Point(string name, Vector3 pos, Vector3 look)
            {
                var t = new GameObject(name).transform; t.SetParent(root); t.position = pos;
                t.rotation = Quaternion.LookRotation(look - pos); return t;
            }
            var starts = new List<Transform>(); var ends = new List<Transform>();
            void View(int i, Vector3 pos, Vector3 look, Vector3 move)
            {
                starts.Add(Point("Intro view " + i + " (start)", pos, look));
                ends.Add(Point("Intro view " + i + " (end)", pos + move, look + move));
            }
            View(1, new Vector3(midX + 30f, gy + 13f, StreetZ - 1f), new Vector3(midX - 8f, gy, StreetZ), new Vector3(-1.8f, 0f, 0f));
            // Stage 13d/13e (shot 46b: straight at the shops, the doors and the sky above 12 m facades do not fit in one
            // view): a diagonal view - from the pavement about 12 m beyond Abu Fahad's shop, near the kerb, looking along
            // the street at the shop and the pharmacy. The shop fronts are on the left, the open street with a wide strip of
            // sky on the right; the camera drifts slowly towards the shops
            {
                var eye = new Vector3(shop.doorX + 12f, gy + 1.9f, kN - 2.5f);
                var look = new Vector3(midX - 2f, gy + 3.5f, shop.f.front + 1f);
                View(2, eye, look, new Vector3(look.x - eye.x, 0f, look.z - eye.z).normalized * 1.4f);   // level
                LayoutLog(string.Format("  intro view 2 (diagonal): eye x {0:0.0}, z {1:0.0}; looks at x {2:0.0}, z {3:0.0} ({4:0} deg off the street)",
                    eye.x, eye.z, look.x, look.z, Vector3.Angle(new Vector3(look.x - eye.x, 0f, look.z - eye.z), new Vector3(Mathf.Sign(look.x - eye.x), 0f, 0f))));
            }
            View(3, new Vector3(px - 5.5f, gy + 1.65f, pz - 4.2f), new Vector3(px + 0.8f, gy + 1.0f, kerbN + 0.6f), new Vector3(1.2f, 0f, 0f));
            View(4, new Vector3(safe.entranceX - 8f, gy + 1.8f, StreetZ + 0.5f), new Vector3(safe.entranceX + 25f, gy + 6f, StreetZ - 1f), new Vector3(1.4f, 0f, 0f));
            intro.shotStart = starts.ToArray(); intro.shotEnd = ends.ToArray();
            // Stage 13 (Reem): the storm builds up across all four views; the last view is longer, so the lightning, the
            // thunder and the first rain at its end can be seen
            intro.shotSeconds = new[] { 4.5f, 4.5f, 4.5f, 6.0f };
            intro.stormRange = new[] { new Vector2(0f, 0.1f), new Vector2(0.2f, 0.45f), new Vector2(0.5f, 0.75f), new Vector2(0.8f, 1f) };
            intro.clouds = BuildIntroClouds(root, new Vector3(midX, gy, StreetZ));

            intro.hideDuringIntro = hide.ToArray();
            intro.showDuringIntro = shown.ToArray();
            foreach (var g in shown) g.SetActive(false);                             // only the intro shows them
            // Stage 12c: the dry ground materials behind every wet one made in this build
            var wets = new List<Material>(); var drys = new List<Material>();
            foreach (var kv in _wetToDry) if (kv.Key != null && kv.Value != null) { wets.Add(kv.Key); drys.Add(kv.Value); }
            intro.wetMaterials = wets.ToArray(); intro.dryMaterials = drys.ToArray();
            int wetRenderers = 0;
            foreach (var r in Object.FindObjectsOfType<MeshRenderer>()) foreach (var m in r.sharedMaterials) if (m != null && _wetToDry.ContainsKey(m)) { wetRenderers++; break; }
            LayoutLog(string.Format("  intro: dry street - {0} wet material(s) with their dry original, on {1} renderer(s); puddles and wet patches hidden", wets.Count, wetRenderers));

            // ---- the calm sky
            var skySh = Shader.Find("Skybox/Procedural");
            if (skySh != null)
            {
                string path = MatDir + "/CalmSky.mat";
                var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (sky == null) { sky = new Material(skySh); AssetDatabase.CreateAsset(sky, path); } else sky.shader = skySh;
                sky.SetFloat("_SunSize", 0.04f); sky.SetFloat("_AtmosphereThickness", 0.9f); sky.SetFloat("_Exposure", 1.25f);
                sky.SetColor("_SkyTint", new Color(0.5f, 0.55f, 0.65f)); sky.SetColor("_GroundColor", new Color(0.45f, 0.43f, 0.4f));
                EditorUtility.SetDirty(sky);
                intro.calmSky = sky;
            }
            var hiddenNames = new List<string>(); foreach (var g in hide) hiddenNames.Add(g.name);
            LayoutLog(string.Format("  intro: {0} views, {1} intro-only objects, hidden on the calm day: {2}; calm sky {3}, sun {4}",
                                    starts.Count, shown.Count, string.Join(", ", hiddenNames), intro.calmSky != null ? "ok" : "MISSING (Skybox/Procedural)", intro.sun != null ? "ok" : "MISSING"));
        }

        /// <summary>Build log: every renderer whose bounds come within 'radius' of 'p' - its path, size, materials and shaders.</summary>
        static void LogObjectsNear(Vector3 p, float radius, string label)
        {
            var lines = new List<string>();
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds;
                if (Vector3.Distance(b.ClosestPoint(p), p) > radius) continue;
                var path = r.name; for (var t = r.transform.parent; t != null && path.Length < 160; t = t.parent) path = t.name + "/" + path;
                var mats = new List<string>();
                foreach (var m in r.sharedMaterials)
                    if (m != null) mats.Add(m.name + " [" + (m.shader != null ? m.shader.name : "?") + (m.renderQueue >= 2900 ? ", see-through" : "") + "]");
                lines.Add(string.Format("    {0}  ({1}; {2:F2} x {3:F2} x {4:F2} m at x {5:F1}, y +{6:F2}, z {7:F1}) {8}", path, r.GetType().Name,
                                        b.size.x, b.size.y, b.size.z, b.center.x, b.center.y - _groundY, b.center.z, string.Join(", ", mats)));
            }
            lines.Sort();
            LayoutLog(string.Format("OBJECTS NEAR {0} (within {1:F1} m of x {2:F1}, z {3:F1}): {4}", label.ToUpperInvariant(), radius, p.x, p.z, lines.Count));
            foreach (var l in lines) LayoutLog(l);
        }

        /// <summary>
        /// Task 7: the entrance zone gets the three Terrace Spots, the driver, Abu Fahad and the screen fade. The fade's two
        /// materials are saved as assets so their shaders (FloodResponse/ScreenFade, TMP Distance Field Overlay) are in the build.
        /// </summary>
        static void SetupMoveUp(AssemblyPointZone zone, Transform safeRoot, Transform hz)
        {
            zone.playerSpot = safeRoot.Find("Terrace Spot (player)");
            zone.driverSpot = safeRoot.Find("Terrace Spot (driver)");
            zone.abuFahadSpot = safeRoot.Find("Terrace Spot (Abu Fahad)");
            zone.driver = Object.FindObjectOfType<DriverNPC>();
            zone.abuFahad = null;                       // Stage 10: Abu Fahad stays at the ambulance with the crew
            zone.driverNear = 2.5f;

            var fadeMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/ScreenFade.mat");
            var fadeShader = Shader.Find("FloodResponse/ScreenFade");
            if (fadeMat == null && fadeShader != null) { fadeMat = new Material(fadeShader); AssetDatabase.CreateAsset(fadeMat, MatDir + "/ScreenFade.mat"); }
            if (fadeMat != null) { fadeMat.color = Color.black; fadeMat.renderQueue = 3999; EditorUtility.SetDirty(fadeMat); }

            Material textMat = null;
            var font = WorldTextPanel.DefaultFont();
            var overlay = Shader.Find("TextMeshPro/Distance Field Overlay");
            if (font != null && font.material != null && overlay != null)
            {
                textMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/FadeText.mat");
                if (textMat == null) { textMat = new Material(font.material); AssetDatabase.CreateAsset(textMat, MatDir + "/FadeText.mat"); }
                textMat.CopyPropertiesFromMaterial(font.material);
                textMat.shader = overlay;
                textMat.renderQueue = 4001;                                          // over the black quad
                EditorUtility.SetDirty(textMat);
            }

            var fade = new GameObject("[Screen Fade]").AddComponent<ScreenFade>();
            fade.fadeMaterial = fadeMat; fade.textMaterial = textMat;
            zone.fade = fade;

            LayoutLog(string.Format("move up: terrace spots {0}/{1}/{2}, driver {3}, Abu Fahad {4}, fade material {5}, text material {6}",
                zone.playerSpot != null ? "ok" : "MISSING", zone.driverSpot != null ? "ok" : "MISSING", zone.abuFahadSpot != null ? "ok" : "MISSING",
                zone.driver != null ? "ok" : "MISSING", "stays at the ambulance",
                fadeMat != null ? "ok" : "MISSING (shader not found)", textMat != null ? "ok" : "MISSING"));
            if (zone.playerSpot != null)
                LayoutLog(string.Format("  player terrace spot at {0}, entrance zone at {1} half {2}", zone.playerSpot.position, zone.transform.position, zone.halfExtents));
        }

        /// <summary>
        /// The situation console stands at the street corner of the staging lot, where the player can look down the market
        /// street at the stalled car, the shop with the board and the drain. A few spots around the lot's north-west corner
        /// are tried; the first one with a clear line of sight to all three wins (logged).
        /// </summary>
        static Vector3 ConsoleCorner(Vector3 car, Vector3 board, Vector3 drain)
        {
            var targets = new[] { car, board, drain }; var names = new[] { "car", "board", "drain" };
            Vector3 best = default; int bestBlocked = int.MaxValue;
            // the lot: row centre _stage; its north-west corner is about 10 m west and 8 m north of it
            for (float dz = 8.5f; dz >= 5f; dz -= 0.5f)
                for (float dx = -11f; dx <= -6f; dx += 0.5f)
                {
                    float x = _stage.x + dx, z = _stage.z + dz;
                    float y = FlatGround(x, z);
                    if (float.IsNegativeInfinity(y) || Mathf.Abs(y - _stage.y) > 0.3f) continue;          // stay on the lot
                    // Stage 10d: room for the one long table (3.8 m: START / RESTART + situation console)
                    var half = new Vector3(2.0f, 0.9f, 0.9f);
                    if (Physics.CheckBox(new Vector3(x, y + 1.2f, z), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    {
                        bool solid = false;
                        foreach (var c in Physics.OverlapBox(new Vector3(x, y + 1.2f, z), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            if (!IsOurs(c.transform) && (IsBuildingHit(c) || Mathf.Max(c.bounds.size.x, c.bounds.size.z) > 3f)) { solid = true; break; }
                        if (solid) continue;
                    }
                    var eye = new Vector3(x, y + 1.65f, z + 1.0f);                                         // the player stands north of it
                    int blocked = 0; foreach (var t in targets) if (ViewBlocker(eye, t) != null) blocked++;
                    if (blocked < bestBlocked) { bestBlocked = blocked; best = new Vector3(x, y, z); }
                    if (blocked == 0) goto found;
                }
            found:
            if (bestBlocked == int.MaxValue) best = G(_stage.x - 3.8f, _stage.z);
            var sb = new System.Text.StringBuilder();
            var e = new Vector3(best.x, best.y + 1.65f, best.z + 1.0f);
            for (int i = 0; i < targets.Length; i++)
            {
                var blk = ViewBlocker(e, targets[i]);
                sb.Append(string.Format("  {0} {1:F0} m {2}", names[i], Vector3.Distance(e, targets[i]), blk == null ? "clear" : "BLOCKED by " + blk.name));
            }
            LayoutLog(string.Format("situation console at the lot corner: x {0:F1}, z {1:F1}; view:{2}", best.x, best.z, sb));
            return G(best.x, best.z);
        }

        /// <summary>A post with a big orange button and a sign: completes one task during its phase (test version).</summary>
        static void PlaceholderPost(Transform parent, string name, Vector3 pos, Vector3 faceDir, string text, MissionPhase phase, ObjectiveId objective, string doneMsg)
        {
            var root = new GameObject(name).transform; root.SetParent(parent); root.position = pos;
            root.rotation = Quaternion.LookRotation(-faceDir);                         // readable from the faceDir side
            Box("Post", root, new Vector3(0f, 0.55f, 0.05f), new Vector3(0.08f, 1.1f, 0.08f), _metal);
            var btn = Box("Button", root, new Vector3(0f, 1.15f, 0f), new Vector3(0.4f, 0.3f, 0.12f), _orange);
            var label = WorldTextPanel.Create("Label", root, new Vector3(0f, 1.75f, 0f), Quaternion.identity, 1.5f, 0.5f, 40, new Color(0.08f, 0.1f, 0.14f, 1f));
            label.text.alignment = TextAlignmentOptions.Center; label.text.color = new Color(1f, 0.85f, 0.3f);
            var task = btn.AddComponent<PlaceholderTask>();
            task.phase = phase; task.objective = objective; task.doneMessage = doneMsg; task.label = label; task.labelText = text;
            label.SetText(text + "\n(test version)");
            MakeInteractable(btn);
            var t = root.gameObject.AddComponent<ObjectiveTarget>(); t.phase = phase; t.markerHeight = 2.3f; t.pointAt = btn.transform;
            LayoutLog(string.Format("placeholder '{0}' at x {1:F1}, z {2:F1}", text, pos.x, pos.z));
        }

        /// <summary>
        /// The SANAD radio: a small panel with 4 question buttons and TYPE. SanadRadio shows it in the lower right of the view
        /// (desktop, R) or on the left wrist (VR, Y on the left controller), and hides it again.
        /// Stage 13i (desktop playtest: narrow and tall, it covered the view; the orange TYPE button showed no label): wide
        /// and short - the display on top, a key hint line, then one row of five small blue buttons, all labelled.
        /// </summary>
        static void BuildSanadRadio(Systems s)
        {
            // Stage 13j (playtest: the answer text too small, the hint over its last line, labels 3 and 4 smaller than the
            // others): a taller answer area with bigger text that is clipped at its own edge, the hint fully below it with a
            // gap, short labels all at one fixed size. Overall 1.08 x 0.78 m before SanadRadio scales it.
            var ctrl = new GameObject("SANAD Radio").transform; ctrl.SetParent(s.Root.transform, false);
            var radio = new GameObject("Radio (shown on R / Y)").transform; radio.SetParent(ctrl, false);
            Box("Radio case", radio, new Vector3(0f, 0f, 0.03f), new Vector3(1.08f, 0.78f, 0.03f), _trim, collider: false);
            // answer area: y 0.11 .. 0.36
            var display = WorldTextPanel.Create("Display", radio, new Vector3(0f, 0.11f, 0f), Quaternion.identity, 1.02f, 0.5f, 21, new Color(0.05f, 0.08f, 0.12f, 1f));
            display.text.fontSizeMin = 17f;
            display.text.overflowMode = TextOverflowModes.Ellipsis;                 // never runs past its own bottom edge
            // key hint: y -0.235 .. -0.155 (a 0.015 m gap under the answer area). Stage 13k (playtest: the strip was empty - its
            // text was a little taller than the 0.05 m strip and the clipping hid the whole line): taller, one fixed size, no clipping
            var hint = WorldTextPanel.Create("Key hint", radio, new Vector3(0f, -0.195f, 0f), Quaternion.identity, 1.02f, 0.08f, 14, new Color(0.02f, 0.03f, 0.05f, 1f));
            hint.text.alignment = TextAlignmentOptions.Center; hint.text.color = new Color(1f, 0.85f, 0.45f);
            hint.text.enableAutoSizing = false; hint.text.fontSize = 14f; hint.text.enableWordWrapping = false;
            hint.text.overflowMode = TextOverflowModes.Overflow;
            var hrt = hint.text.rectTransform; hrt.offsetMin = new Vector2(6f, 0f); hrt.offsetMax = new Vector2(-6f, 0f);
            hint.SetText("T: type a question, Enter: send, Esc: cancel, R: close");
            // one row of buttons: y -0.37 .. -0.27
            var labels = new[] { "1 NEXT", "2 BAG", "3 POWER", "4 DRIVER", "T TYPE" };
            const float bw = 0.19f, bh = 0.1f, bd = 0.05f, gap = 0.205f;                // width, height on the panel, depth
            const float labelSize = 14f;                                                 // one fixed size for all five
            var buttons = new ConsoleButton[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                // Stage 13k: TYPE (your own question) orange like in Abu Fahad's panel; the four ready questions blue
                buttons[i] = Button(radio, labels[i], new Vector3((i - 2) * gap, -0.32f, -0.03f), i == 4 ? _orange : _accent, bw);
                var bt = buttons[i].transform;
                bt.localRotation = Quaternion.Euler(-90f, 0f, 0f);                     // top face (with the label) towards the viewer
                bt.localScale = new Vector3(bw, bd, bh);                               // smaller than the console buttons
                var lbl = bt.Find("Label");                                            // keep the label unstretched and inside the face
                if (lbl != null)
                {
                    lbl.localScale = new Vector3(1f / bw / 400f, 1f / bh / 400f, 1f / bd / 400f);
                    var rt = lbl.GetComponent<RectTransform>(); if (rt != null) rt.sizeDelta = new Vector2(bw * 400f, bh * 0.85f * 400f);
                    var wtp = lbl.GetComponent<WorldTextPanel>();
                    if (wtp != null && wtp.text != null)
                    {
                        wtp.text.enableAutoSizing = false; wtp.text.fontSize = labelSize; wtp.text.enableWordWrapping = false;
                        wtp.text.overflowMode = TextOverflowModes.Overflow;
                    }
                }
            }
            var r = ctrl.gameObject.AddComponent<SanadRadio>();
            r.radioRoot = radio; r.display = display; r.hint = hint;
            r.presetButtons = new[] { buttons[0], buttons[1], buttons[2], buttons[3] };
            r.typeButton = buttons[4];
            display.SetText("SANAD RADIO");
            LayoutLog("  SANAD radio (Stage 13k): 1.08 x 0.78 m panel, answer area 1.02 x 0.50 m (text 21, at least 17), hint strip 0.08 m below it (size 14), one row of 5 buttons (" + string.Join(", ", labels) + "; TYPE orange), labels all size " + labelSize);
        }

        // ================================================================== facade measuring
        static readonly System.Text.StringBuilder _layoutLog = new System.Text.StringBuilder();
        static void LayoutLog(string line) { _layoutLog.AppendLine(line); Debug.Log("[Flood Response] layout: " + line); }

        /// <summary>Measured street front of a real city building. side = -1: south row (faces +z), +1: north row (faces -z).</summary>
        class Facade
        {
            public Transform building;
            public Bounds bounds;
            public int side;
            public float s0, s1;    // x range used along the facade (west, east)
            public float front;     // frontmost wall surface (z) at ~1.2 m height across the span
            public float back;      // deepest wall surface (z) across the span (recessed doors, shop windows)
            public int samples;
            public float Out => -side;                                   // +1 = the street is towards +z
            public float Z(float d) => front + Out * d;                  // z of a point d metres in front of the wall
            public float Yaw => side < 0 ? 0f : 180f;                    // for objects built facing +z (board, barrier, pile)
            public Quaternion ReadRot => Quaternion.Euler(0f, side < 0 ? 180f : 0f, 0f);   // text readable from the street
        }

        /// <summary>A run along the facade (x range) of an awning, stair or other part of a building.</summary>
        struct Span
        {
            public float x0, x1, y0, y1, zOut;
            public float W => x1 - x0;
            public float C => (x0 + x1) / 2f;
        }

        static bool IsBuildingHit(Collider c)
        {
            if (c == null || c.isTrigger || IsOurs(c.transform)) return false;
            if (c.name.StartsWith("Building Collider")) return true;
            for (var t = c.transform; t != null; t = t.parent) if (t.name == "Urban Buildings (street)") return true;
            return IsBuildingPart(c.transform);
        }

        /// <summary>z of the first building surface hit by a ray from the road centre towards the given side, 1.2 m above the road.</summary>
        static bool WallHit(float x, int side, out float z)
        {
            z = 0f;
            var origin = new Vector3(x, G(x, StreetZ + side * 2f).y + 1.2f, StreetZ);
            var hits = Physics.RaycastAll(origin, new Vector3(0f, 0f, side), 22f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits) if (IsBuildingHit(h.collider)) { z = h.point.z; return true; }
            return false;
        }

        /// <summary>The buildings that face the mission street on one side (Urban buildings, or the CITY ones if the pack is missing).</summary>
        static List<(Transform t, Bounds b)> StreetBuildings(int side)
        {
            var cands = new List<(Transform t, Bounds b)>();
            var urban = GameObject.Find("Urban Buildings (street)");
            if (urban != null)
                foreach (Transform c in urban.transform) if (c.gameObject.activeInHierarchy) cands.Add((c, ArtLibrary.RendererBounds(c.gameObject)));
            if (cands.Count == 0)
                foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (root.name.StartsWith("[")) continue;
                    foreach (var t in root.GetComponentsInChildren<Transform>())
                    {
                        if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                        string src = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject));
                        if (src.Contains("/Prefabs/Buildings/")) cands.Add((t, ArtLibrary.RendererBounds(t.gameObject)));
                    }
                }
            if (side < 0) cands.RemoveAll(c => c.b.center.z >= StreetZ || c.b.max.z < StreetZ - 18f);
            else cands.RemoveAll(c => c.b.center.z <= StreetZ || c.b.min.z > StreetZ + 18f);
            return cands;
        }

        /// <summary>Every building along the mission street, both sides, west to east: name, x range, street face, colliders.</summary>
        static void LogStreetBuildings()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var list = StreetBuildings(side);
                list.Sort((a, b) => a.b.min.x.CompareTo(b.b.min.x));
                LayoutLog((side < 0 ? "SOUTH" : "NORTH") + " side buildings (west to east):");
                foreach (var (t, b) in list)
                {
                    if (b.max.x < -325f || b.min.x > -210f) continue;
                    int cols = 0; foreach (var c in t.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger) cols++;
                    LayoutLog(string.Format("  {0,-28} x {1,7:F1}..{2,7:F1}  width {3,4:F1}  street face z {4,6:F1}  colliders {5}",
                                            t.name, b.min.x, b.max.x, b.size.x, side < 0 ? b.max.z : b.min.z, cols));
                }
            }
        }

        /// <summary>The building of the preferred prefab nearest to targetX on that side; otherwise the nearest wide enough one.</summary>
        static Transform PickBuilding(int side, float targetX, string prefer, float minWidth)
        {
            var cands = StreetBuildings(side);
            Transform best = null; float bestD = float.MaxValue;
            foreach (var (t, b) in cands)
            {
                float d = Mathf.Abs(b.center.x - targetX);
                if (t.name.Contains(prefer) && d < 30f && d < bestD) { bestD = d; best = t; }
            }
            if (best == null)
                foreach (var (t, b) in cands)
                {
                    float d = Mathf.Abs(b.center.x - targetX);
                    if (b.size.x >= minWidth && d < 30f && d < bestD) { bestD = d; best = t; }
                }
            if (best != null)
            {
                var bb = ArtLibrary.RendererBounds(best.gameObject);
                LayoutLog(string.Format("{0} side pick: {1}  x {2:F1}..{3:F1}  (wanted {4} near x {5:F1})", side < 0 ? "south" : "north", best.name, bb.min.x, bb.max.x, prefer, targetX));
            }
            else LayoutLog(string.Format("WARNING: no {0} side building near x {1:F1}", side < 0 ? "south" : "north", targetX));
            return best;
        }

        static List<float> SampleWall(Facade f)
        {
            var zs = new List<float>();
            for (float x = f.s0; x <= f.s1 + 0.01f; x += 0.25f) if (WallHit(x, f.side, out float z)) zs.Add(z);
            return zs;
        }

        /// <summary>
        /// Measures the building's real wall line with horizontal raycasts every 0.25 m (bounds are useless here: awnings and
        /// stoops stick out). The Urban buildings may have no usable colliders; then a box collider is fitted to the
        /// building's wall meshes (players can no longer walk into it) and the wall is measured again.
        /// </summary>
        static Facade MeasureFacade(Transform building, int side)
        {
            Physics.SyncTransforms();
            var f = new Facade { building = building, side = side, bounds = ArtLibrary.RendererBounds(building.gameObject) };
            f.s0 = f.bounds.min.x + 0.3f; f.s1 = f.bounds.max.x - 0.3f;
            var zs = SampleWall(f);
            Bounds wall = default; bool haveWall = false;
            if (zs.Count < 5)
            {
                haveWall = AddBuildingCollider(f, out wall);
                LayoutLog(string.Format("  {0}: only {1} wall hits; {2}", building.name, zs.Count,
                                        haveWall ? "added a box collider fitted to its wall meshes (x " + wall.min.x.ToString("F1") + ".." + wall.max.x.ToString("F1") + ", z " + wall.min.z.ToString("F1") + ".." + wall.max.z.ToString("F1") + ")" : "no wall meshes found"));
                Physics.SyncTransforms();
                zs = SampleWall(f);
            }
            f.samples = zs.Count;
            if (zs.Count >= 5)
            {
                zs.Sort();
                float median = zs[zs.Count / 2], outMax = float.NegativeInfinity, outMin = float.PositiveInfinity;
                foreach (var z in zs)
                {
                    float d = (z - median) * f.Out;               // + = towards the street
                    if (d > 1.5f || d < -3f) continue;
                    outMax = Mathf.Max(outMax, d); outMin = Mathf.Min(outMin, d);
                }
                f.front = median + f.Out * outMax; f.back = median + f.Out * outMin;
            }
            else
            {
                f.front = haveWall ? (side < 0 ? wall.max.z : wall.min.z) : (side < 0 ? f.bounds.max.z : f.bounds.min.z);
                f.back = f.front - f.Out * 0.3f;
                LayoutLog("  WARNING: still only " + zs.Count + " wall hits; using the " + (haveWall ? "wall meshes" : "building bounds") + " as the front line");
            }
            LayoutLog(string.Format("  {0} wall: span x {1:F2}..{2:F2}, {3} wall hits, frontmost z {4:F2}, deepest z {5:F2}", building.name, f.s0, f.s1, f.samples, f.front, f.back));
            return f;
        }

        /// <summary>Box collider (a separate scene object, so it never changes the building prefab) around the wall sub-meshes.</summary>
        static bool AddBuildingCollider(Facade f, out Bounds wall)
        {
            wall = default; bool any = false;
            foreach (var mf in f.building.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
                if (r == null || mesh == null || !r.gameObject.activeInHierarchy) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.ToLowerInvariant().Contains("wall")) continue;
                    var sb = mesh.GetSubMesh(i).bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        var p = mf.transform.TransformPoint(new Vector3((c & 1) != 0 ? sb.max.x : sb.min.x, (c & 2) != 0 ? sb.max.y : sb.min.y, (c & 4) != 0 ? sb.max.z : sb.min.z));
                        if (!any) { wall = new Bounds(p, Vector3.zero); any = true; } else wall.Encapsulate(p);
                    }
                }
            }
            if (!any) return false;
            var go = new GameObject("Building Collider (" + f.building.name + ")");
            go.transform.position = wall.center;
            go.AddComponent<BoxCollider>().size = wall.size;
            go.isStatic = true;
            return true;
        }

        /// <summary>
        /// Street door of a building, measured on the review shots (the mesh has nothing that marks a door): position as a
        /// fraction of the building width, from the left end as seen from the street.
        /// </summary>
        static readonly Dictionary<string, float> DoorFromLeft = new Dictionary<string, float> { { "UB_04", 0.26f }, { "UB_03", 0.51f } };

        /// <summary>Buildings with two street doors (measured on the shots, fraction of the width from the left as seen from the street).</summary>
        static readonly Dictionary<string, Vector2> TwoDoors = new Dictionary<string, Vector2> { { "UB_03", new Vector2(0.27f, 0.73f) }, { "UB_04", new Vector2(0.26f, 0.74f) } };

        /// <summary>World x of the two doors (west first).</summary>
        static Vector2 DoorPair(Facade f)
        {
            var fr = new Vector2(0.27f, 0.73f);
            foreach (var kv in TwoDoors) if (f.building.name.Contains(kv.Key)) { fr = kv.Value; break; }
            float w = f.bounds.size.x;
            float a = f.side < 0 ? f.bounds.max.x - fr.x * w : f.bounds.min.x + fr.x * w;
            float b = f.side < 0 ? f.bounds.max.x - fr.y * w : f.bounds.min.x + fr.y * w;
            return new Vector2(Mathf.Min(a, b), Mathf.Max(a, b));
        }

        static float DoorX(Facade f)
        {
            float frac = 0.5f;
            foreach (var kv in DoorFromLeft) if (f.building.name.Contains(kv.Key)) { frac = kv.Value; break; }
            float w = f.bounds.size.x;
            return f.side < 0 ? f.bounds.max.x - frac * w : f.bounds.min.x + frac * w;   // south row: the viewer's left is east
        }

        /// <summary>z where the pavement on that side starts (the kerb step up from the road), at x.</summary>
        static float KerbZ(float x, int side)
        {
            float road = G(x, StreetZ).y;
            for (float d = 2f; d <= 12f; d += 0.1f) if (G(x, StreetZ + side * d).y > road + 0.06f) return StreetZ + side * d;
            return StreetZ + side * 5.6f;
        }

        /// <summary>Stoops, stairs and ladders of the building (their bounds); 'low' keeps only those reaching the sidewalk.</summary>
        static List<Span> StairParts(Transform building, float groundY, bool low)
        {
            var list = new List<Span>();
            foreach (var t in building.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("stair") || n.Contains("ladder")) || t.GetComponentInChildren<Renderer>() == null) continue;
                var b = ArtLibrary.RendererBounds(t.gameObject);
                if (low && b.min.y > groundY + 0.6f) continue;
                list.Add(new Span { x0 = b.min.x, x1 = b.max.x, y0 = b.min.y, y1 = b.max.y, zOut = b.center.z });
            }
            return list;
        }

        static Transform Marker(Transform parent, string name, Vector3 pos, Facade f)
        {
            var t = new GameObject(name).transform; t.SetParent(parent); t.position = pos;
            t.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, f.Out));   // forward = out of the wall, towards the street
            return t;
        }

        /// <summary>Large sign, readable from across the street (about 9 cm letters at the default size).</summary>
        static WorldTextPanel BigSign(Transform parent, string name, Vector3 pos, Quaternion rot, string text, float w, float h, int px = 110)
        {
            var p = WorldTextPanel.Create(name, parent, pos, rot, w, h, px, new Color(0.08f, 0.1f, 0.14f, 0.92f));
            p.text.alignment = TextAlignmentOptions.Center; p.text.color = new Color(1f, 0.85f, 0.3f); p.text.fontStyle = FontStyles.Bold;
            p.SetText(text);
            return p;
        }

        // ================================================================== Abu Fahad's shop
        class ShopLayout { public Facade f; public float doorX, boardX, groundY; }

        /// <summary>
        /// The shop is the real building: its own shop front and awnings stay. Its ground-floor name boards are switched off
        /// (the neon boards higher up stay on) and our shop sign goes on the wall above the awnings. The distribution board
        /// is a small box on the wall at the end away from the door, with its instruction panel beside it.
        /// </summary>
        static ShopLayout BuildShop(Transform root, Transform building)
        {
            if (building == null) { LayoutLog("WARNING: shop: no south-side building found"); return null; }
            LayoutLog("SHOP (Abu Fahad):");
            var f = MeasureFacade(building, -1);
            var L = new ShopLayout { f = f };
            float midX = (f.s0 + f.s1) / 2f;
            L.groundY = G(midX, f.Z(0.8f)).y;

            // the ground-floor name boards would compete with our shop sign; the neon boards higher up stay on
            foreach (var t in building.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("NB_") || !t.gameObject.activeSelf || t.GetComponentInChildren<Renderer>() == null) continue;
                var nb = ArtLibrary.RendererBounds(t.gameObject);
                bool low = nb.max.y < L.groundY + 6f;                    // entirely on the ground floor
                if (low) t.gameObject.SetActive(false);
                LayoutLog(string.Format("  name board {0}: {1:F2}..{2:F2} m above the street, {3}", t.name, nb.min.y - L.groundY, nb.max.y - L.groundY, low ? "switched off (ground floor)" : "stays on"));
            }
            L.doorX = Mathf.Clamp(DoorX(f), f.s0 + 0.6f, f.s1 - 0.6f);

            Marker(root, "Shop Facade Marker", new Vector3(midX, L.groundY, f.front), f);
            Marker(root, "Shop Door Marker", new Vector3(L.doorX, L.groundY, f.front), f);

            // shop sign on the band above the awnings (measured on the shots), a little forward so the AC units do not poke through
            float signY = L.groundY + 4.65f;
            float signX = Mathf.Clamp(L.doorX, f.s0 + 1.95f, f.s1 - 1.95f);
            BigSign(root, "Shop sign", new Vector3(signX, signY, f.Z(0.55f)), f.ReadRot, "ABU FAHAD  -  GENERAL STORE", 3.8f, 0.55f);

            // distribution board: a small box flat on the wall pier between the shop's two doors (measured on the shots: the
            // shop front is symmetric, doors at 26 % and 74 %), instruction panel on its west side (towards the street corner)
            float bx = L.boardX = midX;
            float by = G(bx, f.Z(0.6f)).y;
            float panelSide = -1f * (f.side < 0 ? 1f : -1f);                    // local x of "west"
            Section("distribution board", () => WallMountBoard(BuildDistributionBoard(root, new Vector3(bx, by, f.Z(0.22f)), f.Yaw), panelSide));
            LayoutLog(string.Format("  shop door x {0:F2}, board x {1:F2}, street y {2:F2}", L.doorX, L.boardX, L.groundY));
            return L;
        }

        /// <summary>
        /// The live board, visibly and audibly dangerous until the power is isolated (ElectricHazard): bursts of bright
        /// sparks from the top of the board out towards the street, electric flickers on the water in front of it and a
        /// flickering blue-white light that lights up the shop front (this is what catches the eye from the situation
        /// console), a red LIVE lamp, and the shop lit: warm lights at both doors and the lit shop sign.
        /// </summary>
        static void BuildElectricHazard(Transform shopRoot, ShopLayout shop, Transform water)
        {
            var board = shopRoot.Find("Distribution Board"); if (board == null) { LayoutLog("WARNING: electric hazard: no board"); return; }
            var panel = board.GetComponent<PowerIsolationPanel>();
            var f = shop.f;
            var add = SparkMaterial();

            var root = new GameObject("Electric Hazard (live board)").transform; root.SetParent(shopRoot);
            root.position = board.TransformPoint(new Vector3(0.45f, 1.66f, 0.06f));      // top right corner of the board, street side
            root.rotation = board.rotation;
            var hz = root.gameObject.AddComponent<ElectricHazard>();
            hz.panel = panel;

            // sparks: shot out towards the street and up, falling back down (bursts are emitted by ElectricHazard)
            var sp = root.gameObject.AddComponent<ParticleSystem>();
            // small, fast, short-lived sparks (thin bright streaks)
            var main = sp.main; main.playOnAwake = true; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f); main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.7f), new Color(0.7f, 0.85f, 1f));
            main.gravityModifier = 1.2f; main.maxParticles = 400; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            var em = sp.emission; em.rateOverTime = 6f;                                    // a few constant sparks between the bursts
            var sh = sp.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.05f;
            sh.rotation = new Vector3(-35f, 0f, 0f);                                       // out of the board (+z) and up
            var sr = root.GetComponent<ParticleSystemRenderer>(); sr.sharedMaterial = add;
            sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 3f; sr.velocityScale = 0.03f;
            hz.sparks = sp;

            // small, fast-flickering electric-blue light right at the sparks (short flashes, not a steady lamp)
            var lg = new GameObject("Flicker light"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.45f, 0.65f, 1f);
            l.range = 3.2f; l.intensity = 1.8f; l.shadows = LightShadows.None;
            hz.flickerLight = l; hz.flickerIntensity = 1.8f;

            // short blue electric flickers on the water along the shop front (they rise with the water); the rate is set by
            // ElectricHazard from the danger level, bursts come with the sparks
            // Stage 10h: the pavement in front of the shop is dry at the start, so the flickers are on the street water just
            // past the kerb in front of the shop (they rise with it)
            float flickerZ = KerbZ((f.s0 + f.s1) / 2f, -1) + 1.2f;
            var wa = new GameObject("Water flickers");
            wa.transform.position = new Vector3((f.s0 + f.s1) / 2f, water.position.y + 0.03f, flickerZ);
            wa.transform.SetParent(water, true);
            // Stage 12a-2 (playtest: "blue glowing dots on the water"): thin jagged electric arcs lying flat on the water,
            // each lit for only 0.04-0.1 s at a random size and angle (not round glows), plus a few tiny sparks jumping up
            var ap = wa.AddComponent<ParticleSystem>();
            var am = ap.main; am.playOnAwake = true; am.loop = true; am.startLifetime = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            am.startSpeed = 0f; am.startSize3D = true;
            am.startSizeX = new ParticleSystem.MinMaxCurve(0.18f, 0.5f); am.startSizeY = new ParticleSystem.MinMaxCurve(0.07f, 0.16f); am.startSizeZ = 1f;
            am.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.75f, 1f, 1f), new Color(0.9f, 0.95f, 1f, 1f));
            am.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            am.maxParticles = 80; am.simulationSpace = ParticleSystemSimulationSpace.World; am.scalingMode = ParticleSystemScalingMode.Local;
            var aem = ap.emission; aem.rateOverTime = 10f;
            var ash = ap.shape; ash.shapeType = ParticleSystemShapeType.Box; ash.scale = new Vector3(Mathf.Max(3f, f.s1 - f.s0 - 1f), 0.02f, 2.2f);
            wa.transform.localScale = new Vector3(1f / water.lossyScale.x, 1f, 1f / water.lossyScale.z);
            wa.transform.rotation = Quaternion.identity;
            var apr = wa.GetComponent<ParticleSystemRenderer>();
            apr.sharedMaterial = ElectricArcMaterial(); apr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            hz.waterArcs = ap;
            // tiny white-blue sparks jumping off the water where the arcs flash
            var ws = new GameObject("Water spark bits"); ws.transform.SetParent(wa.transform, false);
            var wsp = ws.AddComponent<ParticleSystem>();
            var wm = wsp.main; wm.playOnAwake = true; wm.loop = true; wm.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2f); wm.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f);
            wm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.85f, 1f), Color.white);
            wm.gravityModifier = 1.5f; wm.maxParticles = 120; wm.simulationSpace = ParticleSystemSimulationSpace.World; wm.scalingMode = ParticleSystemScalingMode.Local;
            var wem = wsp.emission; wem.rateOverTime = 8f;
            var wsh = wsp.shape; wsh.shapeType = ParticleSystemShapeType.Box; wsh.randomDirectionAmount = 0.5f;
            wsh.rotation = new Vector3(-90f, 0f, 0f);                                     // the box emits along its z: turned to go up
            wsh.scale = new Vector3(ash.scale.x, 2.2f, 0.02f);
            var wsr = ws.GetComponent<ParticleSystemRenderer>(); wsr.sharedMaterial = add;
            wsr.renderMode = ParticleSystemRenderMode.Stretch; wsr.lengthScale = 2.5f; wsr.velocityScale = 0.04f;
            hz.waterSparks = wsp;

            // lamp on the board: red LIVE / green SAFE; the label above the board changes with it
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere); lamp.name = "Live lamp"; lamp.transform.SetParent(board, false);
            lamp.transform.localPosition = new Vector3(-0.44f, 1.62f, 0f); lamp.transform.localScale = Vector3.one * 0.08f;
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            hz.lampLive = Emissive("LampLive.mat", new Color(1f, 0.12f, 0.08f), 3f);
            hz.lampSafe = Emissive("LampSafe.mat", new Color(0.15f, 0.95f, 0.3f), 2.2f);
            hz.lamp = lamp.GetComponent<Renderer>(); hz.lamp.sharedMaterial = hz.lampLive;
            var label = board.Find("Label"); if (label != null) hz.boardLabel = label.GetComponent<WorldTextPanel>();

            // the shop is lit while the power is on: warm lights at both doors, lit sign
            var lights = new List<Light>();
            var doors = DoorPair(f);
            foreach (float dx in new[] { doors.x, doors.y })
            {
                var sl = new GameObject("Shop light"); sl.transform.SetParent(shopRoot);
                sl.transform.position = new Vector3(dx, shop.groundY + 2.3f, f.Z(0.35f));
                var li = sl.AddComponent<Light>(); li.type = LightType.Point; li.color = new Color(1f, 0.8f, 0.55f);
                li.range = 4.5f; li.intensity = 1.5f; li.shadows = LightShadows.None;
                lights.Add(li);
            }
            hz.shopLights = lights.ToArray();
            var sign = shopRoot.Find("Shop sign"); if (sign != null) hz.shopSign = sign.GetComponent<WorldTextPanel>();
            LayoutLog(string.Format("  electric hazard: sparks at x {0:F2}, {1:F2} m above the pavement; water flickers z {2:F1}; shop lights at x {3:F2} and {4:F2}",
                                    root.position.x, root.position.y - shop.groundY, flickerZ, doors.x, doors.y));
        }

        /// <summary>Additive glow material for sparks and electric flickers (built-in particle texture).</summary>
        static Material SparkMaterial()
        {
            string path = MatDir + "/Sparks.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (m == null) { m = new Material(sh != null ? sh : Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, path); }
            var tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.8f, 0.85f, 1f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Stage 12a-2: additive material with a generated jagged electric arc (a bright zigzag line with a soft glow and
        /// two short side branches, fading at both ends), for the short arcs flashing on the live water.
        /// </summary>
        static Material ElectricArcMaterial()
        {
            string texPath = MatDir + "/ElectricArc.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int W = 128, H = 48;
                var rnd = new System.Random(12);
                var pts = new List<Vector2>();
                float y = H / 2f;
                for (int i = 0; i <= 12; i++)
                {
                    pts.Add(new Vector2(6f + i * (W - 12f) / 12f, y));
                    y = Mathf.Clamp(y + (float)(rnd.NextDouble() * 2.0 - 1.0) * 9f, H * 0.25f, H * 0.75f);
                }
                var segs = new List<Vector4>();
                for (int i = 0; i < pts.Count - 1; i++) segs.Add(new Vector4(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y));
                foreach (int bi in new[] { 4, 8 })                                    // two short branches
                {
                    var a = pts[bi]; var b = a + new Vector2(10f, (bi == 4 ? -1f : 1f) * 12f); var c = b + new Vector2(8f, (bi == 4 ? -1f : 1f) * 4f);
                    segs.Add(new Vector4(a.x, a.y, b.x, b.y)); segs.Add(new Vector4(b.x, b.y, c.x, c.y));
                }
                var px = new Color[W * H];
                for (int py = 0; py < H; py++)
                    for (int pxx = 0; pxx < W; pxx++)
                    {
                        var p = new Vector2(pxx + 0.5f, py + 0.5f);
                        float d = float.MaxValue;
                        foreach (var s in segs)
                        {
                            var a = new Vector2(s.x, s.y); var ab = new Vector2(s.z, s.w) - a;
                            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                            d = Mathf.Min(d, (p - (a + ab * t)).magnitude);
                        }
                        float core = Mathf.Clamp01(1.6f - d * 0.9f), glow = Mathf.Exp(-d * 0.35f) * 0.45f;
                        float ends = Mathf.SmoothStep(0f, 1f, Mathf.Min(pxx, W - 1 - pxx) / 14f);
                        float v = Mathf.Clamp01(core + glow) * ends;
                        px[py * W + pxx] = new Color(v, v, v, v);
                    }
                tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "Electric arc", wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels(px); tex.Apply(true);
                AssetDatabase.CreateAsset(tex, texPath);
            }
            string path = MatDir + "/ElectricArc.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (m == null) { m = new Material(sh != null ? sh : Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, path); }
            m.mainTexture = tex;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.75f, 0.85f, 1f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Particle colour over lifetime: fades in quickly, then out (no popping).</summary>
        static ParticleSystem.MinMaxGradient FadeInOut()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>
        /// Soft round alpha-blended particle material (built-in soft particle texture), so particles read as mist or
        /// water drops, never as hard squares. One material per tint (e.g. white mist, muddy water, sand).
        /// </summary>
        static Material SoftParticleMaterial(string file, Color tint)
        {
            string path = MatDir + "/" + file;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            var tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Turns the free-standing board cabinet into a small box mounted flat on the wall (about 1.1 x 0.8 m, 0.9 to 1.7 m
        /// above the pavement, no legs or roof), with the breakers closer together and a smaller instruction panel beside it.
        /// side: local x direction of the panel (-1 or +1).
        /// </summary>
        static void WallMountBoard(PowerIsolationPanel panel, float side)
        {
            var b = panel.transform;
            foreach (var n in new[] { "Cabinet roof", "Cabinet leg L", "Cabinet leg R", "Label" })
            {
                var c = b.Find(n); if (c != null) Object.DestroyImmediate(c.gameObject);
            }
            var cab = b.Find("Cabinet");
            if (cab != null) { cab.localPosition = new Vector3(0f, 1.3f, -0.12f); cab.localScale = new Vector3(1.1f, 0.82f, 0.2f); }
            var ids = new[] { 'A', 'B', 'C' };
            for (int i = 0; i < ids.Length; i++)
            {
                float x = (i - 1) * 0.36f;
                var holder = b.Find("Breaker " + ids[i]); if (holder != null) holder.localPosition = new Vector3(x, 1.25f, 0.02f);
                var lab = b.Find("Breaker label " + ids[i]); if (lab != null) lab.localPosition = new Vector3(x, 1.0f, 0.08f);
            }
            Sign(b, "Label", new Vector3(0f, 1.86f, -0.19f), Quaternion.Euler(0, 180, 0), "DANGER  -  LIVE BOARD", 1.1f, 0.18f);
            if (panel.display != null) Object.DestroyImmediate(panel.display.gameObject);
            panel.display = WorldTextPanel.Create("Display", b, new Vector3(side * 1.0f, 1.32f, -0.19f), Quaternion.Euler(0, 180, 0),
                                                  0.8f, 0.88f, 18, new Color(0.25f, 0.05f, 0.02f, 0.95f));
            var target = b.GetComponent<ObjectiveTarget>(); if (target != null) target.markerHeight = 2.2f;
            LayoutLog("  distribution board: wall box 1.10 x 0.82 m, 0.89..1.71 m above the pavement, instruction panel (0.8 m wide) beside it");
        }

        // ================================================================== safe building (pharmacy) with terrace and sandbag barrier
        class SafeLayout
        {
            public Facade f; public float entranceX, groundY, terraceH; public Vector3 terraceCentre; public Vector2 terraceSize;
            public Vector3 entranceZoneCentre, entranceZoneHalf;
        }

        /// <summary>
        /// The safe building is the real Urban building with the PHARMACY board (the other copies of it have theirs switched
        /// off; this one also gets a glowing red crescent with a light). Its own fire escape is decorative and ends in a
        /// ladder, so a first-floor terrace is hung on the wall right beside the fire escape's first landing (same height:
        /// one continuous balcony), on steel brackets so nothing stands in front of the doors. There is no outside stair:
        /// at the end of the mission the screen fades and everyone is placed on the terrace (Terrace Spot markers).
        /// Both doorways start open, with 2 marked bag slots each; the bag pile stands on the empty lot beside the pharmacy.
        /// </summary>
        static SafeLayout BuildSafeBuilding(Transform root, Transform building)
        {
            if (building == null) { LayoutLog("WARNING: safe building: no " + (_pharmSide < 0 ? "south" : "north") + "-side building found"); return null; }
            LayoutLog("SAFE BUILDING (pharmacy, " + (_pharmSide < 0 ? "south" : "north") + " side):");
            var f = MeasureFacade(building, _pharmSide);
            var L = new SafeLayout { f = f };
            float midX = (f.s0 + f.s1) / 2f;
            float gy = L.groundY = G(midX, f.Z(0.8f)).y;

            // the fire escape: stair/ladder parts that stay above the shop front; its first landing gives the first-floor height
            bool hasEscape = false; float escX0 = float.PositiveInfinity, escX1 = float.NegativeInfinity, landing = float.PositiveInfinity;
            foreach (var sp in StairParts(building, gy, false))
            {
                LayoutLog(string.Format("  stair/ladder part x {0:F2}..{1:F2}  y above street {2:F2}..{3:F2}", sp.x0, sp.x1, sp.y0 - gy, sp.y1 - gy));
                if (sp.y0 < gy + 2f) continue;
                hasEscape = true; escX0 = Mathf.Min(escX0, sp.x0); escX1 = Mathf.Max(escX1, sp.x1);
                float rel = sp.y0 - gy; if (rel > 4.5f && rel < 7f) landing = Mathf.Min(landing, rel);
            }

            float entX = L.entranceX = Mathf.Clamp(DoorX(f), f.s0 + 1.0f, f.s1 - 1.0f);
            float H = float.IsPositiveInfinity(landing) ? 4.6f : Mathf.Clamp(landing + 0.25f, 3.0f, 6.0f);
            float depth = 2.4f;
            const float width = 4.5f;
            float t0, t1; int dir;   // dir: +1 = terrace east of the fire escape, -1 = west of it, 0 = no fire escape
            if (hasEscape && escX1 > f.bounds.min.x && escX0 < f.bounds.max.x)
            {
                // continue the fire escape's landing on the side with more wall
                float roomW = escX0 - f.bounds.min.x, roomE = f.bounds.max.x - escX1;
                if (roomW >= roomE) { t1 = escX0 - 0.05f; t0 = t1 - width; dir = -1; }
                else { t0 = escX1 + 0.05f; t1 = t0 + width; dir = +1; }
                LayoutLog(string.Format("  fire escape x {0:F2}..{1:F2}, first landing {2:F2} m above the street", escX0, escX1, landing));
            }
            else
            {
                t0 = entX - width / 2f; t1 = entX + width / 2f; dir = 0;
                LayoutLog("  no fire escape found: terrace centred over the entrance at " + H.ToString("F2") + " m");
            }
            L.terraceH = H;
            LayoutLog(string.Format("  terrace x {0:F2}..{1:F2}, depth {2:F2} m, floor {3:F2} m above the street", t0, t1, depth, H));

            // ---- terrace: slab hung on the wall with steel brackets (no posts in front of the doors)
            float tc = (t0 + t1) / 2f;
            var terr = new GameObject("Safe Floor Terrace").transform; terr.SetParent(root);
            float floorY = gy + H;
            float zw = f.Z(-0.05f), zo = f.Z(depth);
            var slab = Box("Terrace floor", terr, Vector3.zero, new Vector3(width, 0.18f, Mathf.Abs(zo - zw)), _concrete, isStatic: true);
            slab.transform.position = new Vector3(tc, floorY - 0.09f, (zw + zo) / 2f);
            var fascia = Box("Terrace edge", terr, Vector3.zero, new Vector3(width + 0.04f, 0.5f, 0.06f), _trim, collider: false);
            fascia.transform.position = new Vector3(tc, floorY - 0.25f, zo);
            foreach (float bxp in new[] { t0 + 0.35f, tc, t1 - 0.35f })
            {
                Vector3 a = new Vector3(bxp, floorY - 0.9f, f.Z(0.02f)), b = new Vector3(bxp, floorY - 0.18f, f.Z(depth - 0.3f));
                var br = Box("Terrace bracket", terr, Vector3.zero, new Vector3(0.1f, 0.12f, Vector3.Distance(a, b)), _trim, collider: false);
                br.transform.SetPositionAndRotation((a + b) / 2f, Quaternion.LookRotation(b - a, Vector3.up));
            }
            // railings all round: no stair, nobody walks off the terrace or onto the fire escape
            float escEnd = dir > 0 ? t0 : t1, outer = dir > 0 ? t1 : t0;
            Railing(terr, "Railing street side", new Vector3(t0, 0f, zo), new Vector3(t1, 0f, zo), floorY);
            Railing(terr, dir == 0 ? "Railing east end" : "Railing fire-escape end", new Vector3(escEnd, 0f, f.Z(0f)), new Vector3(escEnd, 0f, zo), floorY);
            Railing(terr, "Railing outer end", new Vector3(outer, 0f, f.Z(0f)), new Vector3(outer, 0f, zo), floorY);
            L.terraceCentre = new Vector3(tc, floorY, f.Z(depth / 2f));
            L.terraceSize = new Vector2(width, depth);
            Marker(root, "Terrace Marker", L.terraceCentre, f);
            // where the end-of-mission fade places everyone: near the railing, looking down at the flooded street
            float spotZ = f.Z(depth - 0.85f);
            Marker(root, "Terrace Spot (player)", new Vector3(tc, floorY, spotZ), f);
            Marker(root, "Terrace Spot (driver)", new Vector3(tc - 1.3f, floorY, spotZ), f);
            Marker(root, "Terrace Spot (Abu Fahad)", new Vector3(tc + 1.3f, floorY, spotZ), f);
            // name on the terrace edge, below the floor: readable from the street, not seen mirrored from the terrace
            BigSign(root, "Safe floor sign", new Vector3(tc, floorY - 0.25f, zo + f.Out * 0.05f), f.ReadRot, "SAFE FLOOR  -  PHARMACY", 3.4f, 0.44f, 100);
            // red crescent (1.6 m) on a pole on the terrace, 1.4 m in from the outer end so the PHARMACY board does not hide
            // it; it is turned towards the staging area once that is chosen (AimCrescent)
            Section("pharmacy crescent", () =>
            {
                var c = new Vector3(outer - (dir > 0 ? 1f : -1f) * 1.4f, floorY + 2.8f, zo - f.Out * 0.2f);
                RedCrescent(root, c, new Vector3(0f, 0f, f.Out), floorY);
            });

            // ---- the two pharmacy doorways, open: 2 bag slots each (Task 5)
            float bx0 = f.s0 + 0.15f, bx1 = f.s1 - 0.15f, midB = (bx0 + bx1) / 2f;
            Section("pharmacy barrier", () => BuildPharmacyBarrier(root, f, new Vector3(midB, gy, f.Z(0.15f)), DoorPair(f)));
            // the bag pile: dropped by the Civil Defense team on the empty lot beside the pharmacy (back there, Stage 10d)
            Vector3 pile = PileSpotOnLot(f, gy, out string pileNote, out float pileYaw);
            Section("sandbag pile", () => BuildBagPile(root, pile, pileYaw));
            // the end (Task 8) also starts when the player stands here, in front of the doorways
            L.entranceZoneCentre = new Vector3(midB, gy, f.Z(1.8f));
            L.entranceZoneHalf = new Vector3((bx1 - bx0) / 2f, 2f, 1.4f);
            Marker(root, "Pharmacy Facade Marker", new Vector3(entX, gy, f.front), f);
            LayoutLog(string.Format("  doorway bags along x {0:F2}..{1:F2} ({2:F1} m), street y {3:F2}", bx0, bx1, bx1 - bx0, gy));
            LayoutLog(string.Format("  sandbag pile at x {0:F2}, z {1:F2}, ground {2:F2} m above the pharmacy pavement: {3}", pile.x, pile.z, pile.y - gy, pileNote));
            return L;
        }

        /// <summary>
        /// Where the Civil Defense team dropped the bag pile: the empty lot beside the pharmacy (the west side first, then
        /// the east), a little back from the wall line. The spot needs ground at about pavement height and nothing standing
        /// on it (no wall, fence or prop between 0.25 m and 2 m up) for the 5.3 m pallet and its sign. If no spot is free
        /// the pile goes in front of the pharmacy, as before.
        /// </summary>
        /// <summary>
        /// Stage 11b (user: "a narrow raised path beside them, on the street side ... clearly visible under the shallow
        /// water"): one straight path, RoutePathWidth wide and RoutePathRise above the pavement, parallel to the street on
        /// Abu Fahad's side, from his shop door to where he turns into the start lot (x xe). The walls, utility boxes and
        /// stairs stay: every 0.25 m, three low rays (8, 30 and 55 cm above the pavement) from the kerb towards the houses
        /// find the furthest-out solid thing within PathScanWindow of the house front (thin trees, posts and meters, our
        /// own objects and the raised slabs don't count); the path's inner edge runs PathGap in front of the furthest one.
        /// Loose props left standing on the path (phone booths, post boxes...) are removed. A short link joins the shop
        /// door to the path. Light concrete top with darker edge stones on both long sides; with colliders, under the
        /// raised-walkway root (not ours), so G() and Abu Fahad stand on its top. Returns the path's centre z (NaN if none).
        /// </summary>
        static float BuildRoutePath(float[] xs, float[] lineZ, float off, ShopLayout shop, float xe)
        {
            const int side = -1;                                                          // the south side (Abu Fahad's)
            float x0 = Mathf.Min(shop.doorX, xe) - 0.6f, x1 = Mathf.Max(shop.doorX, xe) + 0.6f;
            float topY = _groundY + _paveH + RoutePathRise;
            float FaceAt(float x)                                                          // the measured house front at x
            {
                int n = xs.Length - 1; if (n <= 0) return lineZ[0] - off;
                float t = Mathf.InverseLerp(xs[0], xs[n], x) * n; int i = Mathf.Clamp(Mathf.FloorToInt(t), 0, n - 1);
                return Mathf.Lerp(lineZ[i], lineZ[i + 1], Mathf.Clamp01(t - i)) - off;
            }
            bool Ignored(Collider c)
            {
                if (c == null || c.isTrigger || IsOurs(c.transform)) return true;
                for (var t = c.transform; t != null; t = t.parent) if (t.name == RaisedRootName) return true;
                var b = c.bounds;
                return b.size.x < 0.45f && b.size.z < 0.45f;                               // thin: a tree, post, meter
            }
            float inner = float.NegativeInfinity, minKerb = float.PositiveInfinity, setX = x0; string setBy = "-";
            for (float x = x0; x <= x1 + 0.001f; x += 0.25f)
            {
                float kz = KerbZ(x, side); minKerb = Mathf.Min(minKerb, kz);
                float face = FaceAt(x);
                foreach (float up in new[] { 0.08f, 0.30f, 0.55f })
                {
                    var o = new Vector3(x, _groundY + _paveH + up, kz - 0.3f);
                    var hits = Physics.RaycastAll(o, Vector3.back, 14f, ~0, QueryTriggerInteraction.Ignore);
                    System.Array.Sort(hits, (p, q) => p.distance.CompareTo(q.distance));
                    foreach (var h in hits)
                    {
                        if (Ignored(h.collider)) continue;
                        if (h.point.z > face + PathScanWindow) continue;                      // out by the kerb: not against the houses
                        if (h.point.z > inner) { inner = h.point.z; setX = x; setBy = h.collider.name; }
                        break;
                    }
                }
            }
            if (float.IsNegativeInfinity(inner))
            {
                LayoutLog("WARNING: Abu Fahad's path: nothing found along the houses - path not built, he walks the house line");
                return float.NaN;
            }
            float zIn = inner + PathGap, zOut = zIn + RoutePathWidth;
            if (zOut > minKerb - 0.15f)
            {
                LayoutLog(string.Format("WARNING: Abu Fahad's path: {0} at x {1:F1} sticks out to z {2:F2}; the path would reach over the kerb (z {3:F2}) - moved back to the kerb",
                                        setBy, setX, inner, minKerb));
                zOut = minKerb - 0.15f; zIn = zOut - RoutePathWidth;
            }
            float zc = (zIn + zOut) / 2f;

            // loose props standing on the path: removed
            // (centre on the path only: nothing behind its inner edge - the boxes and stairs it runs beside - is touched)
            int removed = ClearLotProps(Rect.MinMaxRect(x0 - 0.3f, zIn + 0.05f, x1 + 0.3f, zOut + 0.3f));

            if (_raisedRoot == null)
            {
                var go = GameObject.Find(RaisedRootName);
                _raisedRoot = go != null ? go.transform : new GameObject(RaisedRootName).transform;
                _raisedRoot.gameObject.isStatic = true;
            }
            var pathRoot = new GameObject("Abu Fahad path (raised)").transform; pathRoot.SetParent(_raisedRoot);
            var topMat = Mat("Route Path (light concrete)", new Color(0.74f, 0.73f, 0.69f), 0.02f, 0.4f);
            var edgeMat = Mat("Route Path (edge stone)", new Color(0.22f, 0.22f, 0.23f), 0.02f, 0.35f);
            float y0 = _groundY - 0.05f;
            void Slab(string name, float ax0, float ax1, float az0, float az1, Material m, float top)
            {
                var b = Box(name, pathRoot, new Vector3((ax0 + ax1) / 2f, (y0 + top) / 2f, (az0 + az1) / 2f),
                            new Vector3(ax1 - ax0, top - y0, az1 - az0), m, collider: true, isStatic: true);
                b.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            const float edge = 0.12f;
            Slab("Path top", x0, x1, zIn + edge, zOut - edge, topMat, topY);
            Slab("Path edge (house side)", x0, x1, zIn, zIn + edge, edgeMat, topY + 0.005f);
            Slab("Path edge (street side)", x0, x1, zOut - edge, zOut, edgeMat, topY + 0.005f);
            // the link from the shop door to the path (if the door stands back from it)
            float doorZ = shop.f.Z(0.05f), link = zIn - doorZ;
            if (link > 0.1f)
            {
                float lx0 = shop.doorX - RoutePathWidth / 2f, lx1 = shop.doorX + RoutePathWidth / 2f;
                Slab("Link to the shop door", lx0 + edge, lx1 - edge, doorZ, zIn + edge, topMat, topY);
                Slab("Link edge (west)", lx0, lx0 + edge, doorZ, zIn, edgeMat, topY + 0.005f);
                Slab("Link edge (east)", lx1 - edge, lx1, doorZ, zIn, edgeMat, topY + 0.005f);
            }
            // anything of ours already standing where the path is (it would now be 12 cm into it)
            Physics.SyncTransforms();
            var ours = new List<string>();
            foreach (var c in Physics.OverlapBox(new Vector3((x0 + x1) / 2f, topY - 0.06f, zc), new Vector3((x1 - x0) / 2f, 0.05f, RoutePathWidth / 2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (IsOurs(c.transform) && !ours.Contains(c.name) && ours.Count < 8) ours.Add(c.name);
            LayoutLog(string.Format("  Abu Fahad's raised path: x {0:F1}..{1:F1} ({2:F0} m), z {3:F2}..{4:F2}, {5:F1} m wide, top {6:F2} m above the pavement ({7:F2} above the street): water on it {8:F2} m at the start, {9:F2} m at the end; inner edge {10:F2} m in front of '{11}' at x {12:F1} (the furthest-out wall/box/stair within {13:F1} m of the house front); door link {14:F1} m; {15} loose prop(s) removed from it{16}",
                                    x0, x1, x1 - x0, zIn, zOut, RoutePathWidth, RoutePathRise, _paveH + RoutePathRise, PaveStartDepth - RoutePathRise, PaveMaxDepth - RoutePathRise,
                                    PathGap, setBy, setX, PathScanWindow, Mathf.Max(0f, link), removed,
                                    ours.Count > 0 ? "; WARNING our objects inside it: " + string.Join(", ", ours) : ""));
            return zc;
        }
        const float RoutePathWidth = 1.2f, PathGap = 0.15f, PathScanWindow = 2.8f;

        static Vector3 PileSpotOnLot(Facade f, float gy, out string note, out float yaw)
        {
            Physics.SyncTransforms();
            yaw = f.Yaw;
            // Stage 11c (playtest: water on one side of the pile, dry on the other): the whole pallet on even ground (its
            // four corners and middle within 3 cm), so the water around it is the same everywhere
            bool Even(float x, float z, float hx, float hz, float y)
            {
                foreach (var p in new[] { new Vector2(-hx, -hz), new Vector2(-hx, hz), new Vector2(hx, -hz), new Vector2(hx, hz) })
                    if (Mathf.Abs(G(x + p.x * 0.9f, z + p.y * 0.9f).y - y) > 0.03f) return false;
                return true;
            }
            var half = new Vector3(2.85f, 0.85f, 1.05f);                                  // the 5.3 m pallet with big bags and its sign
            foreach (int side in new[] { -1, +1 })
                foreach (float off in new[] { 3.2f, 3.8f, 4.6f })
                    foreach (float d in new[] { -1.2f, -0.5f, 0.4f })
                    {
                        float x = side < 0 ? f.bounds.min.x - off : f.bounds.max.x + off, z = f.Z(d);
                        var g = G(x, z);
                        if (Mathf.Abs(g.y - gy) > 0.35f || !Even(x, z, half.x, half.z, g.y)) continue;
                        bool blocked = false;
                        foreach (var c in Physics.OverlapBox(new Vector3(x, g.y + 0.25f + half.y, z), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            if (!IsOurs(c.transform)) { blocked = true; break; }
                        if (blocked) continue;
                        note = string.Format("on the empty lot {0} of the pharmacy, {1:F1} m from its corner, {2:F1} m {3} the wall line",
                                             side < 0 ? "west" : "east", off, Mathf.Abs(d), d < 0 ? "behind" : "in front of");
                        return g;
                    }
            // Stage 11: a narrow lot (the south lot west of the moved pharmacy is about 3.5 m wide): the pallet turned
            // lengthways into the lot, its sign on the side away from the pharmacy
            var halfL = new Vector3(1.05f, 0.85f, 2.85f);
            foreach (int side in new[] { -1, +1 })
                foreach (float off in new[] { 1.75f, 1.45f, 2.1f })
                    foreach (float d in new[] { -3.2f, -3.8f, -4.4f, -2.4f, -5.0f })
                    {
                        float x = side < 0 ? f.bounds.min.x - off : f.bounds.max.x + off, z = f.Z(d);
                        var g = G(x, z);
                        if (Mathf.Abs(g.y - gy) > 0.35f || !Even(x, z, halfL.x, halfL.z, g.y)) continue;
                        bool blocked = false;
                        foreach (var c in Physics.OverlapBox(new Vector3(x, g.y + 0.25f + halfL.y, z), halfL, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            if (!IsOurs(c.transform)) { blocked = true; break; }
                        if (blocked) continue;
                        yaw = side < 0 ? 90f : 270f;
                        note = string.Format("lengthways on the narrow empty lot {0} of the pharmacy, centre {1:F1} m from its corner, {2:F1} m behind the wall line",
                                             side < 0 ? "west" : "east", off, Mathf.Abs(d));
                        return g;
                    }
            float px = (f.s0 + f.s1) / 2f;
            note = "WARNING: no free spot on even ground on the lot beside the pharmacy - pile placed in front of the pharmacy";
            return G(px, f.Z(2.5f));
        }

        /// <summary>
        /// Task 5: both pharmacy doorways start open, with no bags. Each doorway takes 2 filled bags lying side by side
        /// across the door (4 in total); a faint yellow outline on the ground shows where each bag goes. Each bag slot is a
        /// BarrierGap (XR socket, desktop snap) with its own stream of muddy water running through the doorway; the water on
        /// the doorway step follows the share of open slots of that door (2 open: full, 1 open: half, 0: it dries to a damp
        /// stain). The SandbagBarrier shows the status on one large panel on the wall between the doors and completes the
        /// task after the fourth bag. Built facing +z, then turned to face the street.
        /// </summary>
        static void BuildPharmacyBarrier(Transform parent, Facade f, Vector3 pos, Vector2 doors)
        {
            // the big bags (about 55 cm tall: always clearly above the highest flood at the doors, chosen by the user)
            const float L = SandbagMesh.BigLength + 0.02f, W = SandbagMesh.BigWidth;
            float H = SandbagMesh.RealHeight(true), C = SandbagMesh.CentreAboveGround(true);
            // the doorway step behind the barrier (measured before any bag is placed): its top and where its front edge is
            Physics.SyncTransforms();
            MeasureDoorStep(f, doors.x, pos.y, out float stepTopW, out float riserD, out float doorD);
            MeasureDoorStep(f, doors.y, pos.y, out float stepTopE, out float riserDE, out float doorDE);
            float stepTop = Mathf.Max(stepTopW, stepTopE); riserD = Mathf.Min(riserD, riserDE); doorD = Mathf.Max(doorD, doorDE);
            _pharmacyStepTop = stepTop;
            LayoutLog(string.Format("  pharmacy doorway step: top {0:F2} m above the pavement in front (west {1:F2}, east {2:F2}), front edge {3:F2} m and doors {4:F2} m from the wall line",
                                    stepTop - pos.y, stepTopW - pos.y, stepTopE - pos.y, riserD, doorD));
            var root = new GameObject("Pharmacy Entrance Barrier").transform; root.SetParent(parent); root.position = pos;
            root.rotation = Quaternion.Euler(0f, f.Yaw, 0f);
            _doorBagTop = pos.y + H;                                                       // a big bag lying flat on the pavement
            var gaps = new List<BarrierGap>();
            var slots = new List<(Transform parent, float x, string doorName)>();      // (doorway, local x, door name) of each bag slot
            for (int d = 0; d < 2; d++)
            {
                float dx = d == 0 ? doors.x : doors.y;
                var door = new GameObject(d == 0 ? "Doorway barrier (west door)" : "Doorway barrier (east door)").transform;
                door.SetParent(root, false);
                door.position = new Vector3(dx, pos.y, pos.z);
                foreach (float x in new[] { -0.5f * L, 0.5f * L }) slots.Add((door, x, d == 0 ? "West door" : "East door"));   // 2 bags side by side
            }
            var mud = SoftParticleMaterial("MuddyWaterDrops.mat", new Color(0.5f, 0.41f, 0.29f, 0.85f));
            var sheetMat = MuddyWaterSheetMaterial();
            var flows = new List<EntranceInflow.Flow>();
            var markers = new List<Transform>();
            // Stage 10g: the bags lie tight against the doors, a little inside the doorway line (before, their door side was
            // 0.2 m in front of the wall line). The door surface is measured at knee and waist height across both doorways.
            float deepest = float.PositiveInfinity; int doorHits = 0;
            foreach (float ddx in new[] { doors.x, doors.y })
                foreach (float hy in new[] { 0.45f, 0.9f })
                    foreach (float ox in new[] { -0.3f, 0f, 0.3f })
                    {
                        var doorRays = Physics.RaycastAll(new Vector3(ddx + ox, pos.y + hy, f.Z(1.5f)), new Vector3(0f, 0f, -f.Out), 3.5f, ~0, QueryTriggerInteraction.Ignore);
                        System.Array.Sort(doorRays, (p1, p2) => p1.distance.CompareTo(p2.distance));
                        foreach (var rh in doorRays)
                        {
                            if (IsOurs(rh.collider.transform)) continue;
                            deepest = Mathf.Min(deepest, (rh.point.z - f.front) * f.Out); doorHits++; break;
                        }
                    }
            float doorFace = doorHits > 0 ? Mathf.Clamp(deepest, -0.6f, 0.3f) : 0f;       // the door, metres in front of the wall line
            float bagDoorSide = Mathf.Clamp(doorFace + 0.03f, -0.35f, -0.05f);             // a bag's door side: against the door, at least 5 cm inside
            float bagZ = bagDoorSide + W * 0.5f - 0.15f;                                   // centre of a placed bag (local z; the barrier stands 0.15 m in front of the wall line)
            LayoutLog(string.Format("  doorway bags (Stage 10g): door surface {0:F2} m from the wall line ({1} ray hits); bags' door side {2:F2} m, street side {3:F2} m from the wall line",
                                    doorFace, doorHits, bagDoorSide, bagDoorSide + W));
            float front = bagZ + W * 0.5f + 0.02f;                                        // street-side face of a placed bag (local z)
            float bagBack = bagZ - W * 0.5f;                                              // door-side face of a placed bag (local z)
            // the step in barrier-local coordinates (origin on the pavement under the barrier, +z towards the street)
            float stepY = Mathf.Max(0f, stepTop - pos.y), riserZ = riserD - 0.15f, doorZ = doorD - 0.15f;
            float landZ = Mathf.Min(riserZ, bagBack) - 0.22f;                             // where the water lands inside the doorway
            foreach (var (door, x, doorName) in slots)
            {
                var g = new GameObject("Gap " + (gaps.Count + 1)).transform; g.SetParent(door, false); g.localPosition = new Vector3(x, 0f, 0f);
                var attach = new GameObject("Attach").transform; attach.SetParent(g, false); attach.localPosition = new Vector3(0f, C, bagZ);
                var gap = g.gameObject.AddComponent<BarrierGap>(); gap.attachPoint = attach; gap.doorway = doorName;
                // where the bag goes: a faint yellow outline on the ground (it floats on the flood water, see EntranceInflow)
                var marker = SlotMarker(g, new Vector3(0f, 0.012f, bagZ), L - 0.02f, W + 0.04f);
                gap.marker = marker.gameObject; markers.Add(marker);
                // a continuous muddy stream of water running in over the open slot, through the doorway (local -z is the wall side)
                var tongue = PourRibbon("Inflow (through the doorway)", g, L * 0.9f, new[]
                {
                    new Vector3(0f, 0.10f, front + 0.45f),
                    new Vector3(0f, 0.08f, front),
                    new Vector3(0f, 0.05f, bagBack),
                    new Vector3(0f, stepY + 0.012f, landZ),
                }, sheetMat);
                // muddy drops racing in along it (soft stretched particles, no squares)
                var w = new GameObject("Water inflow"); w.transform.SetParent(g, false); w.transform.localPosition = new Vector3(0f, 0.09f, front);
                var ps = w.AddComponent<ParticleSystem>();
                var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f); main.startColor = new Color(1f, 1f, 1f, 0.95f);
                main.gravityModifier = 0.35f; main.maxParticles = 250; main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = 130f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(L * 0.8f, 0.04f, 0.04f); sh.rotation = new Vector3(0f, 180f, 0f);
                var wr = w.GetComponent<ParticleSystemRenderer>(); wr.sharedMaterial = mud;
                wr.renderMode = ParticleSystemRenderMode.Stretch; wr.lengthScale = 1.8f; wr.velocityScale = 0.08f;
                gap.inflow = ps;
                // splash where it lands on the step
                var spl = new GameObject("Inflow splash"); spl.transform.SetParent(g, false); spl.transform.localPosition = new Vector3(0f, stepY + 0.03f, landZ);
                var sps = spl.AddComponent<ParticleSystem>();
                var sm = sps.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); sm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
                sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); sm.startColor = new Color(1f, 1f, 1f, 0.8f);
                sm.gravityModifier = 1.2f; sm.maxParticles = 80; sm.simulationSpace = ParticleSystemSimulationSpace.World;
                var sem = sps.emission; sem.rateOverTime = 70f;
                var ssh = sps.shape; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 50f; ssh.radius = L * 0.3f; ssh.rotation = new Vector3(-90f, 0f, 0f);   // up
                spl.GetComponent<ParticleSystemRenderer>().sharedMaterial = mud;
                // a torn bag tried here: muddy water jets through the tear for a moment (BarrierGap plays it)
                var jet = new GameObject("Torn bag leak"); jet.transform.SetParent(g, false); jet.transform.localPosition = new Vector3(0f, H * 0.35f, front);
                var jps = jet.AddComponent<ParticleSystem>();
                var jm = jps.main; jm.playOnAwake = false; jm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f); jm.startSpeed = new ParticleSystem.MinMaxCurve(2f, 3.2f);
                jm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f); jm.startColor = new Color(1f, 1f, 1f, 0.95f);
                jm.gravityModifier = 0.8f; jm.maxParticles = 200; jm.simulationSpace = ParticleSystemSimulationSpace.World;
                var jem = jps.emission; jem.rateOverTime = 140f;
                var jsh = jps.shape; jsh.shapeType = ParticleSystemShapeType.Cone; jsh.angle = 12f; jsh.radius = 0.04f; jsh.rotation = new Vector3(0f, 180f, 0f);   // straight through, towards the door
                var jr = jet.GetComponent<ParticleSystemRenderer>(); jr.sharedMaterial = mud;
                jr.renderMode = ParticleSystemRenderMode.Stretch; jr.lengthScale = 2f; jr.velocityScale = 0.06f;
                jps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                gap.leakJet = jps;
                flows.Add(new EntranceInflow.Flow { name = g.name, gaps = new[] { gap }, surface = tongue, splash = sps, scroll = -0.9f, surges = true, pourSound = true });   // u grows towards the door
#if XRI_PRESENT
                var trigger = new GameObject("XR Socket"); trigger.transform.SetParent(g, false); trigger.transform.localPosition = attach.localPosition;
                var col = trigger.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 0.4f;
                var xrSocket = trigger.AddComponent<XRSocketInteractor>();
                xrSocket.attachTransform = attach; xrSocket.showInteractableHoverMeshes = true;
                xrSocket.enabled = false;                                   // Stage 11d: XRISocketBridge switches it on in play
                trigger.AddComponent<XRISocketBridge>().socket = gap;
#endif
                gaps.Add(gap);
            }
            var barrier = root.gameObject.AddComponent<SandbagBarrier>();
            barrier.gaps = gaps.ToArray();
            foreach (var g in gaps) g.barrier = barrier;
            // behind the bags, on each doorway's threshold: a muddy sheet spreading towards the door while any gap of that
            // doorway is open; when the doorway is sealed it stops and dries to a dark damp stain (EntranceInflow)
            var doorways = new List<Transform>();
            foreach (var s in slots) if (!doorways.Contains(s.parent)) doorways.Add(s.parent);
            foreach (var door in doorways)
            {
                var own = new List<BarrierGap>();
                for (int i = 0; i < slots.Count; i++) if (slots[i].parent == door) own.Add(gaps[i]);
                // on the step top, from where the water lands to the door
                float start = Mathf.Min(riserZ, bagBack) - 0.02f;
                float depth = Mathf.Clamp(start - (doorZ + 0.05f), 0.3f, 1.6f);
                var sheet = FlowSurface("Inflow (doorway step)", door, new Vector3(0f, stepY + 0.012f, start), 180f, L * 2.3f, depth, sheetMat);
                flows.Add(new EntranceInflow.Flow { name = door.name, gaps = own.ToArray(), surface = sheet, scroll = -0.35f, leavesStain = true, spreads = true });
            }
            var inflowFx = root.gameObject.AddComponent<EntranceInflow>();
            inflowFx.flows = flows.ToArray();
            inflowFx.markers = markers.ToArray();
            // a lapping foam line on the flood surface along the pharmacy front, just in front of the bags (EntranceInflow
            // keeps it on the water surface, bobbing, as the water rises)
            float lineLen = Mathf.Max(2f, f.s1 - f.s0 - 0.3f);
            var line = FlowSurface("Waterline (pharmacy front)", root, Vector3.zero, 0f, 0.45f, lineLen, FoamMaterial());
            line.transform.SetPositionAndRotation(new Vector3(f.s0 + 0.15f, pos.y, f.Z(0.15f + bagZ + W * 0.5f + 0.05f)), Quaternion.LookRotation(Vector3.right));   // just in front of the bags
            inflowFx.waterline = line;
            var target = root.gameObject.AddComponent<ObjectiveTarget>(); target.phase = MissionPhase.BuildBarrier; target.markerHeight = 1.6f;
            target.pointAt = gaps.Count > 0 ? gaps[0].attachPoint : root;
            // status panel on the wall between the doors, above the middle gap: about 7 cm letters, readable from 2-3 m
            var panel = WorldTextPanel.Create("Barrier panel", root, Vector3.zero, Quaternion.identity, 1.4f, 1.15f, 30, new Color(0.06f, 0.09f, 0.13f, 1f));
            panel.transform.SetPositionAndRotation(new Vector3(pos.x, pos.y + 1.45f, f.Z(0.03f)), f.ReadRot);
            barrier.display = panel;
            foreach (var g in gaps) g.display = panel;
            panel.SetText(barrier.Status());
            LayoutLog(string.Format("  doorways at x {0:F2} and {1:F2}: no bags placed, {2} bag slots (2 per door, {3:F2} m wide each, marked on the ground), big bag tops {4:F2} m above the pavement",
                                    doors.x, doors.y, gaps.Count, L, H));
        }

        /// <summary>World y of the top of a bag lying in a doorway slot (Task 5); the flood stays below it. NaN when not built.</summary>
        static float _doorBagTop = float.NaN;

        /// <summary>
        /// A faint yellow outline (with a very light fill) on the ground where one bag goes: 4 cm tape lines, unlit and
        /// see-through, drawn after the flood water. BarrierGap hides it when a bag is placed; EntranceInflow keeps it on
        /// the water surface while the water rises.
        /// </summary>
        static Transform SlotMarker(Transform parent, Vector3 localPos, float length, float depth)
        {
            var root = new GameObject("Bag marker").transform; root.SetParent(parent, false); root.localPosition = localPos;
            var line = MarkerMaterial("SlotMarkerLine.mat", new Color(1f, 0.85f, 0.25f, 0.55f));
            var fill = MarkerMaterial("SlotMarkerFill.mat", new Color(1f, 0.85f, 0.25f, 0.10f));
            void Strip(string n, Vector3 c, float sx, float sz, Material m)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = n;
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                q.transform.localPosition = c; q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.localScale = new Vector3(sx, sz, 1f);
                var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            const float w = 0.04f;
            Strip("Fill", Vector3.zero, length, depth, fill);
            Strip("Line (street side)", new Vector3(0f, 0.001f, depth * 0.5f - w * 0.5f), length, w, line);
            Strip("Line (door side)", new Vector3(0f, 0.001f, -depth * 0.5f + w * 0.5f), length, w, line);
            Strip("Line (left)", new Vector3(-length * 0.5f + w * 0.5f, 0.001f, 0f), w, depth - 2f * w, line);
            Strip("Line (right)", new Vector3(length * 0.5f - w * 0.5f, 0.001f, 0f), w, depth - 2f * w, line);
            return root;
        }

        static Material MarkerMaterial(string file, Color c)
        {
            string path = MatDir + "/" + file;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Sprites/Default");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else m.shader = sh;
            m.color = c;
            m.renderQueue = 3006;                                                     // after the flood water and the entrance water
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Task 5: the flood keeps its full rise (about 0.08 -> 0.30 m above the street over the time limit; the user wants
        /// the street to look dangerous). The doorway sandbags are big (about 0.55 m), so they stay clearly above it; as a
        /// safety rule the end is kept at least 8 cm below their tops. When the doorways have a raised step, the end is
        /// also kept 2 cm below the step top, and the start 6-12 cm below the end. Writes all heights to the log.
        /// </summary>
        static void SetFloodLevelToStep(WeatherController w, SafeLayout safe)
        {
            if (w == null) return;
            // Stage 11 (user's levels): the pavements (Abu Fahad's route, the pharmacy entrance) are under PaveStartDepth
            // (mid-shin) from the start, rising slowly to PaveMaxDepth (never above the knee); the street is deeper by the
            // kerb height; the deep spot at the car is separate (CarSink). One plain rise, no kerb step.
            float start = _paveH + PaveStartDepth, end = _paveH + PaveMaxDepth;
            float bagTop = float.IsNaN(_doorBagTop) ? float.NaN : _doorBagTop - _groundY;
            if (!float.IsNaN(bagTop)) end = Mathf.Min(end, bagTop - 0.08f);                     // safety only: the big bags stay above it
            end = Mathf.Max(end, start + 0.03f);
            w.startLevel = start; w.kerbLevel = -1f; w.endLevel = end;
            float pharm = safe != null ? safe.groundY - _groundY : float.NaN;
            LayoutLog(string.Format("flood level (Stage 11): street {0:F2} m deep at the start, {1:F2} m at the end; pavements (kerb {2:F2} m) {3:F2} -> {4:F2} m (knee about 0.45 m); pharmacy entrance ground {5:F2} m above the street -> {6:F2} -> {7:F2} m of water; deep spot at the car {8:F2} -> {9:F2} m; doorway bag tops {10:F2} m above the street",
                                    start, end, _paveH, start - _paveH, end - _paveH, pharm, start - pharm, end - pharm, start + CarSink, end + CarSink, bagTop));
            if (end - _paveH > 0.45f)
                LayoutLog(string.Format("WARNING: flood level: {0:F2} m on the pavements at the end - above the knee", end - _paveH));
        }

        // ---------------------------------------------------------------- Stage 10g: raised pavements and lots
        /// <summary>Stage 10h: how far under the kerb the street water starts, and when (share of the time limit) it reaches the kerb.</summary>
        // Stage 11 (user's levels): water on the pavements from the start (mid-shin) to the end (below the knee).
        const float PaveStartDepth = 0.20f, PaveMaxDepth = 0.38f;
        // Stage 11b (user): the start lot ~10 cm above the pavement; Abu Fahad's path 12 cm above it (shallow water on both)
        const float StartLotRise = 0.10f, RoutePathRise = 0.12f;

        const string RaisedRootName = "Raised walkway (flood mission)";
        /// <summary>Height of the pavements and lots above the street (the city's own kerb, measured), and the flooded area.</summary>
        static float _paveH = 0.12f, _wx0 = -342f, _wx1 = -202f, _wz0 = -5f, _wz1 = 26f, _raiseX0 = -332f, _raiseX1 = -212f;
        static Transform _raisedRoot;
        static Material _raisedMat;
        static readonly Dictionary<int, Vector2> _kerbCache = new Dictionary<int, Vector2>();

        /// <summary>
        /// The pavements on both sides of the mission street, from the kerb to the building fronts, are raised to the height
        /// of the city's own kerb stones (measured; 0.12 m if none is found), between the two cross streets. The flooded
        /// area is set to the street between and over the two cross streets.
        /// </summary>
        static void RaiseWalkways()
        {
            _raisedRoot = null; _raisedMat = null; _kerbCache.Clear();
            var hs = new List<float>();
            for (float x = -310f; x <= -240f; x += 5f)
                foreach (int side in new[] { -1, 1 })
                {
                    float road = G(x, StreetZ).y, k = KerbZ(x, side);
                    float h = G(x, k + side * 0.3f).y - road;
                    if (h > 0.06f && h < 0.4f) hs.Add(h);
                }
            float measured = float.NaN;
            if (hs.Count > 0) { hs.Sort(); measured = hs[hs.Count / 2]; }
            _paveH = !float.IsNaN(measured) && measured >= 0.08f && measured <= 0.2f ? measured : 0.12f;
            // where the main street's pavement ends at each cross street (the north kerb runs without a break)
            _raiseX0 = StripEnd(-300f, -1); _raiseX1 = StripEnd(-240f, +1);
            _wx0 = Mathf.Floor(_raiseX0 - 10f); _wx1 = Mathf.Ceil(_raiseX1 + 10f); _wz0 = -5f; _wz1 = 26f;
            // Stage 11 (playtest): no city tiles (they showed as a white two-tone strip) and no wall strip (wide, jagged,
            // water between it and the wall). The slabs stay as a plain grey base at kerb height, under the water from the
            // start, so the street is deeper than the pavements by the kerb; Abu Fahad's path is a narrow grey path on top
            // (BuildRoutePath)
            _paveTileMat = null;
            float south = RaiseGround(Rect.MinMaxRect(_raiseX0, -4.5f, _raiseX1, StreetZ), "south pavement");
            float north = RaiseGround(Rect.MinMaxRect(_raiseX0, StreetZ, _raiseX1, 26f), "north pavement");
            LayoutLog(string.Format("RAISED PAVEMENTS (Stage 10g/11): kerb height {0:F2} m above the street ({1}); pavements raised x {2:F1}..{3:F1}: south {4:F0} m2, north {5:F0} m2, plain grey, under the water from the start; flood water x {6:F0}..{7:F0}, z {8:F0}..{9:F0}",
                                    _paveH, float.IsNaN(measured) ? "no kerb found, default" : "measured " + measured.ToString("F2") + " m on " + hs.Count + " samples",
                                    _raiseX0, _raiseX1, south, north, _wx0, _wx1, _wz0, _wz1));
        }

        /// <summary>
        /// Stage 11c (playtest: the lot next to Abu Fahad's shop was dry and the water stopped at its edge; the pile stood
        /// half in water): every open lot and alley between the buildings along the street, on both sides, is raised like
        /// the start lot (StartLotRise above the pavement: shallow water, the same one water surface). A gap is where a
        /// ray from the kerb outwards, 1.2 m up, meets no building within 14 m, for 2 m or more. Each gap is raised from
        /// the further-back front of its two neighbours, LotDepth metres back (open ground only - RaiseGround leaves
        /// buildings, props and higher ground alone). Gaps at the two ends of the stretch are the cross streets and the
        /// start lot (raised later, after its props are cleared): skipped. Dark wet-ground colour.
        /// </summary>
        static void RaiseSideLots()
        {
            var lotMat = Mat("Raised Lot (wet ground)", new Color(0.23f, 0.21f, 0.19f), 0.02f, 0.6f);
            _wetToDry[lotMat] = Mat("Raised Lot (dry ground)", new Color(0.47f, 0.45f, 0.42f), 0.02f, 0.12f);   // Stage 12c: the intro
            float h = _paveH + StartLotRise, sx0 = _raiseX0 + 1f, sx1 = _raiseX1 - 1f;
            const float step = 0.5f, reach = 14f;
            int lots = 0; float total = 0f; var notes = new List<string>();
            foreach (int side in new[] { -1, 1 })
            {
                bool FaceAt(float x, out float z)
                {
                    z = 0f;
                    float kz = KerbZ(x, side);
                    var hits = Physics.RaycastAll(new Vector3(x, _groundY + 1.2f, kz), new Vector3(0f, 0f, side), reach, ~0, QueryTriggerInteraction.Ignore);
                    System.Array.Sort(hits, (p, q) => p.distance.CompareTo(q.distance));
                    foreach (var hh in hits) if (IsBuildingHit(hh.collider)) { z = hh.point.z; return true; }
                    return false;
                }
                float runStart = float.NaN;
                for (float x = sx0; x <= sx1 + step * 0.5f; x += step)
                {
                    bool gap = x <= sx1 && !FaceAt(x, out _);
                    if (gap && float.IsNaN(runStart)) runStart = x;
                    if (gap || float.IsNaN(runStart)) continue;
                    float gx0 = runStart, gx1 = x - step; runStart = float.NaN;
                    string label = string.Format("{0} lot x {1:F1}..{2:F1}", side < 0 ? "south" : "north", gx0, gx1);
                    if (gx1 - gx0 < 2f) continue;
                    if (gx0 <= sx0 + 0.01f || gx1 >= sx1 - step - 0.01f) { notes.Add(label + " skipped (cross street / start lot)"); continue; }
                    bool l = FaceAt(gx0 - 0.6f, out float zl), r = FaceAt(gx1 + 0.6f, out float zr);
                    float front = l && r ? (side < 0 ? Mathf.Min(zl, zr) : Mathf.Max(zl, zr)) : l ? zl : r ? zr : KerbZ(gx0, side) + side * 3f;
                    // the raised pavement already reaches its own edge (z -4.5 south, 26 north): never raise the pavement
                    // itself, so the lot starts at the house line or behind the pavement's edge, whichever is further back
                    float paveEdge = side < 0 ? -4.5f : 26f;
                    float zStart = side < 0 ? Mathf.Min(front, paveEdge) : Mathf.Max(front, paveEdge);
                    float zEnd = zStart + side * LotDepth;
                    var rect = Rect.MinMaxRect(gx0 - 0.25f, Mathf.Min(zStart, zEnd), gx1 + 0.25f, Mathf.Max(zStart, zEnd));
                    float m2 = RaiseGround(rect, label, h, 0f, lotMat);
                    if (m2 > 0f) { lots++; total += m2; }
                    notes.Add(string.Format("{0}: {1:F0} m2 raised, z {2:F1}..{3:F1}", label, m2, rect.yMin, rect.yMax));
                }
            }
            LayoutLog(string.Format("RAISED SIDE LOTS (Stage 11c): {0} lot(s), {1:F0} m2, top {2:F2} m above the street ({3:F2} above the pavement): water {4:F2} m at the start, {5:F2} m at the end{6}",
                                    lots, total, h, StartLotRise, PaveStartDepth - StartLotRise, PaveMaxDepth - StartLotRise,
                                    notes.Count > 0 ? "\n    " + string.Join("\n    ", notes) : ""));
        }
        const float LotDepth = 14f;

        /// <summary>x where the north pavement ends (at a cross street): going from 'fromX' in 'dir', the first x where the
        /// ground just behind the kerb is at road level for 6 m or more.</summary>
        static float StripEnd(float fromX, int dir)
        {
            float k = KerbZ(fromX, +1), zp = k + 0.35f, road = G(fromX, StreetZ).y;
            float lowSince = float.NaN;
            for (float d = 0f; d <= 110f; d += 0.25f)
            {
                float x = fromX + dir * d;
                bool low = G(x, zp).y < road + 0.04f;
                if (!low) { lowSince = float.NaN; continue; }
                if (float.IsNaN(lowSince)) lowSince = x;
                if (Mathf.Abs(x - lowSince) >= 6f) return lowSince;
            }
            float fallback = dir > 0 ? -212f : -332f;
            LayoutLog(string.Format("WARNING: raised pavements: no cross street found {0} of x {1:F0}; using x {2:F0}", dir > 0 ? "east" : "west", fromX, fallback));
            return fallback;
        }

        /// <summary>
        /// Raises the open ground in 'area' (not the road between the kerbs, not inside a building, not ground that is
        /// already high enough) to the pavement height with flat slabs (0.25 m cells merged into boxes, with colliders, not
        /// ours: G() stands things on them). Returns the raised area in m2.
        /// </summary>
        static float RaiseGround(Rect area, string label, float height = -1f, float wallBand = 0f, Material mat = null)
        {
            if (_raisedRoot == null)
            {
                var go = GameObject.Find(RaisedRootName);
                _raisedRoot = go != null ? go.transform : new GameObject(RaisedRootName).transform;
                _raisedRoot.gameObject.isStatic = true;
            }
            // Stage 10h: dry of flood water at the start, but rain-soaked: darker and shiny
            if (_raisedMat == null) _raisedMat = Mat("Raised Walkway", new Color(0.36f, 0.36f, 0.37f), 0.02f, 0.55f);   // Stage 11: plain concrete grey (under the water)
            const float c = 0.25f;
            float target = _groundY + (height > 0f ? height : _paveH);
            int nx = Mathf.CeilToInt(area.width / c), nz = Mathf.CeilToInt(area.height / c);
            if (nx <= 0 || nz <= 0) return 0f;
            // Stage 10h-2: copies of the Urban street buildings' meshes as colliders, for the wall test only. They live
            // under a temporary "[..]" root, so G() and the other probes (which skip our own objects) never stand anything
            // on them; removed at the end.
            var urbanMesh = new HashSet<Collider>();
            GameObject wallTest = null;
            var urbanRoot = GameObject.Find("Urban Buildings (street)");
            if (urbanRoot != null)
                foreach (var mf in urbanRoot.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                    var rr = mf.GetComponent<Renderer>();
                    if (rr == null || !rr.enabled) continue;
                    var rb = rr.bounds;
                    if (rb.max.x < area.xMin - 2f || rb.min.x > area.xMax + 2f || rb.max.z < area.yMin - 2f || rb.min.z > area.yMax + 2f) continue;
                    if (wallTest == null) wallTest = new GameObject("[Temp Urban wall test]");
                    var copy = new GameObject(mf.name); copy.transform.SetParent(wallTest.transform, false);
                    copy.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    copy.transform.localScale = mf.transform.lossyScale;
                    var mc = copy.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
                    urbanMesh.Add(mc);
                }
            Physics.SyncTransforms();
            Vector2 Kerbs(float x)
            {
                int key = Mathf.FloorToInt(x);
                if (!_kerbCache.TryGetValue(key, out var k))
                {
                    // never more than 6.5 m from the street's centre line is road (a lowered kerb at a driveway)
                    k = new Vector2(Mathf.Max(KerbZ(key + 0.5f, -1), StreetZ - 6.5f), Mathf.Min(KerbZ(key + 0.5f, +1), StreetZ + 6.5f));
                    _kerbCache[key] = k;
                }
                return k;
            }
            // 1 = raise, 0 = left low but open ground (already high enough, a prop, a pit: may be filled as a hole),
            // 2 = never (road, inside a building)
            byte Raise(float x, float z)
            {
                var k = Kerbs(x);
                if (z > k.x - 0.02f && z < k.y + 0.02f) return 2;                              // the road
                // inside a building? Other buildings: their colliders, as before. Stage 10h-2: the street's Urban buildings
                // carry box colliders that stand a little in front of the wall and fill their arcades, which left a strip
                // of water along the walls and water under the arcades - for them the building's own mesh decides: the
                // cell is open when a knee-high line from the kerb reaches it without passing through the mesh
                foreach (var col in Physics.OverlapBox(new Vector3(x, _groundY + 0.8f, z), new Vector3(c * 0.45f, 0.5f, c * 0.45f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    if (IsBuildingHit(col) && !IsUrbanStreetBuilding(col.transform)) return 2;
                if (urbanMesh.Count > 0 && BehindUrbanWall(x, z, k)) return 2;
                float top = G(x, z).y;
                // already high enough (kerb, steps, props) or a pit. Stage 10h: 8 mm, not 2 cm - ground left 2 cm lower
                // would sit right at the water surface (flicker)
                if (top >= target - 0.008f && top <= target + 0.03f) return 3;                 // already at this height: never covered (flicker)
                if (top >= target - 0.008f || top < _groundY - 0.1f) return 0;
                return 1;
            }
            bool BehindUrbanWall(float x, float z, Vector2 k)
            {
                float kz = z < StreetZ ? k.x : k.y, y = _groundY + 0.45f;
                foreach (float dx in new[] { 0f, -0.35f, 0.35f })
                {
                    var o = new Vector3(x + dx, y, kz); var d = new Vector3(x, y, z) - o;
                    float len = d.magnitude; if (len < 0.05f) return false;
                    bool blocked = false;
                    foreach (var h in Physics.RaycastAll(o, d / len, len, ~0, QueryTriggerInteraction.Ignore))
                        if (urbanMesh.Contains(h.collider)) { blocked = true; break; }
                    if (!blocked) return false;                                                 // one clear line is enough (between columns)
                }
                return true;
            }
            // Stage 10i: the strip along the walls - only cells within wallBand of the building front measured in their
            // column (a knee-high ray from the kerb outwards to the first wall); no wall within 12 m = no strip there
            var wallZ = new Dictionary<long, float>();
            float WallAt(int ix, int side, Vector2 k)
            {
                long key = ((long)ix << 1) | (side > 0 ? 1L : 0L);
                if (wallZ.TryGetValue(key, out float wz)) return wz;
                wz = float.NaN;
                float x = area.xMin + (ix + 0.5f) * c, kz = side < 0 ? k.x : k.y;
                var hits = Physics.RaycastAll(new Vector3(x, _groundY + 0.45f, kz), new Vector3(0f, 0f, side), 12f, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (p, q) => p.distance.CompareTo(q.distance));
                foreach (var h in hits)
                    if (urbanMesh.Contains(h.collider) || (IsBuildingHit(h.collider) && !IsUrbanStreetBuilding(h.collider.transform))) { wz = h.point.z; break; }
                wallZ[key] = wz;
                return wz;
            }
            // 0 = not raised (soft: a prop or a pit), 1 = raised, 2 = never (road, building, outside the wall strip),
            // 3 = already at this height
            var grid = new byte[nx, nz];
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = area.xMin + (ix + 0.5f) * c, z = area.yMin + (iz + 0.5f) * c;
                    var k = Kerbs(x);
                    if (z > k.x - 0.02f && z < k.y + 0.02f) { grid[ix, iz] = 2; continue; }
                    if (wallBand > 0f)
                    {
                        int side = z < StreetZ ? -1 : 1;
                        float wz = WallAt(ix, side, k);
                        if (float.IsNaN(wz) || (wz - z) * side < -0.05f || (wz - z) * side > wallBand) { grid[ix, iz] = 2; continue; }
                    }
                    grid[ix, iz] = Raise(x, z);
                }
            // Stage 10i: fill holes - a cell left low (a pole, bollard or drain grate) with raised cells on 3-4 sides would
            // show the flood water as a little square in the pavement
            int filled = 0;
            for (int pass = 0; pass < 3; pass++)
                for (int iz = 0; iz < nz; iz++)
                    for (int ix = 0; ix < nx; ix++)
                    {
                        if (grid[ix, iz] != 0) continue;
                        int nb = 0;
                        if (ix > 0 && grid[ix - 1, iz] == 1) nb++;
                        if (ix < nx - 1 && grid[ix + 1, iz] == 1) nb++;
                        if (iz > 0 && grid[ix, iz - 1] == 1) nb++;
                        if (iz < nz - 1 && grid[ix, iz + 1] == 1) nb++;
                        if (nb >= 3) { grid[ix, iz] = 1; filled++; }
                    }
            int boxes = 0; float m2 = 0f;
            void Emit(int ix0, int ix1, int r0, int r1)
            {
                float x0 = area.xMin + ix0 * c, x1 = area.xMin + (ix1 + 1) * c, z0 = area.yMin + r0 * c, z1 = area.yMin + (r1 + 1) * c;
                float y0 = _groundY - 0.05f;
                var b = Box("Raised " + label + " " + boxes, _raisedRoot, new Vector3((x0 + x1) / 2f, (y0 + target) / 2f, (z0 + z1) / 2f),
                            new Vector3(x1 - x0, target - y0, z1 - z0), mat != null ? mat : _paveTileMat != null ? _paveTileMat : _raisedMat, collider: true, isStatic: true);
                b.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (_paveTileMat != null) b.GetComponent<MeshFilter>().sharedMesh = SlabMesh(b.transform);   // the city's tiles, lined up
                boxes++; m2 += (x1 - x0) * (z1 - z0);
            }
            // rows of cells; runs of raised cells with the same x span in consecutive rows are merged into one box
            var open = new Dictionary<long, int>();
            for (int iz = 0; iz <= nz; iz++)
            {
                var next = new Dictionary<long, int>();
                if (iz < nz)
                {
                    int runStart = -1;
                    for (int ix = 0; ix <= nx; ix++)
                    {
                        bool r = ix < nx && grid[ix, iz] == 1;
                        if (r && runStart < 0) runStart = ix;
                        if (!r && runStart >= 0)
                        {
                            long key = ((long)runStart << 32) | (uint)(ix - 1);
                            next[key] = open.TryGetValue(key, out int s0) ? s0 : iz;
                            runStart = -1;
                        }
                    }
                }
                foreach (var kv in open) if (!next.ContainsKey(kv.Key)) Emit((int)(kv.Key >> 32), (int)(kv.Key & 0xffffffffL), kv.Value, iz - 1);
                open = next;
            }
            int tested = urbanMesh.Count;
            if (wallTest != null) Object.DestroyImmediate(wallTest);
            Physics.SyncTransforms();
            LayoutLog(string.Format("  raised {0}: {1:F0} m2 in {2} slab(s), top {3:F2} m above the street; {6} hole(s) filled; walls of {4} Urban building mesh(es) tested by line of sight; surface: {5}",
                                    label, m2, boxes, target - _groundY, tested, _paveTileMat != null ? "the city's pavement tiles (" + _paveTileMat.name + ")" : "plain wet grey (no city tile found)", filled));
            return m2;
        }

        /// <summary>Part of an Urban street building, or the box collider made for one ("Building Collider (UB_..)").</summary>
        static bool IsUrbanStreetBuilding(Transform t)
        {
            const string bc = "Building Collider (";
            if (t != null && t.name.StartsWith(bc) && t.name.EndsWith(")"))
            {
                var urban = GameObject.Find("Urban Buildings (street)");
                string b = t.name.Substring(bc.Length, t.name.Length - bc.Length - 1);
                if (urban != null && urban.transform.Find(b) != null) return true;
            }
            for (; t != null; t = t.parent) if (t.name == "Urban Buildings (street)") return true;
            return false;
        }

        // ---------------------------------------------------------------- Stage 10h-2: the slabs wear the city's own pavement
        static Material _paveTileMat;
        static Vector2 _tileUv0, _tileXz0, _tileDuDx, _tileDuDz;

        /// <summary>
        /// Finds the city's pavement tiles (the strip along the south kerb that was already at kerb height), their material
        /// and how their UVs run in world metres (from three samples), so the raised slabs can wear the same tiles, lined up.
        /// </summary>
        static void FindPavementTiles()
        {
            _paveTileMat = null;
            foreach (float x in new[] { -250f, -258f, -290f, -300f })
                foreach (int side in new[] { -1, 1 })
                {
                    float z = KerbZ(x, side) + side * 0.3f;
                    if (!TileHit(x, z, out var h0, out var mat)) continue;
                    if (h0.point.y < _groundY + _paveH - 0.03f) continue;                       // not the pavement level
                    if (!TileHit(x + 0.5f, z, out var hx, out _) || hx.collider != h0.collider) continue;
                    if (!TileHit(x, z + side * 0.5f, out var hz, out _) || hz.collider != h0.collider) continue;
                    var dx = (hx.textureCoord - h0.textureCoord) / 0.5f; var dz = (hz.textureCoord - h0.textureCoord) / (side * 0.5f);
                    if (dx.sqrMagnitude < 1e-6f && dz.sqrMagnitude < 1e-6f) continue;          // no UVs
                    _paveTileMat = mat; _tileUv0 = h0.textureCoord; _tileXz0 = new Vector2(x, z); _tileDuDx = dx; _tileDuDz = dz;
                    LayoutLog(string.Format("pavement tiles: {0} on {1} at x {2:F0} (UV per metre ({3:F3}, {4:F3}) along x, ({5:F3}, {6:F3}) along z)",
                                            mat.name, h0.collider.name, x, dx.x, dx.y, dz.x, dz.y));
                    return;
                }
            LayoutLog("WARNING: pavement tiles: no city pavement with a mesh collider found - the raised slabs stay plain wet grey");
        }

        static bool TileHit(float x, float z, out RaycastHit hit, out Material mat)
        {
            hit = default; mat = null;
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(new Vector3(x, _groundY + GroundProbeHeight, z), Vector3.down, GroundProbeHeight + 1f, ~0, QueryTriggerInteraction.Ignore))
                if (!IsOurs(h.collider.transform) && h.collider.transform.root.name != RaisedRootName && h.point.y > best) { best = h.point.y; hit = h; }
            if (float.IsNegativeInfinity(best) || !(hit.collider is MeshCollider mc) || mc.sharedMesh == null) return false;
            var r = hit.collider.GetComponent<Renderer>(); if (r == null) return false;
            var mesh = mc.sharedMesh; var mats = r.sharedMaterials;
            int sub = 0;
            if (mesh.subMeshCount > 1 && hit.triangleIndex >= 0)
            {
                int tri = hit.triangleIndex * 3;
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var sd = mesh.GetSubMesh(i);
                    if (tri >= sd.indexStart && tri < sd.indexStart + sd.indexCount) { sub = i; break; }
                }
            }
            mat = sub < mats.Length ? mats[sub] : r.sharedMaterial;
            return mat != null;
        }

        static Vector2 TileUV(float x, float z) => _tileUv0 + _tileDuDx * (x - _tileXz0.x) + _tileDuDz * (z - _tileXz0.y);

        /// <summary>A unit box (like the cube primitive) whose UVs follow the city's tiles in world metres.</summary>
        static Mesh SlabMesh(Transform t)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var tris = new List<int>();
            float metre = Mathf.Max(_tileDuDx.magnitude, _tileDuDz.magnitude, 0.01f);           // UV units per metre (for the sides)
            void Face(Vector3 a, Vector3 b, Vector3 c2, Vector3 d, Vector3 normal, bool top)
            {
                int s = v.Count;
                foreach (var p in new[] { a, b, c2, d })
                {
                    v.Add(p); n.Add(normal);
                    Vector3 w = t.TransformPoint(p);
                    if (top) uv.Add(TileUV(w.x, w.z));
                    else uv.Add(new Vector2((Mathf.Abs(normal.x) > 0.5f ? w.z : w.x) * metre, w.y * metre));
                }
                tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            const float h = 0.5f;
            Face(new Vector3(-h, h, -h), new Vector3(-h, h, h), new Vector3(h, h, h), new Vector3(h, h, -h), Vector3.up, true);        // top
            Face(new Vector3(-h, -h, -h), new Vector3(-h, h, -h), new Vector3(h, h, -h), new Vector3(h, -h, -h), Vector3.back, false); // -z
            Face(new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(-h, h, h), new Vector3(-h, -h, h), Vector3.forward, false); // +z
            Face(new Vector3(-h, -h, h), new Vector3(-h, h, h), new Vector3(-h, h, -h), new Vector3(-h, -h, -h), Vector3.left, false); // -x
            Face(new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(h, h, h), new Vector3(h, -h, h), Vector3.right, false);   // +x
            var m = new Mesh { name = "Raised slab (city tiles)" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        /// <summary>
        /// Stage 10g: the flood also covers the start lot (at its raised height, the same water surface), and wherever the
        /// water ends (the far side of the cross streets, behind the lot) it fades out over 8 m instead of a hard edge. Both
        /// are children of the flood plane, so they rise with it.
        /// </summary>
        static void ExtendFloodWater(Transform water, Rect lot)
        {
            Vector3 ls = water.lossyScale, wp = water.position;
            // the plane's own UV mapping, so the textures line up across the seam (as in the strong current)
            var pm = water.GetComponent<MeshFilter>().sharedMesh; var pv = pm.vertices; var puv = pm.uv;
            int ix0 = 0, ix1 = 0, iz0 = 0, iz1 = 0;
            for (int k = 1; k < pv.Length; k++)
            {
                if (pv[k].x < pv[ix0].x) ix0 = k; if (pv[k].x > pv[ix1].x) ix1 = k;
                if (pv[k].z < pv[iz0].z) iz0 = k; if (pv[k].z > pv[iz1].z) iz1 = k;
            }
            float au = (puv[ix1].x - puv[ix0].x) / (pv[ix1].x - pv[ix0].x), bu = puv[ix0].x - au * pv[ix0].x;
            float av = (puv[iz1].y - puv[iz0].y) / (pv[iz1].z - pv[iz0].z), bv = puv[iz0].y - av * pv[iz0].z;
            Vector2 PlaneUV(float x, float z) => new Vector2(au * (x - wp.x) / ls.x + bu, av * (z - wp.z) / ls.z + bv);
            Transform Child(string name)
            {
                var t = new GameObject(name).transform; t.SetParent(water, false);
                t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity;
                t.localScale = new Vector3(1f / ls.x, 1f, 1f / ls.z);                            // children work in metres
                return t;
            }

            // the start lot: a flat piece of the same water, from the street water back to the end of the lot
            var A = Rect.MinMaxRect(_wx0, _wz0, _wx1, _wz1);
            var B = Rect.MinMaxRect(Mathf.Floor(lot.xMin), Mathf.Floor(lot.yMin), _wx1, _wz0);
            {
                var t = Child("Flood Water (start lot)");
                var m = new Mesh { name = "FloodWaterLot" };
                var corners = new[] { new Vector2(B.xMin, B.yMin), new Vector2(B.xMin, B.yMax), new Vector2(B.xMax, B.yMax), new Vector2(B.xMax, B.yMin) };
                var v = new Vector3[4]; var uv = new Vector2[4];
                for (int i = 0; i < 4; i++) { v[i] = new Vector3(corners[i].x - wp.x, 0f, corners[i].y - wp.z); uv[i] = PlaneUV(corners[i].x, corners[i].y); }
                m.vertices = v; m.uv = uv; m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds();
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
                var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = _water; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.gameObject.AddComponent<WaterFlow>();
            }

            // Stage 10h: the edge of the water is a SHORE, not a fade. Before, an 8 m band of a different material (the alpha
            // gradient replaced the water texture, its UVs stretched the ripples, and it did not move) lay round the water:
            // the playtest saw it as square patches of another colour and movement. Now the band is the same water (same
            // material, the plane's own UVs, the same flow) that slopes down ShoreDrop over ShoreWidth, so it runs into
            // the ground where the ground rises above it: a natural, irregular waterline that moves out as the flood rises.
            const float F = ShoreWidth;
            float Dist(Rect r, float x, float z)
            {
                float dx = Mathf.Max(r.xMin - x, 0f, x - r.xMax), dz = Mathf.Max(r.yMin - z, 0f, z - r.yMax);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }
            float gx0 = Mathf.Min(A.xMin, B.xMin) - F, gx1 = Mathf.Max(A.xMax, B.xMax) + F;
            float gz0 = Mathf.Min(A.yMin, B.yMin) - F, gz1 = Mathf.Max(A.yMax, B.yMax) + F;
            const float cellM = 0.5f;
            int nx = Mathf.RoundToInt((gx1 - gx0) / cellM), nz = Mathf.RoundToInt((gz1 - gz0) / cellM);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var index = new Dictionary<int, int>();
            int V(int i, int j)
            {
                int key = j * (nx + 1) + i;
                if (index.TryGetValue(key, out int id)) return id;
                float x = gx0 + i * cellM, z = gz0 + j * cellM;
                float d = Mathf.Min(Dist(A, x, z), Dist(B, x, z));
                float drop = ShoreDrop * Mathf.Clamp01(d / F);
                id = verts.Count; verts.Add(new Vector3((x - wp.x) / ls.x, -drop / ls.y, (z - wp.z) / ls.z)); uvs.Add(PlaneUV(x, z));
                index[key] = id; return id;
            }
            int quads = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float cx = gx0 + (i + 0.5f) * cellM, cz = gz0 + (j + 0.5f) * cellM;
                    if (A.Contains(new Vector2(cx, cz)) || B.Contains(new Vector2(cx, cz))) continue;   // the water itself
                    if (Mathf.Min(Dist(A, cx, cz), Dist(B, cx, cz)) > F + 0.4f) continue;
                    int a0 = V(i, j), a1 = V(i, j + 1), a2 = V(i + 1, j + 1), a3 = V(i + 1, j);
                    tris.AddRange(new[] { a0, a1, a2, a0, a2, a3 }); quads++;
                }
            {
                // a child of the plane, in the plane's own local units (like the strong current), so it rises with it
                var t = new GameObject(ShoreName).transform; t.SetParent(water, false);
                t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                var m = new Mesh { name = "FloodWaterShore", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
                var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = _water; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.gameObject.AddComponent<WaterFlow>();                                  // the same flow as the street water
            }
            LayoutLog(string.Format("flood water (Stage 10h): street x {0:F0}..{1:F0}, z {2:F0}..{3:F0}; start lot x {4:F0}..{5:F0}, z {6:F0}..{7:F0}; shore band {8:F0} m wide sloping {9:F2} m down into the ground ({10:F0} m2, same material, UVs and flow as the street water)",
                                    A.xMin, A.xMax, A.yMin, A.yMax, B.xMin, B.xMax, B.yMin, B.yMax, F, ShoreDrop, quads * cellM * cellM));
        }

        // ---------------------------------------------------------------- Stage 11c: one water surface
        /// <summary>The area covered by the one flood water surface (including its fading edge).</summary>
        static Rect _waterRect;
        const float WaterSouthZ = -26f, WaterNorthZ = 44f, WaterFade = 5f, WaterCell = 2f;

        /// <summary>
        /// Stage 11c (playtest: "use one water surface only"): one flat water mesh over the street, the pavements, the
        /// start lot and the lots and alleys on both sides (x _wx0.._wx1, z WaterSouthZ..WaterNorthZ), at one height (the
        /// WeatherController moves it). Its UVs run 0..1 over the street area (_wx/_wz), so the ripples are the same size
        /// as before; vertex alpha fades its outer WaterFade metres. Ground standing above it hides it; the flood water
        /// shader makes it see-through where it is shallow. No collider. Positioned by the caller at the street centre.
        /// </summary>
        static GameObject BuildFloodWaterMesh(Transform env)
        {
            float x0 = _wx0, x1 = _wx1, z0 = Mathf.Min(WaterSouthZ, _wz0), z1 = Mathf.Max(WaterNorthZ, _wz1);
            _waterRect = Rect.MinMaxRect(x0, z0, x1, z1);
            float cx = (_wx0 + _wx1) / 2f, cz = (_wz0 + _wz1) / 2f;
            int nx = Mathf.CeilToInt((x1 - x0) / WaterCell), nz = Mathf.CeilToInt((z1 - z0) / WaterCell);
            var v = new Vector3[(nx + 1) * (nz + 1)]; var uv = new Vector2[v.Length]; var col = new Color[v.Length];
            var tri = new int[nx * nz * 6];
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = Mathf.Min(x1, x0 + i * WaterCell), z = Mathf.Min(z1, z0 + j * WaterCell);
                    int k = j * (nx + 1) + i;
                    v[k] = new Vector3(x - cx, 0f, z - cz);
                    uv[k] = new Vector2((x - _wx0) / (_wx1 - _wx0), (z - _wz0) / (_wz1 - _wz0));
                    float edge = Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(z - z0, z1 - z));
                    col[k] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / WaterFade)));
                }
            int t = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                    tri[t++] = a; tri[t++] = c; tri[t++] = b; tri[t++] = b; tri[t++] = c; tri[t++] = d;
                }
            var mesh = new Mesh { name = "Flood Water (one surface)", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = v; mesh.uv = uv; mesh.colors = col; mesh.triangles = tri;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = MatDir + "/FloodWaterSurface.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("Flood Water"); go.transform.SetParent(env);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _water;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            LayoutLog(string.Format("FLOOD WATER (Stage 11c): one surface x {0:F0}..{1:F0}, z {2:F0}..{3:F0} ({4} x {5} cells of {6:F0} m), edges fading over {7:F0} m; flood water shader (see-through when shallow, full colour from 0.40 m){8}",
                                    x0, x1, z0, z1, nx, nz, WaterCell, WaterFade,
                                    Shader.Find("FloodResponse/FloodWater") != null ? "" : " - WARNING: shader not found, Standard used"));
            return go;
        }

        const string ShoreName = "Flood Water (shore)";
        const float ShoreWidth = 4f, ShoreDrop = 0.8f;

        /// <summary>The street water plane's UV mapping in world metres: u = x * m.x + m.y, v = z * m.z + m.w.</summary>
        static Vector4 PlaneUvMap(Transform water)
        {
            Vector3 ls = water.lossyScale, wp = water.position;
            var pm = water.GetComponent<MeshFilter>().sharedMesh; var pv = pm.vertices; var puv = pm.uv;
            int ix0 = 0, ix1 = 0, iz0 = 0, iz1 = 0;
            for (int k = 1; k < pv.Length; k++)
            {
                if (pv[k].x < pv[ix0].x) ix0 = k; if (pv[k].x > pv[ix1].x) ix1 = k;
                if (pv[k].z < pv[iz0].z) iz0 = k; if (pv[k].z > pv[iz1].z) iz1 = k;
            }
            float au = (puv[ix1].x - puv[ix0].x) / (pv[ix1].x - pv[ix0].x), bu = puv[ix0].x - au * pv[ix0].x;
            float av = (puv[iz1].y - puv[iz0].y) / (pv[iz1].z - pv[iz0].z), bv = puv[iz0].y - av * pv[iz0].z;
            // u = au * (x - wp.x) / ls.x + bu
            return new Vector4(au / ls.x, bu - au * wp.x / ls.x, av / ls.z, bv - av * wp.z / ls.z);
        }

        /// <summary>
        /// Stage 10h: the shore band must not lie over the lots' own spreading water (two see-through layers = a patch of
        /// another colour): its triangles inside those areas are removed.
        /// </summary>
        static void CutShoreUnder(Transform water, List<Rect> areas)
        {
            var t = water.Find(ShoreName); var mf = t != null ? t.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null || areas.Count == 0) return;
            var m = mf.sharedMesh; var v = m.vertices; var tris = m.triangles; var keep = new List<int>(tris.Length);
            int cut = 0;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 c = t.TransformPoint((v[tris[i]] + v[tris[i + 1]] + v[tris[i + 2]]) / 3f);
                bool inside = false;
                foreach (var r in areas) if (r.Contains(new Vector2(c.x, c.z))) { inside = true; break; }
                if (inside) { cut++; continue; }
                keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
            }
            m.SetTriangles(keep, 0); m.RecalculateBounds();
            LayoutLog(string.Format("  shore band: {0} triangle(s) removed under the lots' spreading water", cut));
        }

        /// <summary>
        /// Time pressure (FloodSpread): every open gap of 2 m or more between the buildings along the mission stretch of the
        /// street (the empty lot beside the pharmacy, alleys) gets water that creeps in from the edge of the street water
        /// when the player is slow. How far back each area goes: street-level ground with no wall or prop (ours excluded)
        /// in the way, up to 10 m. Logs every area.
        /// </summary>
        static void SetupFloodSpread(Transform parent, Transform water)
        {
            Physics.SyncTransforms();
            var root = new GameObject("Flood spread (lots and alleys)"); root.transform.SetParent(parent);
            root.transform.SetPositionAndRotation(new Vector3(0f, water.position.y, 0f), Quaternion.identity);
            var fs = root.AddComponent<FloodSpread>(); fs.water = water;
            float halfZ = water.localScale.z * 5f;                                     // Unity plane: 10 m before scaling
            float zSouth = water.position.z - halfZ, zNorth = water.position.z + halfZ;
            fs.uvMetres = new Vector2(water.localScale.x * 10f, water.localScale.z * 10f);
            // Stage 10h: the street water's own UV mapping (the ripples line up and run the same way), and dry until the
            // street water comes over the kerb (about minute 10)
            fs.uvMap = PlaneUvMap(water);
            fs.kerbY = float.NaN; fs.spreadFrom = 0f;                                   // Stage 11: wet from the start (as in 10f)
            string smPath = MatDir + "/FloodWaterSpread.mat";
            var sm = AssetDatabase.LoadAssetAtPath<Material>(smPath);
            if (sm == null) { sm = new Material(_water); AssetDatabase.CreateAsset(sm, smPath); }
            else { sm.shader = _water.shader; sm.CopyPropertiesFromMaterial(_water); }
            EditorUtility.SetDirty(sm);
            var foam = FoamMaterial();
            var areas = new List<FloodSpread.Area>();
            foreach (int side in new[] { -1, 1 })
            {
                var list = StreetBuildings(side);
                list.Sort((a, b) => a.b.min.x.CompareTo(b.b.min.x));
                float reach = float.NegativeInfinity;                                 // the east end of the buildings so far
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i].b;
                    float gx0 = reach, gx1 = b.min.x;
                    reach = Mathf.Max(reach, b.max.x);
                    if (float.IsNegativeInfinity(gx0) || gx1 - gx0 < 2f) continue;
                    if (gx1 < -315f || gx0 > -245f) continue;                         // the mission stretch of the street only
                    float x0 = gx0 + 0.1f, x1 = gx1 - 0.1f, cx = (x0 + x1) / 2f;
                    float z0 = side > 0 ? zNorth : zSouth;
                    var half = new Vector3(Mathf.Min((x1 - x0) / 2f - 0.2f, 2f), 0.6f, 0.2f);
                    float depth = 0f;
                    for (float d = 0.5f; d <= 18f; d += 0.5f)
                    {
                        float z = z0 + side * d;
                        var g = G(cx, z);
                        if (Mathf.Abs(g.y - _groundY) > 0.4f) break;                  // a step up or down: not the same open ground
                        bool blocked = false;
                        foreach (var c in Physics.OverlapBox(new Vector3(cx, g.y + 1.0f, z), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            if (!IsOurs(c.transform)) { blocked = true; break; }
                        if (blocked) break;
                        depth = d;
                    }
                    string label = (side > 0 ? "north" : "south") + string.Format(" gap x {0:F1}..{1:F1}", x0, x1);
                    if (depth < 1.5f) { LayoutLog("  flood spread: " + label + " skipped (open ground only " + depth.ToString("F1") + " m deep)"); continue; }
                    // the lot's ground: the highest of a few samples in it (the water must cover all of it, ankle deep)
                    float gyLot = float.NegativeInfinity;
                    foreach (float fz in new[] { 0.3f, 0.6f, 0.9f })
                        foreach (float fx in new[] { 0.25f, 0.5f, 0.75f })
                            gyLot = Mathf.Max(gyLot, G(Mathf.Lerp(x0, x1, fx), z0 + side * (2f + (depth - 2f) * fz)).y);
                    var area = new FloodSpread.Area { name = label, x0 = x0, x1 = x1, startZ = z0, depth = depth, dir = side, groundY = gyLot };
                    var surf = new GameObject("Spreading water (" + label + ")"); surf.transform.SetParent(root.transform, false);
                    area.surface = surf.AddComponent<MeshFilter>();
                    var sr = surf.AddComponent<MeshRenderer>(); sr.sharedMaterial = sm; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    surf.AddComponent<WaterFlow>();
                    var edge = new GameObject("Spreading water edge (" + label + ")"); edge.transform.SetParent(root.transform, false);
                    area.edge = edge.AddComponent<MeshFilter>();
                    var er = edge.AddComponent<MeshRenderer>(); er.sharedMaterial = foam; er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    edge.AddComponent<WaterFlow>().flow = new Vector2(0f, 0.3f);
                    areas.Add(area);
                    LayoutLog(string.Format("  flood spread: {0}, {1:F1} m wide, {2:F1} m deep from z {3:F1}, ground {4:F2} m above the street", label, x1 - x0, depth, z0, gyLot - _groundY));
                }
            }
            fs.areas = areas.ToArray();
            var rects = new List<Rect>();
            foreach (var a in areas)
            {
                float za = a.startZ, zb = a.startZ + a.dir * a.depth;
                rects.Add(Rect.MinMaxRect(a.x0, Mathf.Min(za, zb), a.x1, Mathf.Max(za, zb)));
            }
            CutShoreUnder(water, rects);
            LayoutLog(string.Format("flood spread: {0} area(s) beside the street, wet from the start: {1:F2} m rising to {2:F2} m, always below the street water",
                                    areas.Count, fs.startDepth, fs.endDepth));
        }

        /// <summary>Top of the pharmacy doorway step (world y), measured by BuildPharmacyBarrier; NaN when not built.</summary>
        static float _pharmacyStepTop = float.NaN;

        /// <summary>
        /// Measures the raised step in front of a doorway by casting down every 5 cm from the door outwards:
        /// top = height of the step (world y; the pavement height when there is no step), riserD = how far in front of
        /// the wall line its front edge is (Facade.Z distance), doorD = where the recessed door is (Facade.Z distance).
        /// </summary>
        static void MeasureDoorStep(Facade f, float x, float pavementY, out float top, out float riserD, out float doorD)
        {
            doorD = Mathf.Clamp((f.back - f.front) / f.Out, -1.5f, 0f);
            var heights = new List<float>();
            riserD = float.NegativeInfinity;
            for (float d = doorD + 0.05f; d <= 1.0f; d += 0.05f)
            {
                var start = new Vector3(x, pavementY + 0.9f, f.Z(d));
                if (!Physics.Raycast(start, Vector3.down, out var hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float h = hit.point.y - pavementY;
                if (h > 0.04f && h < 0.7f) { heights.Add(hit.point.y); riserD = Mathf.Max(riserD, d); }
            }
            if (heights.Count == 0) { top = pavementY; riserD = 0f; return; }
            heights.Sort();
            top = heights[heights.Count / 2];                                         // median: ignores a door sill or a kerb edge
        }

        /// <summary>
        /// A curved ribbon of flowing water through 4 control points (cubic Bezier, local to parent), 'width' m wide across
        /// local x. Texture repeats along the flow every 0.5 m; vertex alpha fades the sides and the start (where it leaves the
        /// flood surface). EntranceInflow scrolls, fades and surges it.
        /// </summary>
        static Renderer PourRibbon(string name, Transform parent, float width, Vector3[] p, Material mat)
        {
            const int n = 16, nx = 4;
            var pts = new Vector3[n + 1]; float[] dist = new float[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                pts[i] = u * u * u * p[0] + 3f * u * u * t * p[1] + 3f * u * t * t * p[2] + t * t * t * p[3];
                if (i > 0) dist[i] = dist[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
            }
            string meshName = string.Format("PourRibbon_{0:F2}_{1:F2}_{2:F2}_{3:F2}", width, p[3].y, p[3].z, p[0].y).Replace('.', '_').Replace('-', 'm');
            string path = MatDir + "/" + meshName + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                var v = new Vector3[(n + 1) * (nx + 1)]; var uv = new Vector2[v.Length]; var col = new Color[v.Length]; var tris = new int[n * nx * 6];
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= nx; j++)
                    {
                        float a = j / (float)nx; int k = i * (nx + 1) + j;
                        v[k] = pts[i] + new Vector3((a - 0.5f) * width, 0f, 0f);
                        uv[k] = new Vector2(dist[i] / 0.5f, a * width / 0.8f);
                        float side = Mathf.Sin(a * Mathf.PI), startFade = Mathf.Clamp01(i / (n * 0.2f));
                        col[k] = new Color(1f, 1f, 1f, Mathf.Clamp01(side * 1.8f) * startFade);
                    }
                int t2 = 0;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < nx; j++)
                    {
                        int q = i * (nx + 1) + j;
                        tris[t2++] = q; tris[t2++] = q + nx + 1; tris[t2++] = q + 1; tris[t2++] = q + 1; tris[t2++] = q + nx + 1; tris[t2++] = q + nx + 2;
                    }
                mesh = new Mesh { name = meshName, vertices = v, uv = uv, colors = col, triangles = tris };
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        /// <summary>
        /// A flat flowing water surface lying on the ground: starts at localPos and runs 'length' m along local +z (turned
        /// by yaw), 'width' m wide. The texture repeats along the flow (u) every 0.8 m; vertex alpha fades it out towards the
        /// sides and the far end, so it blends into the pavement. EntranceInflow scrolls and fades it.
        /// </summary>
        static Renderer FlowSurface(string name, Transform parent, Vector3 localPos, float yaw, float width, float length, Material mat)
        {
            const int nx = 6, nz = 10;
            string meshName = string.Format("FlowSurface_{0:F2}x{1:F2}", width, length).Replace('.', '_');
            string p = MatDir + "/" + meshName + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (mesh == null)
            {
                var v = new Vector3[(nx + 1) * (nz + 1)]; var uv = new Vector2[v.Length]; var col = new Color[v.Length]; var tris = new int[nx * nz * 6];
                for (int j = 0; j <= nz; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float a = i / (float)nx, b = j / (float)nz;
                        int k = j * (nx + 1) + i;
                        v[k] = new Vector3((a - 0.5f) * width, 0f, b * length);
                        uv[k] = new Vector2(b * length / 0.8f, a * width / 0.8f);
                        float side = Mathf.Sin(a * Mathf.PI), end = 1f - b * b;
                        col[k] = new Color(1f, 1f, 1f, Mathf.Clamp01(side * 1.6f) * end);
                    }
                int t = 0;
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int q = j * (nx + 1) + i;
                        tris[t++] = q; tris[t++] = q + nx + 1; tris[t++] = q + 1; tris[t++] = q + 1; tris[t++] = q + nx + 1; tris[t++] = q + nx + 2;
                    }
                mesh = new Mesh { name = meshName, vertices = v, uv = uv, colors = col, triangles = tris };
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, p);
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        /// <summary>
        /// Muddy flowing water for the pharmacy entrance: a generated tileable ripple texture (brown, slightly lighter
        /// crests) on a light alpha-blended particle shader (cheap on Quest). The colour is set per surface by EntranceInflow.
        /// </summary>
        static Material MuddyWaterSheetMaterial()
        {
            string texPath = MatDir + "/MuddyRipples.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int N = 64;
                tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Muddy ripples", wrapMode = TextureWrapMode.Repeat };
                var px = new Color[N * N];
                float TwoPi = Mathf.PI * 2f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)N, w = y / (float)N;                  // integer frequencies: tiles seamlessly
                        float r = 0.5f * Mathf.Sin(TwoPi * (2f * u + w)) * Mathf.Cos(TwoPi * 3f * w)
                                + 0.35f * Mathf.Sin(TwoPi * (5f * u - 2f * w)) + 0.15f * Mathf.Sin(TwoPi * (9f * u + 4f * w));
                        float crest = Mathf.Clamp01(r * 0.5f + 0.5f);
                        float shade = 0.82f + 0.3f * crest * crest;
                        px[y * N + x] = new Color(shade, shade, shade, Mathf.Clamp01(0.7f + 0.3f * crest));
                    }
                tex.SetPixels(px); tex.Apply(true);
                AssetDatabase.CreateAsset(tex, texPath);
            }
            string matPath = MatDir + "/EntranceMuddyWater.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, matPath); } else m.shader = sh;
            m.mainTexture = tex;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", EntranceInflow.WetColour);
            m.renderQueue = 3003;                                                     // after the street water
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The pile the Civil Defense team dropped on the lot beside the pharmacy: 6 bags in one row on a pallet, in mixed
        /// order (4 filled, 1 torn, 1 empty; the big bags, about 55 cm tall), so the player has to check each one, and a large sign on a post behind the
        /// pallet (readable from 2-3 m, from the street and from the lot).
        /// </summary>
        static void BuildBagPile(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("Sandbag Pile").transform; root.SetParent(parent); root.position = pos;
            Box("Pallet", root, new Vector3(0, 0.07f, 0), new Vector3(5.3f, 0.14f, 1.2f), _palmTrunk);
            var order = new[] { SandbagState.Filled, SandbagState.Torn, SandbagState.Filled, SandbagState.Filled, SandbagState.Empty, SandbagState.Filled };
            const float step = SandbagMesh.BigLength + 0.08f;
            int n = 0;
            for (int i = 0; i < order.Length; i++)
            {
                if (order[i] == SandbagState.Filled) n++;
                string name = order[i] == SandbagState.Filled ? "Sandbag (Filled " + n + ")" : "Sandbag (" + order[i] + ")";
                CreateSandbag(root, name, new Vector3((i - (order.Length - 1) / 2f) * step, 0.3f, 0f), order[i], big: true);
            }
            Box("Sign post", root, new Vector3(0f, 0.9f, -0.8f), new Vector3(0.06f, 1.8f, 0.06f), _metal);
            const string text = "CIVIL DEFENSE - SANDBAGS\nCheck each bag";
            var sign = WorldTextPanel.Create("Label", root, new Vector3(0f, 1.95f, -0.76f), Quaternion.Euler(0, 180, 0), 1.6f, 0.5f, 34, new Color(0.08f, 0.1f, 0.14f, 1f));
            sign.text.alignment = TextAlignmentOptions.Center; sign.text.color = new Color(1f, 0.85f, 0.3f);
            sign.SetText(text);
            // second panel back to back: the sign reads correctly from the street and from the lot (never mirrored)
            var back = WorldTextPanel.Create("Label (back)", root, new Vector3(0f, 1.95f, -0.84f), Quaternion.identity, 1.6f, 0.5f, 34, new Color(0.08f, 0.1f, 0.14f, 1f));
            back.text.alignment = TextAlignmentOptions.Center; back.text.color = new Color(1f, 0.85f, 0.3f);
            back.SetText(text);
            root.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>Turns the crescent halfway between the staging area and straight out to the street.</summary>
        static void AimCrescent(Transform safeRoot, Vector3 stage, Facade f)
        {
            var cr = safeRoot.Find("Pharmacy red crescent"); if (cr == null) return;
            var shape = cr.Find("Crescent"); var light = cr.Find("Crescent light");
            Vector3 toStage = new Vector3(stage.x - cr.position.x, 0f, stage.z - cr.position.z).normalized;
            Vector3 view = (toStage + new Vector3(0f, 0f, f.Out)).normalized;
            if (shape != null) shape.rotation = Quaternion.LookRotation(-view, Vector3.up);
            if (light != null) light.localPosition = view * 0.4f;
            LayoutLog(string.Format("  red crescent turned to face ({0:F2}, {1:F2}), between the staging area and the street", view.x, view.z));
        }

        /// <summary>Railing between two points (x/z), standing on floorY: rails and balusters plus an invisible guard collider.</summary>
        static void Railing(Transform parent, string name, Vector3 a, Vector3 b, float floorY)
        {
            a.y = floorY; b.y = floorY;
            Vector3 d = b - a; float len = d.magnitude; if (len < 0.1f) return;
            var root = new GameObject(name).transform; root.SetParent(parent);
            var rot = Quaternion.LookRotation(d / len, Vector3.up);
            Vector3 mid = (a + b) / 2f;
            foreach (var (n, h) in new[] { ("Top rail", 1.05f), ("Mid rail", 0.55f) })
            {
                var r = Box(n, root, Vector3.zero, new Vector3(0.05f, 0.05f, len), _metal, collider: false);
                r.transform.SetPositionAndRotation(mid + Vector3.up * h, rot);
            }
            var guard = Box("Guard (collider)", root, Vector3.zero, new Vector3(0.06f, 1.1f, len), _metal);
            guard.transform.SetPositionAndRotation(mid + Vector3.up * 0.55f, rot);
            Object.DestroyImmediate(guard.GetComponent<MeshRenderer>());
            int count = Mathf.Max(2, Mathf.CeilToInt(len / 1.0f) + 1);
            for (int i = 0; i < count; i++)
            {
                var post = Box("Baluster", root, Vector3.zero, new Vector3(0.05f, 1.05f, 0.05f), _metal, collider: false);
                post.transform.position = Vector3.Lerp(a, b, i / (float)(count - 1)) + Vector3.up * 0.525f;
            }
        }

        /// <summary>
        /// Plain red crescent (our own shape, not a logo), about 1.1 m tall and 12 cm thick, glowing, on a pole standing on
        /// the terrace, with a red light. 'view' is the direction it faces (it is a solid shape, so it also reads from behind).
        /// </summary>
        static void RedCrescent(Transform parent, Vector3 centre, Vector3 view, float floorY)
        {
            var root = new GameObject("Pharmacy red crescent").transform; root.SetParent(parent); root.position = centre;
            var shape = new GameObject("Crescent"); shape.transform.SetParent(root, false);
            shape.transform.rotation = Quaternion.LookRotation(-view, Vector3.up);       // the front face (local -z) faces 'view'
            shape.AddComponent<MeshFilter>().sharedMesh = CrescentMesh();
            const float scale = 1.5f;                                                        // about 1.65 m tall
            shape.transform.localScale = Vector3.one * scale;
            var r = shape.AddComponent<MeshRenderer>();
            r.sharedMaterial = Emissive("PharmacyRed.mat", new Color(0.92f, 0.08f, 0.1f), 2.6f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            const float R = 0.55f;
            float poleBottom = floorY - centre.y, poleTop = -R * scale + 0.03f;               // from the terrace floor to the crescent's lowest point
            Box("Crescent pole", root, new Vector3(0f, (poleBottom + poleTop) / 2f, 0f), new Vector3(0.07f, poleTop - poleBottom, 0.07f), _metal, collider: false);
            var lg = new GameObject("Crescent light"); lg.transform.SetParent(root, false);
            lg.transform.localPosition = view * 0.4f;
            // small soft glow around the crescent only: the wall is 2 m behind it and stays out of range (keeps its colour)
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.25f, 0.22f); l.range = 1.6f; l.intensity = 0.8f; l.shadows = LightShadows.None;
            LayoutLog(string.Format("  red crescent at x {0:F2}, {1:F2} m above the terrace, facing ({2:F2}, {3:F2})", centre.x, centre.y - floorY, view.x, view.z));
        }

        /// <summary>
        /// Solid crescent: the band between an outer circle (radius 0.55) and an inner circle shifted to the right (radius
        /// 0.47, centre +0.25). Both arcs run from the upper tip round the left to the lower tip; the band between them is
        /// the front and back face, plus the outer and inner side walls. Opening to the right (+x), 0.24 m deep.
        /// </summary>
        static Mesh CrescentMesh()
        {
            const float R = 0.55f, r = 0.47f, d = 0.25f, h = 0.06f; const int n = 40;
            float tx = (R * R - r * r + d * d) / (2f * d), ty = Mathf.Sqrt(R * R - tx * tx);   // the two tips (tx, +-ty)
            float a0 = Mathf.Atan2(ty, tx), b0 = Mathf.Atan2(ty, tx - d);
            var outer = new Vector2[n + 1]; var inner = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float a = a0 + t * (2f * Mathf.PI - 2f * a0), b = b0 + t * (2f * Mathf.PI - 2f * b0);
                outer[i] = new Vector2(R * Mathf.Cos(a), R * Mathf.Sin(a));
                inner[i] = new Vector2(d + r * Mathf.Cos(b), r * Mathf.Sin(b));
            }
            var v = new List<Vector3>(); var tri = new List<int>();
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)   // p0..p3 counter-clockwise seen from the outside
            {
                int k = v.Count; v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                tri.Add(k); tri.Add(k + 2); tri.Add(k + 1); tri.Add(k); tri.Add(k + 3); tri.Add(k + 2);
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 o0 = outer[i], o1 = outer[i + 1], i0 = inner[i], i1 = inner[i + 1];
                Quad(new Vector3(o0.x, o0.y, -h), new Vector3(o1.x, o1.y, -h), new Vector3(i1.x, i1.y, -h), new Vector3(i0.x, i0.y, -h));   // front (-z)
                Quad(new Vector3(i0.x, i0.y, h), new Vector3(i1.x, i1.y, h), new Vector3(o1.x, o1.y, h), new Vector3(o0.x, o0.y, h));       // back (+z)
                Quad(new Vector3(o0.x, o0.y, h), new Vector3(o1.x, o1.y, h), new Vector3(o1.x, o1.y, -h), new Vector3(o0.x, o0.y, -h));     // outer wall
                Quad(new Vector3(i0.x, i0.y, -h), new Vector3(i1.x, i1.y, -h), new Vector3(i1.x, i1.y, h), new Vector3(i0.x, i0.y, h));     // inner wall
            }
            var mesh = new Mesh { name = "Crescent" };
            mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            // which way the triangles face depends on the winding above; make sure the front face points to -z
            var nrm = mesh.normals;
            if (nrm.Length > 0 && nrm[0].z > 0f) { tri.Reverse(); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); }
            string path = MatDir + "/Crescent.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Material Emissive(string file, Color c, float intensity)
        {
            string path = MatDir + "/" + file;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
            m.color = c;
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== staging on the open plaza
        /// <summary>Staging centre: the command post (row of stations along x, readable from the north; vehicle south of it).</summary>
        static Vector3 _stage;

        /// <summary>Highest ground (wide, flat collider) under x/z: props such as benches and bins are skipped.</summary>
        static float FlatGround(float x, float z)
        {
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(new Vector3(x, _groundY + 1.5f, z), Vector3.down, 7.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsOurs(h.collider.transform)) continue;
                var b = h.collider.bounds;
                if (Mathf.Max(b.size.x, b.size.z) < 3f) continue;
                best = Mathf.Max(best, h.point.y);
            }
            return best;
        }

        /// <summary>The first building or large object between the eye and the target (null = clear view).</summary>
        static Collider ViewBlocker(Vector3 eye, Vector3 target)
        {
            Vector3 d = target - eye; float len = d.magnitude;
            var hits = Physics.RaycastAll(eye, d / len, len - 0.6f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (IsOurs(h.collider.transform) || h.point.y < _groundY + 0.4f) continue;   // kerbs and ground
                var b = h.collider.bounds;
                if (IsBuildingHit(h.collider) || Mathf.Max(b.size.x, b.size.z) > 3f || b.size.y > 2.5f) return h.collider;
            }
            return null;
        }

        /// <summary>Row direction (situation console at -3.8 u, alert board at +7.6 u) and the side the stations are read from.</summary>
        static Vector3 _stageU = Vector3.right, _stageN = Vector3.forward;

        // staging footprint in row coordinates: a along u (cones to the alert board), b along n (vehicle to spawn)
        const float FootA0 = -10f, FootA1 = 10.5f, FootB0 = -6.6f, FootB1 = 4f;

        static Vector3 StageP(Vector3 c, Vector3 u, Vector3 n, float a, float b) => c + u * a + n * b;

        static Rect StageFootprint()
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (float a in new[] { FootA0, FootA1 })
                foreach (float b in new[] { FootB0, FootB1 })
                {
                    var p = StageP(_stage, _stageU, _stageN, a, b);
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                }
            return Rect.MinMaxRect(x0, z0, x1, z1);
        }

        /// <summary>
        /// The staging area is fixed (chosen by the user, round 1d): the empty raised lot at the corner east of the shop
        /// block, beside the tall corner building. Row of stations along x (situation console at the west end), read from
        /// the north, the vehicle parked south of it. Logs what the situation console can see from there.
        /// </summary>
        const float StageFixedX = -224.6f, StageFixedZ = -12.0f;

        static void PlaceStaging(Vector3 car, Vector3 board, Vector3 drain)
        {
            _stageU = Vector3.right; _stageN = Vector3.forward;
            float y = FlatGround(StageFixedX, StageFixedZ);
            _stage = new Vector3(StageFixedX, float.IsNegativeInfinity(y) ? _groundY : y, StageFixedZ);
            var sb = new System.Text.StringBuilder();
            var e = StageP(_stage, _stageU, _stageN, -3.8f, 1.0f); e.y = _stage.y + 1.65f;
            var targets = new[] { car, board, drain }; var names = new[] { "car", "board", "drain" };
            for (int i = 0; i < targets.Length; i++)
            {
                var blk = ViewBlocker(e, targets[i]);
                sb.Append(string.Format("  {0} {1:F0} m {2}", names[i], Vector3.Distance(e, targets[i]), blk == null ? "clear" : "behind " + blk.name));
            }
            LayoutLog(string.Format("staging (fixed): x {0:F1}, z {1:F1}, ground {2:F2} m above the street; from the situation console:{3}",
                                    _stage.x, _stage.z, _stage.y - _groundY, sb));
        }

        // ================================================================== Stage 10d/10e: the staging area at the old start point
        /// <summary>Where the player starts (in front of the table), set by PlaceStartTable.</summary>
        static Vector3 _spawnAt; static Quaternion _spawnFacing; static bool _spawnSet;

        /// <summary>The start lot's layout (Stage 10f): the tall building's east wall, the lot front and the table spot.</summary>
        static float _lotWallX, _lotFrontZ; static Vector3 _tableNominal;

        /// <summary>
        /// The vehicles of the staging area at the old start point (Stage 10f, the user's sketch), built first so Abu Fahad's
        /// route and then the table can be placed around them. Measured: the tall building's east wall (W, a ray west from
        /// the lot) and the lot front (F, where the street water ends, z StreetZ - 13.5). Along the lot front, about 2.5 m in
        /// from the pavement (Abu Fahad's line runs between):
        ///   the table (W + 1.4 m .. + 5.2 m) and the alert board beside it (PlaceStartTable);
        ///   the Civil Defense truck, back to the street (lifebuoy on its back, BuildLifebuoy), 1.5 m east of the board;
        ///   the ambulance beside it, back to the street, its rear step facing the street (Abu Fahad's seat), the paramedic
        ///   on its east side.
        /// Returns the rear step and the bodies of the two vehicles.
        /// </summary>
        static (Transform seat, Bounds truck, Bounds amb) BuildStartVehicles(Transform st, Systems s)
        {
            float gy = _stage.y;
            float F = StreetZ - 13.5f;
            float W = _stage.x - 11f; bool wallFound = false;
            {
                var hits = Physics.RaycastAll(new Vector3(_stage.x, _groundY + 1.3f, F - 4f), Vector3.left, 20f, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits) if (IsBuildingHit(h.collider)) { W = h.point.x; wallFound = true; break; }
            }
            if (!wallFound) LayoutLog(string.Format("WARNING: staging: no building wall found west of the lot; assuming x {0:F1}", W));
            _lotWallX = W; _lotFrontZ = F;
            _tableNominal = new Vector3(W + 3.3f, gy, F - 2.8f);                         // table W+1.4..W+5.2, front panel 2.4 m from F

            const float truckLen = 6.2f, ambLen = 5.5f;
            float truckX = W + 3.3f + 3.3f + 1.05f + 1.5f + 1.2f;                         // east of the board (+1.5 m gap)
            float ambX = truckX + 1.2f + 1.6f + 1.15f;                                    // 1.6 m between the two vehicles
            var truckC = G(truckX, F - 2.5f - truckLen / 2f);                            // back (north end) 2.5 m in from F
            var ambC = G(ambX, F - 2.8f - ambLen / 2f);                                  // rear 2.8 m in from F (room for the step)
            Section("vehicle", () =>
            {
                StagingVehicle(st, s, "Civil Defense Vehicle", truckC, truckLen, new Color(0.78f, 0.08f, 0.06f), "CD_", "CIVIL DEFENSE  -  الدفاع المدني", false);
                var v = st.Find("Civil Defense Vehicle"); if (v != null) v.RotateAround(truckC, Vector3.up, 180f);   // back to the street
            });
            Section("ambulance", () =>
            {
                StagingVehicle(st, s, "Ambulance", ambC, ambLen, new Color(0.93f, 0.93f, 0.9f), "AMB_", "AMBULANCE  -  إسعاف", true);
                var v = st.Find("Ambulance"); if (v != null) v.RotateAround(ambC, Vector3.up, 180f);                // rear to the street
            });
            Physics.SyncTransforms();
            var tv = st.Find("Civil Defense Vehicle"); var av = st.Find("Ambulance");
            Bounds tb = tv != null ? VehicleBodyBounds(tv) : new Bounds(truckC, new Vector3(2.4f, 2.3f, truckLen));
            Bounds amb = av != null ? VehicleBodyBounds(av) : new Bounds(ambC, new Vector3(2.3f, 2.5f, ambLen));

            // Abu Fahad's place: the ambulance's rear step, facing the street
            var seat = new GameObject("Ambulance Rear Step (Abu Fahad)").transform; seat.SetParent(st);
            seat.position = G(amb.center.x, amb.max.z + 0.32f); seat.rotation = Quaternion.LookRotation(Vector3.forward);
            var step = Box("Ambulance rear step", st, Vector3.zero, new Vector3(1.2f, 0.42f, 0.4f), _metal);
            step.transform.position = seat.position - seat.forward * 0.28f + Vector3.up * 0.21f;
            // the paramedic beside the step, on the east side (away from the truck)
            Section("paramedic", () => BuildParamedic(st, G(amb.max.x + 0.6f, amb.max.z - 0.3f), seat.position));

            foreach (var (vName, vb) in new[] { ("truck", tb), ("ambulance", amb) })
            {
                float worst = 0f;
                foreach (var corner in new[] { new Vector2(vb.min.x, vb.min.z), new Vector2(vb.min.x, vb.max.z), new Vector2(vb.max.x, vb.min.z), new Vector2(vb.max.x, vb.max.z) })
                    worst = Mathf.Max(worst, Mathf.Abs(G(corner.x, corner.y).y - gy));
                if (worst > 0.3f) LayoutLog(string.Format("WARNING: staging: a corner of the {0} stands {1:F2} m off the lot height", vName, worst));
            }
            LayoutLog(string.Format("STAGING (old start point, Stage 10f): building wall x {0:F1}, lot front z {1:F1}; truck x {2:F1}..{3:F1}, z {4:F1}..{5:F1} (back to the street); ambulance x {6:F1}..{7:F1}, z {8:F1}..{9:F1}; rear step x {10:F1}, z {11:F1} ({12:F1} m in from the lot front)",
                                    W, F, tb.min.x, tb.max.x, tb.min.z, tb.max.z, amb.min.x, amb.max.x, amb.min.z, amb.max.z, seat.position.x, seat.position.z, F - seat.position.z));
            return (seat, tb, amb);
        }

        /// <summary>
        /// Stage 10f (the user's sketch): the one table (START / RESTART / results + situation console, read from the north)
        /// near the old corner, 1.4 m from the tall building's wall and about 2.5 m in from the pavement, the alert board right
        /// beside it (east), the spawn in front of the table (1 m towards the board). The table may move by up to 1 m (east
        /// or further in) if that clears its view of the car, the shop board and the drain, or if something stands there.
        /// </summary>
        static void PlaceStartTable(Transform st, EscortRoute route, Bounds truckB, Bounds ambB, Vector3 carT, Vector3 boardT, Vector3 drainT)
        {
            float gy = _stage.y;
            var targets = new[] { carT, boardT, drainT }; var names = new[] { "car", "board", "drain" };
            var pts = route != null && route.points != null ? route.points : new Vector3[0];
            float DistRoute(Vector3 p)
            {
                float best = float.MaxValue;
                for (int i = 1; i < pts.Length; i++)
                {
                    Vector2 a = new Vector2(pts[i - 1].x, pts[i - 1].z), ab = new Vector2(pts[i].x, pts[i].z) - a, ap = new Vector2(p.x, p.z) - a;
                    float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
                    best = Mathf.Min(best, (ap - ab * t).magnitude);
                }
                return best;
            }
            bool Solid(Vector3 c, Vector3 half)
            {
                foreach (var col in Physics.OverlapBox(c, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool staging = false;
                    for (var t = col.transform; t != null; t = t.parent) if (t.name == "[Staging]") { staging = true; break; }
                    if (staging || !IsOurs(col.transform)) return true;
                }
                return false;
            }

            Vector3 N = _tableNominal, best = N; int bestBlocked = int.MaxValue; float bestOff = float.MaxValue;
            for (float dx = 0f; dx <= 1.0f; dx += 0.25f)
                for (float dz = 0f; dz >= -1.0f; dz -= 0.25f)
                {
                    var T = new Vector3(N.x + dx, gy, N.z + dz);
                    if (Solid(T + Vector3.up * 1.2f, new Vector3(StartTableHalfWidth + 0.1f, 0.9f, 0.45f))) continue;   // Stage 13: one table, no board
                    var eye = new Vector3(T.x, gy + 1.65f, T.z + 1.0f);
                    int blocked = 0; foreach (var t in targets) if (ViewBlocker(eye, t) != null) blocked++;
                    float off = dx + Mathf.Abs(dz);
                    if (blocked < bestBlocked || (blocked == bestBlocked && off < bestOff)) { bestBlocked = blocked; bestOff = off; best = T; }
                }
            if (bestBlocked == int.MaxValue) LayoutLog("WARNING: staging table: something stands on the table spot (all nudges tried); placed at the sketch spot anyway");
            Vector3 Tf = best;
            Section("staging table", () =>
            {
                BuildStartTable(st, G(Tf.x, Tf.z));                                 // Stage 13 (Reem): one table, one screen
                var skirt = Box("Staging table (front panel)", st, Vector3.zero, new Vector3(StartTableHalfWidth * 2f - 0.05f, 0.9f, 0.04f), _metal);
                skirt.transform.position = G(Tf.x, Tf.z + 0.37f, 0.5f);
            });
            // flat on the ground in front of the table, readable from the spawn (the top of the text away from the player)
            Sign(st, "Staging floor", G(Tf.x, Tf.z + 1.3f, 0.012f), Quaternion.Euler(90f, 180f, 0f), "CIVIL DEFENSE  -  STAGING AREA", 3.2f, 0.5f);
            // Stage 10h-2: once the flood covers the lot the sign is under the water - drawn before the (see-through) water,
            // so the water lies over it instead of the sign showing on top
            var floorSign = st.Find("Staging floor");
            if (floorSign != null)
            {
                foreach (var signR in floorSign.GetComponentsInChildren<Renderer>(true)) signR.sortingOrder = -10;
                foreach (var cv in floorSign.GetComponentsInChildren<Canvas>(true)) cv.sortingOrder = -10;
            }
            // the spawn (and the RESTART spot): 2 m in front of the table's middle, looking straight at its screen
            var sp = G(Tf.x, Tf.z + 2.0f, 0.05f);
            Vector3 look = new Vector3(0f, 0f, Tf.z - sp.z);
            _spawnAt = sp; _spawnFacing = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.back); _spawnSet = true;

            var e = new Vector3(Tf.x, gy + 1.65f, Tf.z + 1.0f);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < targets.Length; i++)
            {
                var blk = ViewBlocker(e, targets[i]);
                sb.Append(string.Format("  {0} {1:F0} m {2}", names[i], Vector3.Distance(e, targets[i]), blk == null ? "clear" : "BLOCKED by " + blk.name));
            }
            float buoyX = truckB.center.x + 0.35f, buoyZ = truckB.max.z + 0.12f;
            LayoutLog(string.Format("staging table (Stage 13: one table, {12:F1} m wide, no alert board; sketch spot{0}): x {1:F1}, z {2:F1} ({3:F1} m from the building wall, front panel {4:F1} m in from the lot front); spawn / restart spot x {5:F1}, z {6:F1}; from Abu Fahad's line: table front {7:F1} m, truck back {8:F1} m; lifebuoy {9:F1} m from the rear step; view:{10}{11}",
                                    (Tf - N).sqrMagnitude > 0.001f ? string.Format(", moved {0:F2} m east and {1:F2} m in", Tf.x - N.x, N.z - Tf.z) : "",
                                    Tf.x, Tf.z, Tf.x - StartTableHalfWidth - _lotWallX, _lotFrontZ - (Tf.z + 0.37f), sp.x, sp.z,
                                    DistRoute(new Vector3(Tf.x, gy, Tf.z + 0.4f)), DistRoute(new Vector3(truckB.center.x, gy, truckB.max.z)),
                                    new Vector2(buoyX - ambB.center.x, buoyZ - (ambB.max.z + 0.32f)).magnitude, sb, "", StartTableHalfWidth * 2f));
        }

        /// <summary>World bounds of a staging vehicle's body (the model, or the fallback box), without its labels.</summary>
        static Bounds VehicleBodyBounds(Transform veh)
        {
            var model = veh.Find("Vehicle scale/Vehicle (model)") ?? veh.Find("Vehicle (model)");
            var body = model != null ? model : veh.Find("Body");
            return ArtLibrary.RendererBounds((body != null ? body : veh).gameObject);
        }

        /// <summary>
        /// Abu Fahad's walk (Stage 10e, no cones, no street crossing): from his shop door along the pavement NEXT TO THE
        /// HOUSES on his side of the street to the start point, then into the lot to the ambulance's rear step.
        /// The house fronts are measured every metre (a ray from the south kerb towards the houses, 1.3 m up; only building
        /// surfaces within 10 m of the kerb count); the walking line is 1.2 m in front of them, joined smoothly across gaps
        /// between houses. The way into the lot is the clearest one nearest to the ambulance (every 0.5 m nothing solid
        /// 0.5..1.5 m up, no step over 0.45 m). Points: door, the house line (corners only), the end of the line, the turn
        /// into the lot, in front of the rear step, the rear step. Built before the table, which keeps clear of it.
        /// </summary>
        static EscortRoute BuildEscortRoute(Transform env, ShopLayout shop, Transform seat)
        {
            var root = new GameObject("Abu Fahad Route").transform; root.SetParent(env);
            var f = shop.f;
            Vector3 approach = G(seat.position.x + seat.forward.x * 0.9f, seat.position.z + seat.forward.z * 0.9f);
            const float off = 1.2f, reach = 10f;

            bool Blocked(Vector3 p)
            {
                foreach (var c in Physics.OverlapBox(new Vector3(p.x, p.y + 1.0f, p.z), new Vector3(0.35f, 0.5f, 0.35f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool staging = false;
                    for (var t = c.transform; t != null; t = t.parent) if (t.name == "[Staging]") { staging = true; break; }
                    if (staging || !IsOurs(c.transform)) return true;
                }
                return false;
            }
            bool Clear(Vector3 a, Vector3 b)
            {
                float len = new Vector2(b.x - a.x, b.z - a.z).magnitude; int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.5f));
                Vector3 prev = G(a.x, a.z);
                for (int i = 1; i <= n; i++)
                {
                    var p = G(Mathf.Lerp(a.x, b.x, i / (float)n), Mathf.Lerp(a.z, b.z, i / (float)n));
                    if (Mathf.Abs(p.y - prev.y) > 0.45f || (i < n && Blocked(p))) return false;
                    prev = p;
                }
                return true;
            }

            // the house fronts, every metre from the door to the ambulance
            float x0 = shop.doorX, x1 = approach.x;
            int N = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(x1 - x0)));
            var xs = new float[N + 1]; var face = new float[N + 1]; var has = new bool[N + 1];
            int found = 0;
            for (int i = 0; i <= N; i++)
            {
                float x = Mathf.Lerp(x0, x1, i / (float)N); xs[i] = x;
                float kz = KerbZ(x, -1);
                var hits = Physics.RaycastAll(new Vector3(x, _groundY + 1.3f, kz - 0.3f), Vector3.back, reach, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits) if (IsBuildingHit(h.collider)) { face[i] = h.point.z; has[i] = true; found++; break; }
            }
            var lineZ = new float[N + 1];
            if (found == 0)
            {
                for (int i = 0; i <= N; i++) lineZ[i] = KerbZ(xs[i], -1) - 1.6f;
                LayoutLog("WARNING: Abu Fahad route: no house fronts found within 10 m of the south kerb - walking line on the kerb pavement");
            }
            else
            {
                // gaps between houses: joined straight between the fronts on both sides (the ends keep the nearest front)
                for (int i = 0; i <= N; i++)
                {
                    if (has[i]) { lineZ[i] = face[i] + off; continue; }
                    int a = i - 1; while (a >= 0 && !has[a]) a--;
                    int b = i + 1; while (b <= N && !has[b]) b++;
                    float za = a >= 0 ? face[a] : face[b], zb = b <= N ? face[b] : face[a];
                    float t = a >= 0 && b <= N ? (i - a) / (float)(b - a) : 0f;
                    lineZ[i] = Mathf.Lerp(za, zb, t) + off;
                }
                // smooth single-metre jumps (door recesses, pillars)
                var sm = (float[])lineZ.Clone();
                for (int i = 1; i < N; i++) sm[i] = (lineZ[i - 1] + lineZ[i] + lineZ[i + 1]) / 3f;
                lineZ = sm;
            }

            // the way into the lot: nearest to the ambulance first, then further west
            int end = N; float xe = float.NaN;
            for (int k = N; k >= 0 && k >= N - 28; k--)
            {
                var top = G(xs[k], lineZ[k]); var turn = G(xs[k], approach.z);
                if (Clear(top, turn) && Clear(turn, approach)) { end = k; xe = xs[k]; break; }
            }
            if (float.IsNaN(xe)) { end = N; xe = xs[N]; LayoutLog("WARNING: Abu Fahad route: no clear way from the house line into the start point found; going straight in at x " + xe.ToString("F1")); }

            // Stage 11b (user): one straight raised path parallel to the street, on the street side of the walls, utility
            // boxes and stairs, from the shop door to the turn into the start lot; Abu Fahad walks along its middle
            float pathZ = float.NaN;
            Section("abu fahad path", () => pathZ = BuildRoutePath(xs, lineZ, off, shop, xe));
            Physics.SyncTransforms();
            var pts = new List<Vector3> { G(shop.doorX, f.Z(0.55f)) };                // Abu Fahad at his door (on the link)
            if (!float.IsNaN(pathZ))
            {
                pts.Add(G(shop.doorX, pathZ));                                           // onto the path
                pts.Add(G(xe, pathZ));                                                   // along it, straight
                for (int i = 0; i <= end; i++) lineZ[i] = pathZ;                         // (for the log below)
                if (!Clear(G(xe, pathZ), G(xe, approach.z)))
                    LayoutLog(string.Format("WARNING: Abu Fahad route: something stands between the path end (x {0:F1}, z {1:F1}) and the start point", xe, pathZ));
            }
            else
                for (int i = 0; i <= end; i++)
                {
                    bool corner = i == 0 || i == end ||
                                  Mathf.Abs((lineZ[i + 1] - lineZ[i]) - (lineZ[i] - lineZ[i - 1])) > 0.05f;
                    if (corner) pts.Add(G(xs[i], lineZ[i]));
                }
            pts.Add(G(xe, approach.z));                                                  // into the start point
            pts.Add(approach);
            pts.Add(seat.position);
            var route = root.gameObject.AddComponent<EscortRoute>();
            route.points = pts.ToArray(); route.seat = seat;

            // log: the line, how much of it is in the shallow street water, what stands on it (he walks past it)
            float wet = 0f, zmin = float.MaxValue, zmax = float.MinValue; var along = new List<string>();
            for (int i = 0; i <= end; i++)
            {
                zmin = Mathf.Min(zmin, lineZ[i]); zmax = Mathf.Max(zmax, lineZ[i]);
                if (i > 0 && lineZ[i] > StreetZ - 13f) wet += Mathf.Abs(xs[i] - xs[i - 1]);
                var p = G(xs[i], lineZ[i]);
                foreach (var c in Physics.OverlapBox(new Vector3(p.x, p.y + 1.0f, p.z), new Vector3(0.25f, 0.5f, 0.25f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    if (!IsOurs(c.transform) && along.Count < 6 && !along.Contains(c.name)) along.Add(c.name);
            }
            LayoutLog(string.Format("Abu Fahad route (next to the houses): door x {0:F1} -> {1} ({2} of {3} metres of house front measured, z {4:F1}..{5:F1}) -> into the start point at x {6:F1} -> rear step; {7:F0} m, {8} points, about {9:F0} m in the shallow street water, no street crossing{10}",
                                    shop.doorX, float.IsNaN(pathZ) ? "house line " + off.ToString("F1") + " m in front of the fronts" : "along the middle of the raised path", found, N + 1, zmin, zmax, xe, route.Length, pts.Count, wet,
                                    along.Count > 0 ? "; on the line: " + string.Join(", ", along) : ""));
            return route;
        }

        /// <summary>
        /// Removes every loose city prop (shopping carts, bins, crates, benches, small trees...) standing in the area,
        /// whatever its name: anything small (under 3 m across, 0.15..8 m high) standing on the ground that is not a
        /// building part and not ours. The name-based ClearCityClutter keeps anything called "shop..." (a shopping cart).
        /// </summary>
        static int ClearLotProps(Rect area)
        {
            int removed = 0;
            var names = new List<string>();
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("[") || root.name == RaisedRootName) continue;          // Stage 10g: the raised pavement stays
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var b = r.bounds;
                    if (!area.Contains(new Vector2(b.center.x, b.center.z))) continue;
                    if (Mathf.Max(b.size.x, b.size.z) >= 3f || b.size.y < 0.15f || b.size.y > 8f) continue;
                    if (b.min.y > _groundY + 1.5f) continue;                             // signs, balconies, ACs up on walls
                    // a "shopping cart" is a prop even though its name contains "shop" (a building word)
                    if (!IsCartProp(r.transform))
                    {
                        if (IsBuildingPart(r.transform)) continue;
                        // Stage 10e: never a small piece of a building model (the tall building beside the start lot)
                        bool inBuilding = false;
                        for (var a = r.transform; a != null; a = a.parent) if (a.name.ToLowerInvariant().Contains("building")) { inBuilding = true; break; }
                        if (inBuilding) continue;
                        bool building = false;
                        foreach (var c in r.GetComponentsInParent<Collider>(true)) if (IsBuildingHit(c)) { building = true; break; }
                        if (building) continue;
                    }
                    // the whole prop: the top-most parent that is still small
                    Transform top = r.transform;
                    while (top.parent != null && top.parent.parent != null)
                    {
                        var pb = new Bounds(top.parent.position, Vector3.zero); bool first = true;
                        foreach (var cr in top.parent.GetComponentsInChildren<Renderer>(true)) { if (first) { pb = cr.bounds; first = false; } else pb.Encapsulate(cr.bounds); }
                        if (Mathf.Max(pb.size.x, pb.size.z) >= 3f || pb.size.y > 8f) break;
                        top = top.parent;
                    }
                    if (names.Count < 12) names.Add(top.name);
                    Object.DestroyImmediate(top.gameObject); removed++;
                }
            }
            if (removed > 0) LayoutLog("  lot props removed: " + string.Join(", ", names) + (removed > names.Count ? ", ..." : ""));
            return removed;
        }

        /// <summary>True if the object or one of its parents is a cart or trolley (shopping cart, hand cart...).</summary>
        static bool IsCartProp(Transform t)
        {
            for (var c = t; c != null; c = c.parent)
            {
                string n = c.name.ToLowerInvariant();
                if (n.Contains("cart") || n.Contains("trolley") || n.Contains("trolly")) return true;
            }
            return false;
        }

        /// <summary>
        /// A staging vehicle from the car models (the SUV), scaled to the given length, long side along z, tinted, with a
        /// beacon bar and lights (they flash with the siren) and a label on the back and on the side facing the lot centre.
        /// The ambulance gets red and blue lights and a small red crescent.
        /// </summary>
        static Bounds StagingVehicle(Transform st, Systems s, string name, Vector3 centre, float length, Color body, string tag, string label, bool ambulance)
        {
            var root = new GameObject(name).transform; root.SetParent(st); root.position = centre;
            // Stage 10b: the SUV model is stretched to a vehicle size (not a uniform scale: a 6 m SUV would be 3 m wide).
            // A wrapper without rotation takes the scale, so it works on the world axes whatever the model's own rotation.
            float width = ambulance ? 2.3f : 2.4f, height = ambulance ? 2.5f : 2.3f;
            var scaler = new GameObject("Vehicle scale").transform; scaler.SetParent(root, false);
            var model = ArtLibrary.Place(scaler, centre, 0f, 2.3f, 1, true, "Vehicle (model)", "suv", "cop", "normalcar1");
            float halfW = width / 2f, halfL = length / 2f, top = height;
            Bounds vb = new Bounds(centre + Vector3.up * height / 2f, new Vector3(width, height, length));
            if (model != null)
            {
                var b = ArtLibrary.RendererBounds(model);
                if (b.size.x > b.size.z) { model.transform.RotateAround(centre, Vector3.up, 90f); b = ArtLibrary.RendererBounds(model); }
                scaler.localScale = new Vector3(width / Mathf.Max(0.3f, b.size.x), height / Mathf.Max(0.3f, b.size.y), length / Mathf.Max(0.5f, b.size.z));
                b = ArtLibrary.RendererBounds(model);
                scaler.position += new Vector3(centre.x - b.center.x, centre.y - b.min.y, centre.z - b.center.z);
                b = ArtLibrary.RendererBounds(model);
                halfW = b.extents.x; halfL = b.extents.z; top = b.max.y - centre.y; vb = b;
                TintVehicle(model, body, tag);
                LayoutLog(string.Format("  {0}: {1:F1} m long, {2:F1} m wide, {3:F1} m high", name, b.size.z, b.size.x, b.size.y));
            }
            else
            {
                Box("Body", root, new Vector3(0f, height / 2f, 0f), new Vector3(width, height, length), _vehicle);
                LayoutLog("WARNING: " + name + ": no car model found, a box is used");
            }
            Box("Beacon bar", root, new Vector3(0f, top + 0.08f, -halfL * 0.35f), new Vector3(1.3f, 0.16f, 0.35f), _orange, collider: false);
            var colors = ambulance ? new[] { new Color(1f, 0.1f, 0.1f), new Color(0.15f, 0.35f, 1f) } : new[] { new Color(1f, 0.45f, 0.05f), new Color(1f, 0.45f, 0.05f) };
            for (int i = 0; i < 2; i++)
            {
                var lg = new GameObject("Beacon Light"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(i == 0 ? -0.5f : 0.5f, top + 0.4f, -halfL * 0.35f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = colors[i]; l.range = 9f; l.intensity = 1.8f; l.shadows = LightShadows.None;
                s.Beacons.Add(l);
            }
            if (!ambulance && s.Siren == null) s.Siren = root.gameObject.AddComponent<SirenController>();
            // labels: on the back (read from the table side, the south) and on the side facing the middle of the lot
            // labels on the body, from the vehicle's real height: on the back (read from the table side, the south) - low,
            // under the lifebuoy on the truck - and on the side facing the middle of the lot
            float backY = ambulance ? top * 0.55f : top * 0.3f, sideY = top * 0.5f;
            Sign(root, "Vehicle label (back)", new Vector3(0f, backY, -halfL - 0.03f), Quaternion.identity, label, Mathf.Min(2.2f, halfW * 2f - 0.1f), 0.3f);
            float side = ambulance ? -1f : 1f;                                          // truck: east side, ambulance: west side
            Sign(root, "Vehicle label (side)", new Vector3(side * (halfW + 0.03f), sideY, 0f), Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f), label,
                 Mathf.Min(3.0f, halfL * 2f - 0.6f), 0.34f);
            if (ambulance)
            {
                var mesh = CrescentMesh();
                if (mesh != null)
                    foreach (var (n, p, r) in new[] { ("Ambulance crescent (back)", new Vector3(0f, top * 0.8f, -halfL - 0.05f), Quaternion.identity),
                                                       ("Ambulance crescent (side)", new Vector3(side * (halfW + 0.05f), top * 0.78f, halfL * 0.3f), Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f)) })
                    {
                        var c = new GameObject(n); c.transform.SetParent(root, false); c.transform.localPosition = p; c.transform.localRotation = r;
                        c.transform.localScale = Vector3.one * 0.32f;
                        c.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = c.AddComponent<MeshRenderer>(); mr.sharedMaterial = Emissive("AmbulanceRed.mat", new Color(0.92f, 0.08f, 0.1f), 1.6f);
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
            }
            return vb;
        }

        /// <summary>The ambulance crew: a paramedic (Rocketbox Female_Adult_14) standing beside the rear step, idle.</summary>
        static void BuildParamedic(Transform st, Vector3 pos, Vector3 lookAt)
        {
            Vector3 look = lookAt - pos; look.y = 0f;
            float yaw = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look).eulerAngles.y : 0f;
            var root = new GameObject("Paramedic").transform; root.SetParent(st); root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var model = ArtLibrary.Place(root, pos, 0f, 1.68f, 1, false, "Paramedic (model)", true, "female_adult_14");
            if (model == null) { LayoutLog("WARNING: paramedic model Female_Adult_14 not found"); return; }
            model.transform.localRotation = Quaternion.identity;
            FixRocketboxMaterials(model);
            SetupClipAnimator(model, "Rocketbox_Paramedic", "f_idle_neutral_01", "f_walk_neutral");
            var cap = root.gameObject.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0f, 0.9f, 0f); cap.height = 1.8f; cap.radius = 0.3f;
            LayoutLog(string.Format("  paramedic beside the ambulance at x {0:F1}, z {1:F1}", pos.x, pos.z));
        }

        /// <summary>
        /// The staging lot's ground is part of a neighbouring building's model, so its material cannot be swapped without
        /// darkening the building too. Instead a thin wet film lies on it: a mesh made of 1 m cells that follows the lot
        /// exactly (flood fill from the staging centre over ground at the same height, so it stops at the kerbs and walls),
        /// a dark, see-through, glossy layer: the lot reads darker and shiny but stays clearly higher and drier than the
        /// flooded street.
        /// </summary>
        static void WetLotFilm(Transform parent, Vector3 centre, Rect flooded)
        {
            _filmKeys.Clear();
            float y0 = FlatGround(centre.x, centre.z);
            if (float.IsNegativeInfinity(y0)) { LayoutLog("WARNING: wet staging film: no ground at the staging centre"); return; }
            const float cell = 1f; const int maxR = 28;
            var cells = new HashSet<Vector2Int>(); var heights = new Dictionary<Vector2Int, float>();
            var queue = new Queue<Vector2Int>(); queue.Enqueue(Vector2Int.zero);
            while (queue.Count > 0 && cells.Count < 2500)
            {
                var c = queue.Dequeue();
                if (cells.Contains(c) || Mathf.Abs(c.x) > maxR || Mathf.Abs(c.y) > maxR) continue;
                float px = centre.x + c.x * cell, pz = centre.z + c.y * cell;
                if (flooded.Contains(new Vector2(px, pz))) continue;                              // never into the flooded street
                float y = FlatGround(px, pz);
                if (float.IsNegativeInfinity(y) || Mathf.Abs(y - y0) > 0.06f) continue;          // off the lot (kerb, wall)
                cells.Add(c); heights[c] = y;
                queue.Enqueue(c + Vector2Int.right); queue.Enqueue(c + Vector2Int.left); queue.Enqueue(c + Vector2Int.up); queue.Enqueue(c + Vector2Int.down);
            }
            if (cells.Count < 20) { LayoutLog("WARNING: wet staging film: lot not found (" + cells.Count + " cells)"); return; }
            var pts = new List<Vector3>();
            foreach (var c in cells) pts.Add(new Vector3(centre.x + c.x * cell, heights[c], centre.z + c.y * cell));
            FilmMesh(parent, "Wet film (staging lot)", "WetStagingFilm.asset", pts, cell);
            LayoutLog(string.Format("wet staging film: {0} m2 of the lot covered (ground {1:F2} m above the street)", cells.Count, y0 - _groundY));
        }

        /// <summary>1 m squares already under a wet film (world x/z floored), so the films never overlap.</summary>
        static readonly HashSet<Vector2Int> _filmKeys = new HashSet<Vector2Int>();
        static Vector2Int FilmKey(float x, float z) => new Vector2Int(Mathf.FloorToInt(x), Mathf.FloorToInt(z));

        /// <summary>A wet film made of square cells (centre x/z, ground y) on the ground: dark, see-through and glossy.</summary>
        static void FilmMesh(Transform parent, string name, string assetFile, List<Vector3> cellsAt, float cell)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            foreach (var p in cellsAt)
            {
                float x = p.x, z = p.z, y = p.y + 0.012f;
                _filmKeys.Add(FilmKey(x, z));
                int k = v.Count; float h = cell / 2f;
                v.Add(new Vector3(x - h, y, z - h)); v.Add(new Vector3(x - h, y, z + h)); v.Add(new Vector3(x + h, y, z + h)); v.Add(new Vector3(x + h, y, z - h));
                uv.Add(new Vector2(x - h, z - h) * 0.25f); uv.Add(new Vector2(x - h, z + h) * 0.25f); uv.Add(new Vector2(x + h, z + h) * 0.25f); uv.Add(new Vector2(x + h, z - h) * 0.25f);
                tri.Add(k); tri.Add(k + 1); tri.Add(k + 2); tri.Add(k); tri.Add(k + 2); tri.Add(k + 3);
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = MatDir + "/" + assetFile;
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject(name); go.transform.SetParent(parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = WetFilmMaterial(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.isStatic = true;
        }

        static Material WetFilmMaterial()
        {
            string mp = MatDir + "/WetFilm.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, mp); }
            m.color = new Color(0.07f, 0.075f, 0.08f, 0.45f);
            m.SetFloat("_Mode", 2f);                                                                 // Fade
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 2990;                                                                     // before the puddles and the flood water
            m.SetFloat("_Glossiness", 0.82f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The ground around the staging area that is still dry and bright (the plaza west of the lot looked white): every
        /// flat ground surface at street level within 'radius' that is not wet yet and not under a film is made wet.
        ///  - a ground renderer of its own (not part of a building) whose material can be darkened gets its wet copy;
        ///  - ground that is part of a building's model, a Unity terrain, ground without a renderer, or ground whose shader
        ///    has no colour to darken gets the wet film (flood fill from that point; each cell follows its neighbour's height,
        ///    gentle slopes only, down to 3 m below the street; never over ground that is already wet).
        /// Never in the flooded street. Logs what it found (renderer, material, shader), so the source can be checked.
        /// </summary>
        /// <summary>
        /// The city model ends just south and west of the staging lot: there is no ground there, so the fog and the sky
        /// showed through as a bright white "ground". A large dark, glossy, wet-looking plane lies 0.5 m below the street
        /// under the whole area (240 x 240 m around the staging lot): wherever the city has ground it stays hidden below
        /// it; where the city ends it reads as wet ground fading into the fog. It has a collider, so nobody falls out of
        /// the world there. Built last, so no ground probe of the builder ever hits it (it is also one of our objects).
        /// </summary>
        static void OutskirtsGround(Transform parent, Vector3 centre)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);                      // 10 x 10 m, with a flat mesh collider
            go.name = "Outskirts ground (wet, below the city)";
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(centre.x, _groundY - 0.5f, centre.z);
            go.transform.localScale = new Vector3(24f, 1f, 24f);
            string mp = MatDir + "/OutskirtsWetGround.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, mp); }
            m.color = new Color(0.15f, 0.155f, 0.165f);
            m.SetFloat("_Glossiness", 0.72f); m.SetFloat("_Metallic", 0.05f);
            EditorUtility.SetDirty(m);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.isStatic = true;
            LayoutLog(string.Format("outskirts ground: 240 x 240 m wet plane 0.50 m below the street around x {0:F1}, z {1:F1} (where the city model ends)", centre.x, centre.z));
        }

        /// <summary>True when the ground at x/z is a renderer whose materials are all wet copies already.</summary>
        static bool AlreadyWet(float x, float z)
        {
            RaycastHit best = default; bool ok = false;
            foreach (var h in Physics.RaycastAll(new Vector3(x, _groundY + 3f, z), Vector3.down, 7f, ~0, QueryTriggerInteraction.Ignore))
                if (!IsOurs(h.collider.transform) && (!ok || h.point.y > best.point.y)) { best = h; ok = true; }
            if (!ok || best.collider is TerrainCollider) return false;
            var r = best.collider.GetComponent<MeshRenderer>();
            if (r == null) r = best.collider.GetComponentInParent<MeshRenderer>();
            if (r == null) return false;
            foreach (var m in r.sharedMaterials)
                if (m != null && (!AssetDatabase.GetAssetPath(m).Contains("/Wet/") || !m.HasProperty("_Color"))) return false;
            return true;
        }

        static void WetAroundStaging(Transform parent, Vector3 centre, Rect flooded, float radius)
        {
            var done = new HashSet<Renderer>(); var seeds = new List<Vector3>();
            var found = new Dictionary<string, int>();
            int swapped = 0;
            for (float x = centre.x - radius; x <= centre.x + radius; x += 2f)
                for (float z = centre.z - radius; z <= centre.z + radius; z += 2f)
                {
                    if (new Vector2(x - centre.x, z - centre.z).magnitude > radius || flooded.Contains(new Vector2(x, z))) continue;
                    if (_filmKeys.Contains(FilmKey(x, z))) continue;
                    RaycastHit best = default; bool ok = false;
                    foreach (var h in Physics.RaycastAll(new Vector3(x, _groundY + 3f, z), Vector3.down, 7f, ~0, QueryTriggerInteraction.Ignore))
                        if (!IsOurs(h.collider.transform) && (!ok || h.point.y > best.point.y)) { best = h; ok = true; }
                    if (!ok || best.point.y > _groundY + 1.2f || best.point.y < _groundY - 3f) continue;  // ground down to 3 m below the street
                    if (best.collider is TerrainCollider)
                    {
                        // a Unity terrain has no mesh renderer to swap: it gets the wet film (gentle slopes allowed)
                        if (best.normal.y < 0.9f) continue;
                        string tk = best.collider.name + " [Terrain]";
                        found[tk] = found.TryGetValue(tk, out int tc) ? tc + 1 : 1;
                        seeds.Add(best.point);
                        continue;
                    }
                    if (best.normal.y < 0.97f) continue;
                    var r = best.collider.GetComponent<MeshRenderer>();
                    if (r == null) r = best.collider.GetComponentInParent<MeshRenderer>();
                    if (r == null)
                    {
                        string nk = best.collider.name + " [no renderer]";
                        found[nk] = found.TryGetValue(nk, out int nc) ? nc + 1 : 1;
                        seeds.Add(best.point);
                        continue;
                    }
                    var mats = r.sharedMaterials;
                    bool allWet = true, darkenable = true;
                    foreach (var m in mats)
                    {
                        if (m == null) continue;
                        if (!AssetDatabase.GetAssetPath(m).Contains("/Wet/")) allWet = false;
                        if (!m.HasProperty("_Color")) darkenable = false;
                    }
                    if (allWet && darkenable) continue;                                            // already wet and darker
                    string key = r.name + " [" + (mats.Length > 0 && mats[0] != null ? mats[0].name + ", " + mats[0].shader.name : "no material") + "]";
                    found[key] = found.TryGetValue(key, out int c) ? c + 1 : 1;
                    if (!IsBuildingPart(r.transform) && darkenable)
                    {
                        if (done.Contains(r)) continue;
                        done.Add(r);
                        for (int i = 0; i < mats.Length; i++)
                            if (mats[i] != null && !AssetDatabase.GetAssetPath(mats[i]).Contains("/Wet/")) mats[i] = WetCopy(mats[i]);
                        r.sharedMaterials = mats; swapped++;
                    }
                    else seeds.Add(best.point);
                }
            // the wet film over the rest: flood fill from each seed over ground at the seed's height
            var cellsAt = new List<Vector3>(); int areas = 0;
            foreach (var s in seeds)
            {
                if (_filmKeys.Contains(FilmKey(s.x, s.z))) continue;
                // each cell follows its neighbour's height (up to 12 cm per metre: gentle slopes, never a kerb or a wall)
                var queue = new Queue<(Vector2Int c, float fromY)>(); var seen = new HashSet<Vector2Int>(); var area = new List<Vector3>();
                queue.Enqueue((Vector2Int.zero, s.y));
                while (queue.Count > 0 && area.Count < 2500)
                {
                    var (q, fromY) = queue.Dequeue();
                    if (seen.Contains(q) || Mathf.Abs(q.x) > 40 || Mathf.Abs(q.y) > 40) continue;
                    float px = s.x + q.x, pz = s.z + q.y;
                    if (flooded.Contains(new Vector2(px, pz)) || _filmKeys.Contains(FilmKey(px, pz))) continue;
                    float y = FlatGround(px, pz);
                    if (float.IsNegativeInfinity(y) || Mathf.Abs(y - fromY) > 0.12f || y < _groundY - 3f || y > _groundY + 1.2f) continue;
                    if (AlreadyWet(px, pz)) continue;                                              // never a second layer on wet ground
                    seen.Add(q);
                    area.Add(new Vector3(px, y, pz)); _filmKeys.Add(FilmKey(px, pz));
                    queue.Enqueue((q + Vector2Int.right, y)); queue.Enqueue((q + Vector2Int.left, y)); queue.Enqueue((q + Vector2Int.up, y)); queue.Enqueue((q + Vector2Int.down, y));
                }
                if (area.Count >= 4) { cellsAt.AddRange(area); areas++; }
            }
            if (cellsAt.Count > 0) FilmMesh(parent, "Wet film (around staging)", "WetAroundStagingFilm.asset", cellsAt, 1f);
            var sb = new System.Text.StringBuilder();
            foreach (var kv in found) sb.Append("\n    " + kv.Key + " x" + kv.Value);
            LayoutLog(string.Format("wet ground around staging ({0:F0} m): {1} more renderers made wet, wet film on {2} m2 in {3} area(s); dry ground found:{4}",
                                    radius, swapped, cellsAt.Count, areas, sb.Length > 0 ? sb.ToString() : " none"));
        }

        /// <summary>
        /// Makes the ground under an area look wet, whatever its shape (the raised staging lot is not a thin flat tile, so
        /// WetGround skips it): every ground renderer hit by downward rays in the area gets its wet material copy.
        /// </summary>
        static void WetUnder(Rect area)
        {
            var done = new HashSet<Renderer>(); int n = 0;
            for (float x = area.xMin; x <= area.xMax; x += 1.5f)
                for (float z = area.yMin; z <= area.yMax; z += 1.5f)
                {
                    RaycastHit best = default; bool ok = false;
                    foreach (var h in Physics.RaycastAll(new Vector3(x, _groundY + 3f, z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                        if (!IsOurs(h.collider.transform) && (!ok || h.point.y > best.point.y)) { best = h; ok = true; }
                    if (!ok || best.point.y > _groundY + 1.2f) continue;
                    var r = best.collider.GetComponent<MeshRenderer>();
                    if (r == null) r = best.collider.GetComponentInParent<MeshRenderer>();
                    if (r == null || done.Contains(r) || IsBuildingPart(r.transform)) continue;
                    done.Add(r);
                    var mats = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null || AssetDatabase.GetAssetPath(mats[i]).Contains("/Wet/")) continue;
                        mats[i] = WetCopy(mats[i]); changed = true;
                    }
                    if (changed) { r.sharedMaterials = mats; n++; }
                }
            LayoutLog("wet staging ground: " + n + " more renderers made wet under the staging area");
        }

        // ================================================================== street signs
        /// <summary>
        /// Only the safe building keeps its PHARMACY board, so the player can tell which pharmacy is the safe one. All other
        /// neon boards (shops, lounges, clubs) stay on. Logs every PHARMACY board with its position.
        /// </summary>
        static void SwitchOffStreetSigns(Transform safe)
        {
            var urban = GameObject.Find("Urban Buildings (street)"); if (urban == null) return;
            int pharm = 0;
            foreach (var t in urban.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("NB_Pharmacy") || !t.gameObject.activeSelf) continue;
                bool keep = safe != null && t.IsChildOf(safe);
                LayoutLog(string.Format("  PHARMACY board on {0} at x {1:F1}: {2}", BuildingOf(t).name, t.position.x, keep ? "kept (safe building)" : "switched off"));
                if (!keep) { t.gameObject.SetActive(false); pharm++; }
            }
            LayoutLog("street signs: " + pharm + " other PHARMACY boards switched off, all other neon boards stay on");
        }

        static Transform BuildingOf(Transform t)
        {
            while (t.parent != null && t.parent.name != "Urban Buildings (street)") t = t.parent;
            return t;
        }

        /// <summary>
        /// White foam streaks: a light particle-style material (cheap on Quest) that uses the mesh's vertex alpha, so the
        /// streaks fade out towards the edges of the current. The streak texture is generated (tileable along the flow).
        /// </summary>
        /// <summary>Stage 10i: the dark muddy water over the deep current: unlit, its colour and fade from the vertex colours.</summary>
        static Material CurrentDarkMaterial()
        {
            string matPath = MatDir + "/CurrentDarkWater.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            // Stage 12a (playtest: "a cut-off car shape floating on the water"): the dark water used to hide the car body
            // sharply at the waterline (an unlit layer that ignores depth). Now it is the flood water shader too: it fades
            // where the car body (or the ground) is just under it, so the car's lower part shows dimly and darkens with
            // depth; the strength still comes from the vertex alpha (dark at the car, calmer towards the pharmacy)
            var sh = Shader.Find("FloodResponse/FloodWater");
            bool flood = sh != null;
            if (!flood) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, matPath); } else m.shader = sh;
            m.mainTexture = null;                                                // the shader's default: white
            if (flood)
            {
                m.color = new Color(0.17f, 0.13f, 0.09f, 1f);                     // the alpha comes from the vertices
                m.SetFloat("_ClearDepth", 0.55f); m.SetFloat("_ShallowAlpha", 0f); m.SetFloat("_EdgeSoft", 0.05f);
                m.SetFloat("_Glossiness", 0.75f); m.SetFloat("_Metallic", 0f); m.SetFloat("_BumpScale", 0.5f);
                var ripples = _water != null ? _water.GetTexture("_BumpMap") : null;
                if (ripples != null) { m.SetTexture("_BumpMap", ripples); m.SetTextureScale("_BumpMap", new Vector2(6f, 6f)); }
            }
            else if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));   // x2 in the shader: the vertex colour as is
            m.renderQueue = 3001;                                                // after the street water, before the foam
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Stage 12a (playtest: "the water around it should show waves and foam against the car body"), redone in 12a-2
        /// (playtest: the ring looked like perfect white circles): broken foam patches on the water round the stalled car,
        /// measured from its meshes in its own axes - mostly a bow wave against the upstream (east) side, thin bits at the
        /// sides and a natural wake behind it (west). The current's ripples move it (StrongCurrentSurface layer).
        /// </summary>
        static MeshFilter BuildCarFoamRing(Transform water, Transform carT)
        {
            // the car's footprint in its own axes
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var r in carT.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = carT.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                }
            }
            if (x0 > x1) return null;
            // Stage 12a-2 (playtest: "perfect white circles"): no ring any more. A flat grid over the water round the car
            // (0.2 m cells) whose vertex alpha is a foam FIELD: a thick bow wave pressed against the upstream (east) side,
            // only thin bits at the sides, and behind the car (west) two trails spreading apart plus churned water right
            // behind it, all broken up by noise; the texture is blotchy foam patches laid flat (world x/z), drifting west
            float s = carT.lossyScale.x;
            float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f, hx = (x1 - x0) / 2f * 0.9f, hz = (z1 - z0) / 2f * 0.9f;
            Vector3 cW = carT.TransformPoint(new Vector3(cx, 0f, cz));
            float wx0 = float.MaxValue, wx1 = float.MinValue, wz0 = float.MaxValue, wz1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var cw = carT.TransformPoint(new Vector3(cx + ((i & 1) == 0 ? -hx : hx), 0f, cz + ((i & 2) == 0 ? -hz : hz)));
                wx0 = Mathf.Min(wx0, cw.x); wx1 = Mathf.Max(wx1, cw.x); wz0 = Mathf.Min(wz0, cw.z); wz1 = Mathf.Max(wz1, cw.z);
            }
            float halfW = (wz1 - wz0) / 2f, czW = (wz0 + wz1) / 2f;
            float SignedDist(Vector3 p)                                           // metres from the body outline (<0 inside)
            {
                var q = carT.InverseTransformPoint(p);
                float dx = Mathf.Abs(q.x - cx) - hx, dz = Mathf.Abs(q.z - cz) - hz;
                float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dz, 0f)).magnitude;
                return (outside + Mathf.Min(Mathf.Max(dx, dz), 0f)) * s;
            }
            float Gauss(float x) => Mathf.Exp(-x * x);
            float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
            const float Step = 0.2f;
            float gx0 = wx0 - 6f, gx1 = wx1 + 2.5f, gz0 = wz0 - 2.5f, gz1 = wz1 + 2.5f;
            int nx = Mathf.CeilToInt((gx1 - gx0) / Step) + 1, nz = Mathf.CeilToInt((gz1 - gz0) / Step) + 1;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
            var ls = water.lossyScale; var wp = water.position;
            var alphaAt = new float[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = gx0 + i * Step, z = gz0 + j * Step;
                    var p = new Vector3(x, cW.y, z);
                    float d = SignedDist(p);
                    Vector3 outDir = p - cW; outDir.y = 0f; outDir = outDir.sqrMagnitude > 0.0001f ? outDir.normalized : Vector3.right;
                    float fUp = Mathf.Max(0f, outDir.x);                          // upstream = east (+x): the current runs west
                    // bow wave and side bits: against the body, reaching far upstream, little at the sides
                    float reach = 0.18f + 1.1f * fUp * fUp;
                    float bow = d < -0.06f ? 0f : Mathf.Exp(-Mathf.Max(d, 0f) / reach) * (0.3f + 0.7f * fUp);
                    // the wake: behind the car (west of it), two trails spreading apart and fading, churned water between
                    float b = wx0 - x, wake = 0f;
                    if (b > -0.3f)
                    {
                        float bb = Mathf.Max(b, 0f), dz = Mathf.Abs(z - czW);
                        float line = halfW * 0.8f + bb * 0.32f, wid = 0.22f + 0.07f * bb;
                        wake = Gauss((dz - line) / wid) * Mathf.Exp(-bb / 3.2f) * 0.8f
                             + Gauss(dz / Mathf.Max(0.3f, halfW)) * Mathf.Exp(-bb / 1.1f) * 0.55f;
                        wake *= Smooth(-0.3f, 0.2f, b);
                    }
                    float field = Mathf.Clamp01(Mathf.Max(bow, wake));
                    // broken patches: two noise scales; where the bow touches the body upstream it stays solid
                    float n = Mathf.PerlinNoise(x * 1.1f + 31.3f, z * 1.1f + 7.7f) * 0.6f + Mathf.PerlinNoise(x * 3.3f + 5.1f, z * 3.3f + 2.9f) * 0.4f;
                    float mask = Smooth(0.36f, 0.62f, n);
                    mask = Mathf.Max(mask, fUp * Mathf.Exp(-Mathf.Max(d, 0f) / 0.15f) * 0.9f);
                    float a = Mathf.Clamp01(field * (0.15f + 1.0f * mask));
                    float lift = 0.05f * fUp * fUp * Mathf.Exp(-Mathf.Max(d, 0f) / 0.6f);   // water piling up against the car
                    alphaAt[j * nx + i] = a;
                    v.Add(new Vector3((x - wp.x) / ls.x, (0.03f + lift) / ls.y, (z - wp.z) / ls.z));
                    uv.Add(new Vector2(x / 2.2f, z / 2.2f));
                    col.Add(new Color(1f, 1f, 1f, a));
                }
            int quads = 0;
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a0 = j * nx + i, a1 = a0 + 1, b0 = a0 + nx, b1 = b0 + 1;
                    if (alphaAt[a0] < 0.01f && alphaAt[a1] < 0.01f && alphaAt[b0] < 0.01f && alphaAt[b1] < 0.01f) continue;   // nothing to draw
                    tri.AddRange(new[] { a0, b0, a1, a1, b0, b1 }); quads++;
                }
            var m = new Mesh { name = "Car Foam Patches", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(col); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            string path = MatDir + "/CarFoamRing.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            var go = new GameObject("Car foam (patches)"); go.transform.SetParent(water, false);
            var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = FoamPatchMaterial(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<WaterFlow>().flow = new Vector2(0.45f, 0.02f);         // the patches drift west with the current
            LayoutLog(string.Format("  car foam (Stage 12a-2): broken patches, footprint {0:F1} x {1:F1} m (car axes); bow wave upstream (east) up to 1.3 m, thin at the sides, two trails + churn behind (west) up to 6 m; {2} cells drawn",
                                    (x1 - x0) * s, (z1 - z0) * s, quads));
            return mf;
        }

        /// <summary>
        /// Stage 12a-2: blotchy foam patches with small holes and bubbles (a generated tileable texture, not streaks), so
        /// the foam round the car reads as broken, uneven froth.
        /// </summary>
        static Material FoamPatchMaterial()
        {
            string texPath = MatDir + "/FoamPatches.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int W = 128;
                float F(float x, float y)
                {
                    float n = Mathf.PerlinNoise(x * 0.045f + 3.3f, y * 0.045f + 9.1f) * 0.55f + Mathf.PerlinNoise(x * 0.11f + 1.7f, y * 0.11f + 4.2f) * 0.3f
                            + Mathf.PerlinNoise(x * 0.31f + 8.4f, y * 0.31f + 0.6f) * 0.15f;
                    float blobs = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.6f, n));
                    float holes = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.5f, Mathf.PerlinNoise(x * 0.42f + 6.6f, y * 0.42f + 3.9f)));
                    return blobs * (0.45f + 0.55f * holes);
                }
                var px = new Color[W * W];
                for (int y = 0; y < W; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)W, w = y / (float)W;                     // blended with the next repeats: seamless
                        float a = Mathf.Lerp(Mathf.Lerp(F(x, y), F(x - W, y), u), Mathf.Lerp(F(x, y - W), F(x - W, y - W), u), w);
                        px[y * W + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.25f));
                    }
                tex = new Texture2D(W, W, TextureFormat.RGBA32, true) { name = "Foam patches", wrapMode = TextureWrapMode.Repeat };
                tex.SetPixels(px); tex.Apply(true);
                AssetDatabase.CreateAsset(tex, texPath);
            }
            string matPath = MatDir + "/CarFoamPatches.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (m == null) { m = new Material(sh != null ? sh : Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, matPath); }
            m.mainTexture = tex;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.6f, 0.62f, 0.63f, 0.8f));
            m.renderQueue = 3002;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material FoamMaterial()
        {
            string texPath = MatDir + "/FoamStreaks.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int W = 128, H = 64;
                tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "Foam streaks", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
                float F(float x, int y)
                {
                    float band = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.72f, Mathf.PerlinNoise(3.1f, y * 0.23f)));
                    float along = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.7f, Mathf.PerlinNoise(x * 0.05f + 7.3f, y * 0.9f)));
                    return band * along;
                }
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float w = x / (float)W;                                   // blend with the next repeat: seamless along u
                        float a = Mathf.Lerp(F(x, y), F(x - W, y), w);
                        px[y * W + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.3f));
                    }
                tex.SetPixels(px); tex.Apply(true);
                AssetDatabase.CreateAsset(tex, texPath);
            }
            string matPath = MatDir + "/CurrentFoam.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (m == null) { m = new Material(sh != null ? sh : Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, matPath); }
            m.mainTexture = tex;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.62f, 0.64f, 0.66f, 0.7f));
            m.renderQueue = 3002;                                                // after the street water
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== strong current around the stalled car
        /// <summary>
        /// Deeper, fast water around the stalled car, made of the street water itself:
        ///  - a smooth, long swell (up to 0.3 m) inside the road, a child of the flood plane (rises with it). It uses the
        ///    street's water material, the same texture mapping (UVs taken from the plane) and the same flow, so colour,
        ///    texture and movement match; its edges meet the street water exactly. It writes depth and draws just before the
        ///    street water, so the street water under it is hidden (no darker double layer).
        ///  - white foam streaks on top that race downstream, fading out towards the edges (vertex alpha), so the current
        ///    reads as faster than the rest of the street;
        ///  - white spray on the upstream side of the car.
        /// </summary>
        /// <summary>
        /// Stage 11 (playtest: no hill of water): the water surface is flat everywhere; the car and the spot where the
        /// driver drops in are sunk into the road instead, hidden under the dark water, so the flat water there is about
        /// DriverDropDepth deep at the start (just below his waist) and covers the car's tyres.
        /// </summary>
        static float CarSink => Mathf.Clamp(DriverDropDepth - (_paveH + PaveStartDepth), 0.15f, 0.6f);
        const float DriverDropDepth = 0.70f;
        // Stage 11c: how strong the current still looks at the pharmacy kerb (1 = as at the car)
        const float CalmAtKerb = 0.18f;
        // Stage 12a: the driver waits standing, his root this far in front of the pharmacy wall (back close to it)
        const float StandOffWall = 0.3f;

        /// <summary>The shape of the strong current (kept so the driver's landing depth can be logged).</summary>
        struct CurrentShape { public float x, zc, sx, sz, peak; public bool set; }
        static CurrentShape _cur;

        /// <summary>0..1 over the current area (u along the street, v across): a wide flat top, smooth down to the edges.</summary>
        static float CurrentDeep(float u, float v)
        {
            float su = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI), sv = Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(su * 1.7f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sv * 1.8f));
        }

        /// <summary>How far the current surface rises above the street flood at a point (the lowest ripple, 0.9 of it).</summary>
        static float CurrentRiseAt(float x, float z)
        {
            if (!_cur.set) return 0f;
            float u = (x - _cur.x) / _cur.sx + 0.5f, v = (z - _cur.zc) / _cur.sz + 0.5f;
            if (u <= 0f || u >= 1f || v <= 0f || v >= 1f) return 0f;
            return _cur.peak * CurrentDeep(u, v) * 0.9f;
        }

        static void BuildStrongCurrent(Transform parent, Transform water, Vector3 car)
        {
            // Stage 10 (Reem): deep water at the car, above knee height. The street flood is 0.08 -> 0.30 m; the current
            // rises up to 0.58 m above it around the car, so the water there is about 0.6-0.65 m at the start and 0.85-0.9 m
            // at the end; the flat top is about 9 m along the street and 5.5 m across it (to about 2.8 m on each side of the car)
            // Stage 10c: peak 0.48 -> 0.58 m, so the water is clearly above the knee where the driver drops in
            // Stage 10i (playtest): clearly dangerous from the start - about 0.9-1.0 m deep at the car (up to the bottom of
            // its windows, the driver's waist), dark muddy water, thick fast foam, waves (StrongCurrentSurface)
            // Stage 11 (playtest: "a hill of water"): the surface is FLAT (peak 0); the depth comes from the sunk car and
            // drop spot (CarSink). The dark water, the foam and small ripples stay.
            const int nx = 56, nz = 20; const float sx = 15f, peak = 0f;
            float kS = KerbZ(car.x, -1), kN = KerbZ(car.x, +1);
            float zc = (kS + kN) / 2f, sz = Mathf.Clamp(kN - kS - 0.6f, 4f, 9f);   // stays inside the road
            _cur = new CurrentShape { x = car.x, zc = zc, sx = sx, sz = sz, peak = peak, set = true };
            Vector3 ls = water.lossyScale, wp = water.position;

            // the plane's own UV mapping (u along local x, v along local z), so the textures line up
            var pm = water.GetComponent<MeshFilter>().sharedMesh; var pv = pm.vertices; var puv = pm.uv;
            int ix0 = 0, ix1 = 0, iz0 = 0, iz1 = 0;
            for (int k = 1; k < pv.Length; k++)
            {
                if (pv[k].x < pv[ix0].x) ix0 = k; if (pv[k].x > pv[ix1].x) ix1 = k;
                if (pv[k].z < pv[iz0].z) iz0 = k; if (pv[k].z > pv[iz1].z) iz1 = k;
            }
            float au = (puv[ix1].x - puv[ix0].x) / (pv[ix1].x - pv[ix0].x), bu = puv[ix0].x - au * pv[ix0].x;
            float av = (puv[iz1].y - puv[iz0].y) / (pv[iz1].z - pv[iz0].z), bv = puv[iz0].y - av * pv[iz0].z;

            int n = (nx + 1) * (nz + 1);
            var verts = new Vector3[n]; var uvs = new Vector2[n]; var tris = new int[nx * nz * 6];
            var fverts = new Vector3[n]; var fuvs = new Vector2[n]; var fcol = new Color[n];
            var dverts = new Vector3[n]; var dcol = new Color[n];                          // Stage 10i: dark water layer
            var f2verts = new Vector3[n]; var f2uvs = new Vector2[n]; var f2col = new Color[n];   // and a second, faster foam
            // Stage 11c (playtest: "the current must look strong near the car and get calmer as he gets closer to the
            // pharmacy"): on the pharmacy side the strength falls from 1 at the car to CalmAtKerb at the pharmacy kerb (and
            // to 0 over the last few cm, no border); the other side fades out as before
            float vCar = Mathf.Clamp((car.z - (zc - sz / 2f)) / sz, 0.2f, 0.8f);
            float Strength(float u, float v)
            {
                float fu = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 1.7f));
                bool pharmSide = _pharmSide < 0 ? v < vCar : v > vCar;
                if (!pharmSide) return fu * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(v * Mathf.PI) * 1.8f));
                float t = _pharmSide < 0 ? 1f - v / vCar : (v - vCar) / (1f - vCar);          // 0 at the car .. 1 at the kerb
                float edge = _pharmSide < 0 ? v : 1f - v;
                return fu * Mathf.Lerp(1f, CalmAtKerb, Mathf.SmoothStep(0f, 1f, t)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 0.06f));
            }
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float u = i / (float)nx, v = j / (float)nz;
                    float su = Mathf.Sin(u * Mathf.PI), sv = Mathf.Sin(v * Mathf.PI);
                    float bump = su * su * sv * sv;                                    // smooth, flat and level at the edges (foam)
                    // Stage 10b: the deep water is a wide flat top (not a narrow peak), so it is above the knee for 2-3 m
                    // around the car, where the driver drops in; it still runs smoothly down to the street level at the edges
                    float h = peak * CurrentDeep(u, v) * (0.9f + 0.1f * Mathf.Sin(u * 20f + v * 4f));
                    float x = car.x + (u - 0.5f) * sx, z = zc + (v - 0.5f) * sz;
                    float lx = (x - wp.x) / ls.x, lz = (z - wp.z) / ls.z;
                    int k = j * (nx + 1) + i;
                    verts[k] = new Vector3(lx, (h + 0.004f) / ls.y, lz);
                    uvs[k] = new Vector2(au * lx + bu, av * lz + bv);
                    fverts[k] = new Vector3(lx, (h + 0.02f) / ls.y, lz);
                    fuvs[k] = new Vector2((x - car.x) / 3f, v);                      // streak texture: 3 m per repeat along the flow
                    // Stage 11c: strong at the car, calmer towards the pharmacy (thinner foam, lighter water)
                    float st = Strength(u, v);
                    fcol[k] = new Color(1f, 1f, 1f, Mathf.Clamp01(st * 1.4f));
                    // dark muddy water: strong over the deep part, fading to nothing at the edges (no visible border)
                    dverts[k] = new Vector3(lx, (h + 0.01f) / ls.y, lz);
                    dcol[k] = new Color(0.17f, 0.13f, 0.09f, Mathf.SmoothStep(0f, 1f, st) * 0.86f);   // Stage 11: hides the sunk car's cut in the road
                    f2verts[k] = new Vector3(lx, (h + 0.03f) / ls.y, lz);
                    f2uvs[k] = new Vector2((x - car.x) / 1.7f + 0.37f, v * 1.6f + 0.21f);
                    f2col[k] = new Color(1f, 1f, 1f, Mathf.Clamp01(st * 1.6f) * 0.6f * st);           // the fast churn only near the car
                }
            int t = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b; tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            Mesh SaveMesh(string name, Vector3[] v3, Vector2[] uv, Color[] col)
            {
                var m = new Mesh { name = name };
                m.vertices = v3; m.uv = uv; if (col != null) m.colors = col; m.triangles = tris; m.RecalculateNormals(); m.RecalculateBounds();
                string p = MatDir + "/" + name.Replace(" ", "") + ".asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(p) != null) AssetDatabase.DeleteAsset(p);
                AssetDatabase.CreateAsset(m, p);
                return m;
            }
            var mesh = SaveMesh("Strong Current", verts, uvs, null);
            var foamMesh = SaveMesh("Strong Current Foam", fverts, fuvs, fcol);
            var darkMesh = SaveMesh("Strong Current Dark", dverts, uvs, dcol);
            var foam2Mesh = SaveMesh("Strong Current Foam 2", f2verts, f2uvs, f2col);

            // street water material, drawn just before the street water and writing depth
            string cmPath = MatDir + "/FloodWaterCurrent.mat";
            var cm = AssetDatabase.LoadAssetAtPath<Material>(cmPath);
            if (cm == null) { cm = new Material(_water); AssetDatabase.CreateAsset(cm, cmPath); }
            else { cm.shader = _water.shader; cm.CopyPropertiesFromMaterial(_water); }
            if (cm.HasProperty("_ZWrite")) cm.SetInt("_ZWrite", 1);
            cm.renderQueue = Mathf.Max(2501, _water.renderQueue - 1);
            EditorUtility.SetDirty(cm);

            // Stage 11c (one water surface): the current's own water copy is no longer drawn - the street water is the
            // surface; this object keeps the shape and moves the dark water and foam layers that lie on it
            var go = new GameObject("Strong current (around the car)");
            go.transform.SetParent(water, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            // foam streaks racing downstream (west), about 1.8 m/s
            var foam = new GameObject("Current foam streaks");
            foam.transform.SetParent(water, false);
            foam.AddComponent<MeshFilter>().sharedMesh = foamMesh;
            var fr = foam.AddComponent<MeshRenderer>();
            fr.sharedMaterial = FoamMaterial(); fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foam.AddComponent<WaterFlow>().flow = new Vector2(2.0f, 0f);          // WaterFlow moves _MainTex by half of this (Stage 10i: faster)

            // Stage 10i: dark muddy water over the deep part (unlit, vertex alpha: fades out at the edges)
            var dark = new GameObject("Current dark water");
            dark.transform.SetParent(water, false);
            var dmf = dark.AddComponent<MeshFilter>(); dmf.sharedMesh = darkMesh;
            var dr = dark.AddComponent<MeshRenderer>();
            dr.sharedMaterial = CurrentDarkMaterial(); dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // a second foam layer, finer and faster, so the foam churns instead of sliding as one sheet
            var foam2 = new GameObject("Current foam streaks (fast)");
            foam2.transform.SetParent(water, false);
            var f2mf = foam2.AddComponent<MeshFilter>(); f2mf.sharedMesh = foam2Mesh;
            var f2r = foam2.AddComponent<MeshRenderer>();
            f2r.sharedMaterial = FoamMaterial(); f2r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foam2.AddComponent<WaterFlow>().flow = new Vector2(3.4f, 0.15f);
            // waves on all layers together, and the shape for the driver (deep or shallow where he is)
            var surf = go.AddComponent<StrongCurrentSurface>();
            surf.centreX = car.x; surf.centreZ = zc; surf.lengthX = sx; surf.widthZ = sz; surf.peak = peak;
            var carT = parent.Find("Stalled Car");
            // Stage 12a: foam pressed against the car body at the waterline (widest upstream), with a wake behind it
            MeshFilter ring = null;
            if (carT != null) ring = BuildCarFoamRing(water, carT);
            surf.layers = ring != null ? new[] { foam.GetComponent<MeshFilter>(), dmf, f2mf, ring } : new[] { foam.GetComponent<MeshFilter>(), dmf, f2mf };
            float streetStart = _paveH + PaveStartDepth;
            string carNote = "not found";
            if (carT != null)
            {
                var carBox = ArtLibrary.RendererBounds(carT.gameObject);
                float h = carBox.size.y, bottom = carBox.min.y;
                carNote = string.Format("{0:F2} m high, sunk {1:F2} m: flat water {2:F2} m up its body at the start (tyres about 0.30-0.40 of its height = {3:F2} m)",
                                        h, CarSink, _groundY + streetStart - bottom, h * 0.35f);
            }
            LayoutLog(string.Format("strong current (Stage 11, flat surface): street water {0:F2} m at the start; at the car the road is sunk {1:F2} m -> {2:F2} m deep; car {3}",
                                    streetStart, CarSink, streetStart + CarSink, carNote));
            LayoutLog(string.Format("  current strength (Stage 11c): 1.0 at the car (z {0:F1}), falling to {1:F2} at the {2} (pharmacy) kerb (z {3:F1}); dark water and foam follow it, the fast churn only near the car; no separate water copy under it",
                                    car.z, CalmAtKerb, _pharmSide < 0 ? "south" : "north", _pharmSide < 0 ? kS : kN));

            // stepping into this fast water: SANAD warning, pushed back, one mistake during the rescue
            // only the fast water close to the car: car +-4.5 m along the street, +-2.8 m across, and always at least 1.5 m
            // short of each kerb, so both pavements stay free and the street can be crossed west of the car
            float dz0 = Mathf.Max(car.z - 2.8f, kS + 1.5f), dz1 = Mathf.Min(car.z + 2.8f, kN - 1.5f);
            if (dz1 - dz0 < 1f) { float mid = (dz0 + dz1) / 2f; dz0 = mid - 0.5f; dz1 = mid + 0.5f; }
            var dz = new GameObject("Current Danger Zone"); dz.transform.SetParent(parent);
            dz.transform.position = new Vector3(car.x, water.position.y, (dz0 + dz1) / 2f);
            dz.AddComponent<CurrentDangerZone>().halfExtents = new Vector3(4.5f, 2.5f, (dz1 - dz0) / 2f);
            LayoutLog(string.Format("  fast-water danger zone: x {0:F1}..{1:F1}, z {2:F1}..{3:F1} (kerbs z {4:F1} / {5:F1})", car.x - 4.5f, car.x + 4.5f, dz0, dz1, kS, kN));
            dz.AddComponent<RushingWater>();                                       // the roar of the fast water (strong within 4 m, gone by 28 m)

            // fine water mist where the current hits the car (upstream = east side): small soft droplets, faint, growing
            // and fading as they drift (soft round particles, no hard squares)
            var spray = new GameObject("Current spray (mist)"); spray.transform.SetParent(parent);
            spray.transform.position = car + new Vector3(2.4f, 0.3f, 0f);
            var ps = spray.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); main.startColor = new Color(0.92f, 0.95f, 1f, 0.35f);
            main.gravityModifier = 0.6f; main.maxParticles = 400; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 260f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.3f, 0.15f, 2.2f);
            sh.rotation = new Vector3(-60f, 90f, 0f);                                // up and back over the car's side
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var colLife = ps.colorOverLifetime; colLife.enabled = true;
            colLife.color = FadeInOut();
            spray.GetComponent<ParticleSystemRenderer>().sharedMaterial = SoftParticleMaterial("WaterMist.mat", new Color(0.9f, 0.93f, 0.97f, 0.5f));
            LayoutLog(string.Format("strong current: {0} x {1} m around the car, up to {2:F2} m above the flood surface", sx, sz, peak));
        }

        // ================================================================== text panels
        /// <summary>
        /// The consoles' scripts write their text in Start (Play mode). Write the same first text now so the panels are not
        /// empty dark boxes in the editor and on the review shots, and make every panel background fully opaque.
        /// </summary>
        static void PrefillDisplays()
        {
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            string Const(System.Type type, string field)
            {
                var fi = type.GetField(field, all);
                return fi != null && fi.IsLiteral ? fi.GetRawConstantValue() as string : null;
            }
            void Set(WorldTextPanel p, string text) { if (p != null && !string.IsNullOrEmpty(text)) p.SetText(text); }
            // Stage 13: the start table's one screen shows the alert and briefing before START (the hazard report comes after)
            foreach (var c in Object.FindObjectsOfType<AIQuestionPanel>()) Set(c.display, Const(typeof(AIQuestionPanel), "Idle"));
            foreach (var c in Object.FindObjectsOfType<StartConsole>()) Set(c.display, StartConsole.AlertText);
            foreach (var c in Object.FindObjectsOfType<PowerIsolationPanel>()) Set(c.display, Const(typeof(PowerIsolationPanel), "Locked"));
            foreach (var c in Object.FindObjectsOfType<BarrierGap>()) if (c.barrier == null) Set(c.display, Const(typeof(BarrierGap), "Idle"));
            foreach (var c in Object.FindObjectsOfType<SandbagBarrier>()) Set(c.display, c.Status());
            foreach (var c in Object.FindObjectsOfType<ResultsScreen>()) Set(c.display, "RESPONSE RESULTS\n\n(available when the response ends)");
            int n = 0;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (!root.name.StartsWith("[")) continue;
                foreach (var p in root.GetComponentsInChildren<WorldTextPanel>(true))
                {
                    if (p.background == null) continue;
                    var col = p.background.color;
                    if (col.a > 0.5f && col.a < 1f) { col.a = 1f; p.background.color = col; n++; }
                }
            }
            Debug.Log("[Flood Response] Pre-filled console texts; " + n + " panel backgrounds made opaque.");
        }

        // ================================================================== street hazards
        /// <summary>
        /// The driver (Rocketbox Male_Adult_18, the younger man) standing on the roof of the stalled car, calling for help. The
        /// player throws from the pharmacy pavement ("Rescue Throw Spot"); he slides off the north side of the car and is
        /// pulled across the fast water to the thrower, then walks to a crate at the west end of the doorway barrier and sits.
        /// </summary>
        static void BuildDriver(Transform hz, SafeLayout safe)
        {
            var carT = hz.Find("Stalled Car"); if (carT == null) { LayoutLog("WARNING: driver: no stalled car"); return; }
            var cb = ArtLibrary.RendererBounds(carT.gameObject);
            // Stage 11: the pharmacy (and its pavement, the throw spot, the crate) is on side _pharmSide (-1 = south)
            int ps = _pharmSide; float s = ps;
            float kN = KerbZ(cb.center.x, ps);                                                 // the pharmacy-side kerb
            float carSideZ = ps > 0 ? cb.max.z : cb.min.z;                                     // the car's side towards the pharmacy
            var roof = new Vector3(cb.center.x, cb.max.y - 0.04f, cb.center.z);
            var root = new GameObject("Driver").transform; root.SetParent(hz); root.position = roof;
            root.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, s));                    // facing the pharmacy pavement
            var model = ArtLibrary.Place(root, roof, 0f, 1.78f, 1, false, "Driver (model)", true, "male_adult_18");   // the younger man (Abu Fahad = Male_Adult_19)
            Animator anim = null;
            if (model != null)
            {
                model.transform.localRotation = Quaternion.identity;
                FixRocketboxMaterials(model);
                anim = SetupClipAnimator(model, "Rocketbox_Driver", "m_idle_neutral_01", "m_walk_neutral", "m_sit_chair_idle_neutral_01");
            }
            else
            {
                LayoutLog("WARNING: driver model Male_Adult_18 not found: using a placeholder figure");
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.name = "Driver (placeholder)"; body.transform.SetParent(root, false);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f); body.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
                Object.DestroyImmediate(body.GetComponent<Collider>());
            }
            var cap = root.gameObject.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0f, 0.9f, 0f); cap.height = 1.8f; cap.radius = 0.35f;
            var chest = new GameObject("Chest").transform; chest.SetParent(root, false); chest.localPosition = new Vector3(0f, 1.15f, 0.22f);
            var speech = WorldTextPanel.Create("Speech", root, new Vector3(0f, 2.25f, 0f), Quaternion.identity, 1.7f, 0.42f, 30, new Color(0.05f, 0.05f, 0.08f, 0.9f));
            var npc = root.gameObject.AddComponent<DriverNPC>();
            npc.animator = anim; npc.speech = speech; npc.chest = chest;
            speech.text.alignment = TextAlignmentOptions.Center;
            speech.SetText("HELP! The water is too strong!");                                   // the first line, also before Play
            float road = G(cb.center.x, carSideZ + s * 0.8f).y, pav = G(cb.center.x - 0.8f, kN + s * 1.0f).y;
            var landing = new Vector3(cb.center.x - 0.8f, pav, kN + s * 1.0f);
            // the rescue is thrown from the pharmacy pavement: he slides off the pharmacy side of the car into the deep water
            // (Stage 11: a sunk spot, flat surface) and is pulled across to the thrower (the exact path is made when he
            // catches the lifebuoy; this is the default)
            float dropFloor = road - CarSink;
            npc.pharmacySide = ps; npc.carNorthZ = carSideZ; npc.kerbZ = kN; npc.roadY = road; npc.dropFloorY = dropFloor;
            npc.pullPath = new[]
            {
                roof,
                new Vector3(cb.center.x, dropFloor, carSideZ + s * 0.6f),                        // off the car into the deep water
                new Vector3(cb.center.x - 0.5f, road, kN - s * 0.4f),                              // through the water to the kerb
                landing,                                                                            // up onto the pavement: rescued
            };
            // where the player should stand to throw: the pharmacy pavement beside the car (the guide points here)
            var spot = new GameObject("Rescue Throw Spot").transform; spot.SetParent(hz);
            spot.position = new Vector3(cb.center.x - 0.8f, pav, kN + s * 1.2f);
            spot.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, -s));                   // facing the car
            // the splash when he drops off the roof into the deep water (Stage 10)
            var weatherC = Object.FindObjectOfType<FloodResponse.Audio.WeatherController>();
            float startSurf = _groundY + (weatherC != null ? weatherC.startLevel : 0.3f);
            npc.dropSplash = DropSplash(root, new Vector3(cb.center.x, startSurf + 0.05f, carSideZ + s * 0.6f));
            // how deep the water is where he lands: the flat flood surface over the sunk spot (Stage 11)
            {
                Vector3 land = npc.pullPath[1];
                float floorUp = land.y - _groundY;
                float d0 = (weatherC != null ? weatherC.startLevel : 0.3f) - floorUp, d1 = (weatherC != null ? weatherC.endLevel : 0.5f) - floorUp;
                LayoutLog(string.Format("  driver lands in the water at x {0:F1}, z {1:F1} ({2} side of the car), floor {3:F2} m under the road -> water {4:F2} m deep at the start, {5:F2} m at the end (wanted about 0.70 m: just below his waist)",
                                        land.x, land.z, ps < 0 ? "south" : "north", road - land.y, d0, d1));
            }
            // seat (Stage 10): a crate against the wall just behind the throw spot. After the rope comes off he sits there
            // holding the lifebuoy and waits for the player (Task 8: they go up to the terrace together)
            {
                // Stage 10g: on the pharmacy pavement against the pharmacy wall, at its east end (the throw side), clear of
                // the east door's bag slots (before: the wall search gave up at 6 m and he sat in the middle of the pavement)
                float sx, sz, wallZ; string where;
                Vector3 faceStreet = Vector3.back;
                if (safe != null)
                {
                    var sf = safe.f;
                    Vector2 dp = DoorPair(sf);
                    float eastDoor = Mathf.Max(dp.x, dp.y);
                    const float slotSpan = SandbagMesh.BigLength + 0.02f;                       // a door's 2 bags reach this far each side
                    sx = Mathf.Min(eastDoor + slotSpan + 0.75f, sf.s1 - 0.4f);
                    wallZ = sf.front; sz = sf.Z(StandOffWall); faceStreet = new Vector3(0f, 0f, sf.Out);   // Stage 12a: standing, back to the wall
                    where = string.Format("against the pharmacy wall (z {0:F1}), {1:F1} m east of the east door's bag slots", wallZ, sx - (eastDoor + slotSpan));
                }
                else
                {
                    sx = spot.position.x - 1.5f;
                    wallZ = WallHit(sx, ps, out float wz) && (wz - kN) * s < 9f ? wz : kN + s * 4f;
                    sz = wallZ - s * StandOffWall; faceStreet = new Vector3(0f, 0f, -s); where = "WARNING: no pharmacy layout - against the nearest wall";
                }
                // Stage 12a (playtest: the sit pose never fitted the crate; user's options - chosen: standing against the
                // pharmacy wall holding his arm): no crate. He stands with his back close to the wall, facing the street,
                // in his idle (breathing) animation (Stage 12c: no arm-holding pose). DriverHoldArmIK is kept only for his
                // hands on the lifebuoy while he wears it
                var seatT = new GameObject("Driver Seat").transform; seatT.SetParent(hz);
                seatT.position = G(sx, sz); seatT.rotation = Quaternion.LookRotation(faceStreet);   // facing the street
                if (model != null)
                {
                    var anm = model.GetComponentInChildren<Animator>();
                    if (anm != null && anm.GetComponent<DriverHoldArmIK>() == null) anm.gameObject.AddComponent<DriverHoldArmIK>();
                    // the hand IK needs the IK pass on his (own) animator controller's layer
                    if (anm != null && anm.runtimeAnimatorController is UnityEditor.Animations.AnimatorController ac && ac.layers.Length > 0)
                    {
                        var layers = ac.layers; layers[0].iKPass = true; ac.layers = layers; EditorUtility.SetDirty(ac);
                    }
                }
                LayoutLog(string.Format("  driver waiting spot (Stage 12a): standing {0:F2} m in front of the pharmacy wall, facing the street, normal idle pose (Stage 12c){1}",
                                        StandOffWall, model != null ? "" : " - WARNING: no model"));
                npc.seat = seatT;
                // from wherever he lands (in front of the player): along the pavement to in front of the wall spot, then onto it
                Vector3 before = G(sx, sz + faceStreet.z * 0.9f);
                npc.walkPath = new[] { new Vector3(sx, pav, kN + s * 1.0f), before, seatT.position };
                LayoutLog(string.Format("  driver seat at x {0:F1}, z {1:F1}, ground {2:F2} m above the street: {3}", sx, sz, seatT.position.y - _groundY, where));
            }
            // Task 8: the guide points to him once the sandbags are in
            var mt = root.gameObject.AddComponent<ObjectiveTarget>(); mt.phase = MissionPhase.MoveUp; mt.markerHeight = 2.3f;
            LayoutLog(string.Format("driver on the car roof at x {0:F1}, {1:F2} m above the street; thrown to from the pharmacy pavement (throw spot x {2:F1}, z {3:F1}), pulled across to the thrower{4}",
                                    roof.x, roof.y - _groundY, spot.position.x, spot.position.z, model != null ? "" : " (placeholder figure)"));
        }

        /// <summary>
        /// Stage 10h: the seat height and the hips' place for a sit clip, measured on a temporary copy of the model (the
        /// clip sampled half way): seatTop = the thighs' height (hips and knees, the lower) minus 9 cm of thigh, hipsFwd =
        /// how far the hips are in front of the model's root (negative: behind it). The copy is deleted afterwards.
        /// </summary>
        static bool MeasureSitPose(GameObject model, string clipFile, out float seatTop, out float hipsFwd)
        {
            seatTop = 0f; hipsFwd = 0f;
            var clip = LoadClip(clipFile);
            if (clip == null) { LayoutLog("WARNING: sit pose: clip " + clipFile + " not found"); return false; }
            GameObject tmp = null; bool started = false;
            try
            {
                tmp = Object.Instantiate(model, model.transform.parent);
                tmp.transform.SetPositionAndRotation(model.transform.position, model.transform.rotation);
                var anim = tmp.GetComponentInChildren<Animator>();
                if (anim == null || anim.avatar == null || !anim.avatar.isHuman) { LayoutLog("WARNING: sit pose: no humanoid avatar on the driver model"); return false; }
                AnimationMode.StartAnimationMode(); started = true;
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(tmp, clip, clip.length * 0.5f);
                AnimationMode.EndSampling();
                var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                var kl = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg); var kr = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                if (hips == null || kl == null || kr == null) { LayoutLog("WARNING: sit pose: hips or knee bones missing"); return false; }
                Vector3 h = tmp.transform.InverseTransformPoint(hips.position);
                float knees = (tmp.transform.InverseTransformPoint(kl.position).y + tmp.transform.InverseTransformPoint(kr.position).y) / 2f;
                float s = tmp.transform.lossyScale.y;                                          // local -> metres
                seatTop = (Mathf.Min(h.y, knees) * s) - 0.09f;
                hipsFwd = h.z * tmp.transform.lossyScale.z;
                return seatTop > 0.2f && seatTop < 0.8f;
            }
            catch (System.Exception e) { LayoutLog("WARNING: sit pose not measured: " + e.Message); return false; }
            finally
            {
                if (started) AnimationMode.StopAnimationMode();
                if (tmp != null) Object.DestroyImmediate(tmp);
            }
        }

        /// <summary>A one-shot burst of white water (not playing on awake); the driver plays it where he lands in the water.</summary>
        static ParticleSystem DropSplash(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Drop Splash"); go.transform.SetParent(parent); go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);                              // emits upwards
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new Color(0.9f, 0.95f, 1f, 0.85f);
            main.gravityModifier = 1.2f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 200;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 120), new ParticleSystem.Burst(0.08f, 50) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.45f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            // Stage 10i (playtest: the splash showed squares): soft round drops, the same material kind as the rain fix
            r.sharedMaterial = SoftParticleMaterial("SplashDrops.mat", new Color(0.92f, 0.96f, 1f, 0.75f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>
        /// Abu Fahad (Rocketbox Male_Adult_19, the older man with the keffiyeh) standing in his shop doorway, facing the
        /// street, with a speech bubble, and the conversation panel (hidden until Task 6, then shown beside him).
        /// </summary>
        static void BuildAbuFahad(Transform shopRoot, ShopLayout shop)
        {
            var f = shop.f;
            Vector3 pos = G(shop.doorX, f.Z(0.55f));
            var root = new GameObject("Abu Fahad").transform; root.SetParent(shopRoot); root.position = pos;
            root.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, f.Out));                  // facing the street
            var model = ArtLibrary.Place(root, pos, 0f, 1.74f, 1, false, "Abu Fahad (model)", true, "male_adult_19");
            Animator anim = null;
            if (model != null)
            {
                model.transform.localRotation = Quaternion.identity;
                FixRocketboxMaterials(model);
                anim = SetupClipAnimator(model, "Rocketbox_AbuFahad", "m_idle_neutral_01", "m_walk_neutral", "m_sit_chair_idle_neutral_01");
            }
            else
            {
                LayoutLog("WARNING: Abu Fahad model Male_Adult_19 not found: using a placeholder figure");
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.name = "Abu Fahad (placeholder)"; body.transform.SetParent(root, false);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f); body.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
                Object.DestroyImmediate(body.GetComponent<Collider>());
            }
            var cap = root.gameObject.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0f, 0.9f, 0f); cap.height = 1.8f; cap.radius = 0.35f;
            var speech = WorldTextPanel.Create("Speech", root, new Vector3(0f, 2.2f, 0f), Quaternion.identity, 1.8f, 0.42f, 30, new Color(0.05f, 0.05f, 0.08f, 0.9f));
            speech.text.alignment = TextAlignmentOptions.Center;
            speech.SetText("I'm not leaving my shop!");
            var npc = root.gameObject.AddComponent<AbuFahadNPC>();
            npc.animator = anim; npc.speech = speech;
            npc.conversation = BuildConversationPanel(shopRoot);
            var t = root.gameObject.AddComponent<ObjectiveTarget>(); t.phase = MissionPhase.ConvinceOwner; t.markerHeight = 2.5f;
            var t5 = root.gameObject.AddComponent<ObjectiveTarget>(); t5.phase = MissionPhase.EscortOwner; t5.markerHeight = 2.5f;
            // Task 5: taking his hand (desktop: aim and click / E; VR: point and trigger)
            root.gameObject.AddComponent<AbuFahadHand>();
            MakeInteractable(root.gameObject);

            // until the power is cut he waits beside his door, against the wall on the side away from the live board
            // (not in front of the door); afterwards he steps out to the front of the door
            float away = Mathf.Sign(shop.doorX - shop.boardX); if (away == 0f) away = 1f;
            float wx = shop.doorX + away * 1.0f;                                                 // half the door + his shoulders
            wx = away > 0f ? Mathf.Min(wx, f.s1 - 0.4f) : Mathf.Max(wx, f.s0 + 0.4f);          // stay on this shop's wall
            var wait = new GameObject("Abu Fahad Wait Spot").transform; wait.SetParent(shopRoot);
            wait.position = G(wx, f.Z(0.3f));
            wait.rotation = root.rotation;                                                         // facing the street
            npc.waitSpot = wait;
            LayoutLog(string.Format("Abu Fahad waits beside his door, against the wall, at x {0:F1}, z {1:F1} ({2:F1} m from the board) until the power is cut, then steps out to x {3:F1}, z {4:F1}{5}",
                wait.position.x, wait.position.z, Mathf.Abs(wait.position.x - shop.boardX), pos.x, pos.z, model != null ? "" : " (placeholder figure)"));
        }

        /// <summary>
        /// The conversation panel (moved beside Abu Fahad and turned to the player when Task 6 starts): his line (about 5 cm
        /// letters, readable from 2-3 m), the player's line on its own strip (Arabic is shaped right to left there), and the
        /// buttons 1, 2, 3 and TYPE under it.
        /// </summary>
        static ConversationPanel BuildConversationPanel(Transform parent)
        {
            var ctrl = new GameObject("Abu Fahad Conversation").transform; ctrl.SetParent(parent, false);
            var panel = new GameObject("Panel (shown in Task 6)").transform; panel.SetParent(ctrl, false);
            Box("Panel case", panel, new Vector3(0f, -0.12f, 0.03f), new Vector3(1.62f, 1.62f, 0.03f), _trim, collider: false);
            var display = WorldTextPanel.Create("Display", panel, new Vector3(0f, 0.2f, 0f), Quaternion.identity, 1.5f, 1.08f, 22, new Color(0.05f, 0.08f, 0.12f, 1f));
            var you = WorldTextPanel.Create("You", panel, new Vector3(0f, -0.48f, 0f), Quaternion.identity, 1.5f, 0.24f, 20, new Color(0.1f, 0.12f, 0.16f, 1f));
            var labels = new[] { "1", "2", "3", "TYPE" };
            var buttons = new ConsoleButton[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                buttons[i] = Button(panel, labels[i], new Vector3(-0.54f + i * 0.36f, -0.78f, -0.03f), i == 3 ? _orange : _accent, 0.3f);
                buttons[i].transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);    // top face (with the label) towards the viewer
            }
            var cp = ctrl.gameObject.AddComponent<ConversationPanel>();
            cp.panelRoot = panel; cp.display = display; cp.youLine = you;
            cp.optionButtons = new[] { buttons[0], buttons[1], buttons[2] };
            cp.typeButton = buttons[3];
            display.SetText("ABU FAHAD:\n\"" + FloodResponse.AI.AbuFahadRules.Opening + "\"");
            you.SetText("");
            panel.gameObject.SetActive(false);
            return cp;
        }

        /// <summary>
        /// The lifebuoy hanging on two hooks on the back (the street side) of the Civil Defense truck on the staging lot,
        /// with a rope and a small sign. Orange and white ring built in code; desktop: pick up and click to throw; VR: grab
        /// and throw.
        /// </summary>
        static void BuildLifebuoy(Transform staging, DriverNPC driver, Transform water)
        {
            var veh = staging.Find("Civil Defense Vehicle"); if (veh == null) { LayoutLog("WARNING: lifebuoy: no vehicle"); return; }
            var model = veh.Find("Vehicle scale/Vehicle (model)") ?? veh.Find("Vehicle (model)");
            var body = model != null ? model : veh.Find("Body");
            var vb = ArtLibrary.RendererBounds((body != null ? body : veh).gameObject);           // the body only, not the labels
            // Stage 10f: on the truck's real back (the vehicle is built facing +z, back at -z, and may be turned), above the
            // back label, 0.35 m off centre
            Vector3 back = -veh.forward; back.y = 0f; back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back;
            Vector3 across = Vector3.Cross(Vector3.up, back);
            float ext = Mathf.Abs(back.x) * vb.extents.x + Mathf.Abs(back.z) * vb.extents.z;
            Vector3 pos = new Vector3(vb.center.x, vb.min.y + 1.25f, vb.center.z) + back * (ext + 0.12f) + across * 0.35f;

            var go = new GameObject("Lifebuoy");
            go.transform.SetParent(staging); go.transform.position = pos;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, back);                   // ring standing up, facing the table
            go.AddComponent<MeshFilter>().sharedMesh = LifebuoyMesh();
            var white = Mat("Lifebuoy White", new Color(0.95f, 0.95f, 0.93f), 0f, 0.35f);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { _orange, white };
            // Stage 10h: thicker than the ring (0.3 m), so a dropped lifebuoy lying flat is easy to grab again
            var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(0.8f, 0.3f, 0.8f);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 2.5f; rb.isKinematic = true; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var rope = go.AddComponent<LineRenderer>();
            rope.useWorldSpace = true; rope.widthMultiplier = 0.025f; rope.positionCount = 2; rope.numCapVertices = 2;
            rope.sharedMaterial = Mat("Rope", new Color(0.86f, 0.8f, 0.6f), 0f, 0.1f); rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rope.enabled = false;
            var buoy = go.AddComponent<Lifebuoy>();
            buoy.driver = driver; buoy.water = water; buoy.rope = rope;
            if (driver != null) buoy.throwSpot = driver.transform.parent != null ? driver.transform.parent.Find("Rescue Throw Spot") : null;
#if XRI_PRESENT
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = true; grab.useDynamicAttach = true;
            go.AddComponent<XRIGrabBridge>();
#endif
            var t = go.AddComponent<ObjectiveTarget>(); t.phase = MissionPhase.RescueDriver; t.markerHeight = 1.4f;
            // hooks and a sign above it
            foreach (float s in new[] { -0.22f, 0.22f })
                Box("Lifebuoy hook", staging, Vector3.zero, new Vector3(0.04f, 0.12f, 0.04f), _metal, collider: false).transform.position = pos + across * s + Vector3.up * 0.36f - back * 0.05f;
            var sign = WorldTextPanel.Create("Lifebuoy sign", staging, Vector3.zero, Quaternion.identity, 0.9f, 0.22f, 26, new Color(0.08f, 0.1f, 0.14f, 1f));
            sign.transform.SetPositionAndRotation(pos + Vector3.up * 0.62f + back * 0.02f, Quaternion.LookRotation(-back));
            sign.text.alignment = TextAlignmentOptions.Center; sign.SetText("LIFEBUOY");
            LayoutLog(string.Format("lifebuoy on the back of the truck at x {0:F1}, z {1:F1}, {2:F2} m up, facing ({3:F1}, {4:F1})", pos.x, pos.z, pos.y - _groundY, back.x, back.z));
        }

        /// <summary>Lifebuoy ring (outer diameter 0.75 m): a torus with 8 alternating orange / white bands (2 sub-meshes).</summary>
        static Mesh LifebuoyMesh()
        {
            string path = MatDir + "/Lifebuoy.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            const int seg = 48, tube = 14; const float R = 0.29f, r = 0.085f;
            var v = new List<Vector3>(); var nrm = new List<Vector3>(); var tri0 = new List<int>(); var tri1 = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg; var c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= tube; j++)
                {
                    float b = j * Mathf.PI * 2f / tube;
                    var n = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(c * R + n * r); nrm.Add(n);
                }
            }
            for (int i = 0; i < seg; i++)
            {
                var list = (i * 8 / seg) % 2 == 0 ? tri0 : tri1;                                     // 8 bands
                for (int j = 0; j < tube; j++)
                {
                    int a = i * (tube + 1) + j, b = a + tube + 1;
                    list.Add(a); list.Add(a + 1); list.Add(b); list.Add(b); list.Add(a + 1); list.Add(b + 1);
                }
            }
            var m = new Mesh { name = "Lifebuoy" };
            m.SetVertices(v); m.SetNormals(nrm); m.subMeshCount = 2; m.SetTriangles(tri0, 0); m.SetTriangles(tri1, 1); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>The blocked storm drain in the gutter in front of the shop (between board and door): drain cover with rubbish piled on it.</summary>
        static void BuildBlockedDrain(Transform parent, float x, float z)
        {
            var root = new GameObject("Blocked Drain").transform; root.SetParent(parent); root.position = G(x, z);
            if (ArtLibrary.Place(root, G(x, z), 0f, 0.8f, 0, false, "Drain cover (model)", "water_manhole_cover", "manhole") == null)
            {
                var cover = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cover.name = "Drain cover"; cover.transform.SetParent(root);
                cover.transform.position = G(x, z, 0.02f); cover.transform.localScale = new Vector3(0.8f, 0.02f, 0.8f);
                cover.GetComponent<Renderer>().sharedMaterial = _metal; Object.DestroyImmediate(cover.GetComponent<Collider>());
            }
            ArtLibrary.Place(root, G(x + 0.15f, z), 30f, 0.5f, 1, false, "Rubbish bag", "trashbag", "trash_bag");
            ArtLibrary.Place(root, G(x - 0.35f, z + 0.2f), 70f, 0.4f, 1, false, "Rubbish crate", "plastic_crate_01", "plastic_crate");
            var rnd = new System.Random(3);
            for (int i = 0; i < 4; i++)
            {
                var plank = Box("Debris plank", root, Vector3.zero, new Vector3(1.1f, 0.05f, 0.16f), _palmTrunk, collider: false);
                plank.transform.position = G(x + ((float)rnd.NextDouble() - 0.5f) * 0.6f, z + ((float)rnd.NextDouble() - 0.5f) * 0.6f, 0.06f + i * 0.04f);
                plank.transform.rotation = Quaternion.Euler(0f, rnd.Next(0, 180), rnd.Next(-6, 6));
            }
            foreach (var c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            LayoutLog(string.Format("blocked drain at x {0:F1}, z {1:F1}", x, z));
        }

        /// <summary>Turns the vehicle model so its long side runs along the street, centres it, and puts the label on the north side.</summary>
        static void AlignVehicleAlongStreet(Transform staging)
        {
            var root = staging.Find("Civil Defense Vehicle"); if (root == null) return;
            var model = root.Find("Vehicle (model)");
            float halfWidth = 1.17f;
            if (model != null)
            {
                var b = ArtLibrary.RendererBounds(model.gameObject);
                if (b.size.z > b.size.x * 1.05f) { model.RotateAround(root.position, Vector3.up, 90f); b = ArtLibrary.RendererBounds(model.gameObject); }
                model.position += new Vector3(root.position.x - b.center.x, 0f, root.position.z - b.center.z);
                b = ArtLibrary.RendererBounds(model.gameObject);
                halfWidth = b.extents.z;
                LayoutLog(string.Format("vehicle: {0:F1} m long, {1:F1} m wide, {2:F1} m high", b.size.x, b.size.z, b.size.y));
            }
            var label = root.Find("Vehicle label");
            if (label != null)
            {
                label.localPosition = new Vector3(label.localPosition.x, label.localPosition.y, halfWidth + 0.05f);
                label.localRotation = Quaternion.Euler(0f, 180f, 0f);   // readable from the north (staging) side
            }
        }

        /// <summary>
        /// Removes any city pole, lamp, tree or small prop (whatever its name) standing within 3 m of one of our consoles,
        /// boards, the barrier, the pile or the road sign, so nothing pokes through a screen or blocks the way. Buildings, roads
        /// and floors are never touched.
        /// </summary>
        static void ClearAroundStations()
        {
            var mission = GameObject.Find("[Flood Mission]");
            if (mission == null) return;
            var spots = new System.Collections.Generic.List<Vector3>();
            foreach (var t in mission.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("SANAD Console") || n == "Start Table" ||
                    n == "Distribution Board" || n == "Pharmacy Entrance Barrier" || n == "Sandbag Pile" || n == "Civil Defense Vehicle" ||
                    n == "Ambulance" || n == "Paramedic" || n == "Staging table (front panel)" || n == "Crossing sign" ||
                    n == "Terrace Marker") spots.Add(t.position);
            }
            int removed = 0;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("[")) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var b = r.bounds;
                    // poles (even with long wires), lamps, trees, signs: thin in one direction and tall; never floors or buildings
                    bool small = (Mathf.Min(b.size.x, b.size.z) < 1.5f || (b.size.x < 3f && b.size.z < 3f)) && b.size.y > 1.0f && Mathf.Max(b.size.x, b.size.z) < 60f;
                    if (!small) continue;
                    bool near = false;
                    foreach (var p in spots)
                    {
                        var q = b.ClosestPoint(new Vector3(p.x, b.center.y, p.z));
                        if (new Vector2(q.x - p.x, q.z - p.z).magnitude < 3f) { near = true; break; }
                    }
                    if (!near || IsBuildingPart(r.transform)) continue;
                    // remove the whole prop (top-most parent that is still small), including its wires/lights
                    Transform top = r.transform;
                    while (top.parent != null && top.parent.parent != null)
                    {
                        var pb = new Bounds(top.parent.position, Vector3.zero); bool first = true;
                        foreach (var cr in top.parent.GetComponentsInChildren<Renderer>(true)) { if (first) { pb = cr.bounds; first = false; } else pb.Encapsulate(cr.bounds); }
                        if (Mathf.Min(pb.size.x, pb.size.z) > 3f || Mathf.Max(pb.size.x, pb.size.z) > 60f) break;
                        top = top.parent;
                    }
                    Object.DestroyImmediate(top.gameObject); removed++;
                }
            }
            if (removed > 0) Debug.Log("[Flood Response] Removed " + removed + " props standing in front of consoles.");
        }

        static readonly string[] PowerTokens = { "power_pole", "power pole", "powerpole", "pole_cable", "cable", "wire" };

        static bool Match(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            name = name.ToLowerInvariant();
            foreach (var tok in PowerTokens) if (name.Contains(tok)) return true;
            return false;
        }

        /// <summary>Removes every power pole and overhead cable in the whole city (they cluttered the view).</summary>
        static void RemovePowerLines()
        {
            var doomed = new System.Collections.Generic.List<GameObject>();
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("[")) continue;                       // our own objects
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var go = t.gameObject;
                    bool hit = Match(go.name);
                    if (!hit && PrefabUtility.IsAnyPrefabInstanceRoot(go)) hit = Match(AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(go)));
                    if (hit) doomed.Add(go);
                }
            }
            int removed = 0;
            foreach (var go in doomed)
            {
                if (go == null) continue;                                         // already removed with its parent
                var outer = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                var target = outer != null && Match(AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(outer))) ? outer : go;
                if (target.transform.parent == null && !Match(target.name)) target = go;   // never delete a whole city root by accident
                if (PrefabUtility.IsPartOfPrefabInstance(target) && !PrefabUtility.IsOutermostPrefabInstanceRoot(target)) target.SetActive(false);   // Unity forbids deleting inside an instance
                else Object.DestroyImmediate(target);
                removed++;
            }
            Debug.Log("[Flood Response] Removed " + removed + " power poles / cables from the city.");
        }

        static bool IsBuildingPart(Transform t)
        {
            string[] keep = { "build", "bulding", "house", "wall", "fence", "shop", "bank", "hospital", "police", "fire_dep", "motel", "supermaket", "gas_station", "car_repair", "door", "window", "facade", "roof" };
            for (var c = t; c != null; c = c.parent)
            {
                string n = c.name.ToLowerInvariant();
                foreach (var k in keep) if (n.Contains(k)) return true;
            }
            return false;
        }

        /// <summary>Removes the city's trees, poles, lamps and small props inside an x/z rectangle (buildings and floor stay).</summary>
        static void ClearCityClutter(Rect area)
        {
            string[] keep = { "build", "bulding", "street", "sideway", "walkway", "stoneway", "wall", "fence", "shop", "bank", "hospital", "police", "fire_dep", "motel", "supermaket", "gas_station", "car_repair" };
            string[] remove = { "tree", "bush", "plant", "flower", "grass", "power_pole", "dynamic_power", "lamp", "hydrant", "parking meter", "bin", "trash", "bench", "phone booth", "stone", "pot", "mail", "sign", "traffic", "electrcity", "cola", "seller", "cart", "drain", "streetprop", "bus stop" };
            int removed = 0;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name.StartsWith("[")) continue;                        // our own objects
                ClearIn(go.transform, area, keep, remove, ref removed);
            }
            if (removed > 0) Debug.Log("[Flood Response] Cleared " + removed + " city props around the play areas.");
        }

        static void ClearIn(Transform t, Rect area, string[] keep, string[] remove, ref int removed)
        {
            string n = t.name.ToLowerInvariant();
            bool cart = n.Contains("cart") || n.Contains("trolley") || n.Contains("trolly");    // "shopping cart": a prop, not a shop
            if (!cart)
            foreach (var k in keep) if (n.Contains(k) && !n.Contains("lamp") && !n.Contains("sign")) { for (int i = t.childCount - 1; i >= 0; i--) ClearIn(t.GetChild(i), area, keep, remove, ref removed); return; }
            bool isProp = false; foreach (var r in remove) if (n.Contains(r)) { isProp = true; break; }
            if (isProp && area.Contains(new Vector2(t.position.x, t.position.z))) { Object.DestroyImmediate(t.gameObject); removed++; return; }
            for (int i = t.childCount - 1; i >= 0; i--) ClearIn(t.GetChild(i), area, keep, remove, ref removed);
        }

        /// <summary>Small rain splashes on the water surface around the player.</summary>
        static void Splashes(Transform parent, Transform water)
        {
            var go = new GameObject("Rain Splashes"); go.transform.SetParent(parent); go.transform.position = water.position;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 0.35f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f); main.startColor = new Color(0.85f, 0.9f, 1f, 0.55f);
            main.gravityModifier = 1.2f; main.maxParticles = 1500; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 900f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 12f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.4f, 1, 1.4f));
            // Stage 12a (playtest: white squares in the air): soft round drops, not the rain streak material
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = SoftParticleMaterial("RainSplash.mat", new Color(0.85f, 0.9f, 1f, 0.6f));
            go.AddComponent<SplashFollower>().water = water;
        }

        /// <summary>
        /// Stage 12a (playtest: "use the soft round particle material for every particle in the scene"): every particle
        /// system in the scene (billboards and stretched streaks; mesh particles keep theirs) whose material has no texture,
        /// or is not a particle shader, gets the soft round particle texture - additive ones (sparks, glows) a soft
        /// additive material, the rest a soft alpha-blended one with their own tint. Logs what it changed.
        /// </summary>
        static void SoftenAllParticles()
        {
            var tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            var changed = new List<string>(); int ok = 0;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var pr in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    if (pr.renderMode == ParticleSystemRenderMode.Mesh) continue;
                    var m = pr.sharedMaterial;
                    string shader = m != null && m.shader != null ? m.shader.name : "";
                    bool particleShader = shader.Contains("Particles") || shader.StartsWith("Sprites/");
                    if (m != null && particleShader && m.mainTexture != null) { ok++; continue; }
                    if (m != null && particleShader && tex != null && AssetDatabase.GetAssetPath(m).StartsWith("Assets/"))
                    {
                        // our own particle material without a texture: give it the soft round one (keeps its tint and blend)
                        m.mainTexture = tex; EditorUtility.SetDirty(m);
                        changed.Add(pr.name + " (" + m.name + ": soft texture added)");
                        continue;
                    }
                    Color tint = Color.white;
                    if (m != null && m.HasProperty("_TintColor")) tint = m.GetColor("_TintColor");
                    else if (m != null && m.HasProperty("_Color")) tint = m.GetColor("_Color");
                    bool additive = shader.Contains("Additive");
                    pr.sharedMaterial = additive ? SparkMaterial() : SoftParticleMaterial("SoftParticle_" + pr.name.Replace(' ', '_').Replace('/', '_') + ".mat", tint);
                    changed.Add(pr.name + " (" + (m != null ? m.name + ", " + shader : "no material") + " -> soft " + (additive ? "additive" : "alpha") + ")");
                }
            LayoutLog(string.Format("SOFT PARTICLES (Stage 12a): {0} particle system(s) already soft, {1} changed{2}", ok, changed.Count,
                                    changed.Count > 0 ? ":\n    " + string.Join("\n    ", changed) : ""));
        }

        /// <summary>Boxes, a trash bag and wooden planks drifting downstream on the flood.</summary>
        static void Debris(Transform parent, Transform water)
        {
            var root = new GameObject("[Floating Debris]").transform; root.SetParent(parent);
            var rnd = new System.Random(7);
            for (int i = 0; i < 12; i++)
            {
                float x = -300f + i * 6f + (float)rnd.NextDouble() * 3f;
                float z = StreetZ + ((float)rnd.NextDouble() - 0.5f) * 7f;
                Vector3 pos = new Vector3(x, water.position.y, z);
                GameObject go = null;
                switch (i % 4)
                {
                    case 0: go = ArtLibrary.Place(root, pos, rnd.Next(0, 360), 0.45f, 1, false, "Debris box", "cardboard_box_01", "cardboard"); break;
                    case 1: go = ArtLibrary.Place(root, pos, rnd.Next(0, 360), 0.5f, 1, false, "Debris bag", "trashbag", "trash_bag"); break;
                    case 2: go = ArtLibrary.Place(root, pos, rnd.Next(0, 360), 0.45f, 1, false, "Debris crate", "plastic_crate_01", "plastic_crate"); break;
                }
                if (go == null)
                {   // wooden plank
                    go = Box("Debris plank", root, Vector3.zero, new Vector3(1.4f, 0.05f, 0.18f), _palmTrunk, collider: false);
                    go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, rnd.Next(0, 180), 0);
                }
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                var f = go.AddComponent<FloatingDebris>(); f.water = water; f.speed = 0.4f + (float)rnd.NextDouble() * 0.5f;
                f.floatOffset = -0.03f;
            }
        }

        static void Zone(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject("Zone - " + name); go.transform.SetParent(parent); go.transform.position = pos;
            go.AddComponent<LocationZone>().locationName = name;
        }

        static void BuildCityRigs(Systems s)
        {
            BuildRigs(s);
            // Stage 10e: at the start point, in front of the table, looking at its screen (PlaceStartTable)
            var sp = _stage + _stageN * 2.2f;
            Vector3 spawn = _spawnSet ? _spawnAt : G(sp.x, sp.z, 0.05f);
            Quaternion facing = _spawnSet ? _spawnFacing : Quaternion.LookRotation(-_stageN);
            // Stage 13 (Reem): RESTART puts the player back here from anywhere (AssemblyPointZone.startSpot)
            var spot = new GameObject("Start Spot (restart)").transform;
            spot.SetPositionAndRotation(new Vector3(spawn.x, spawn.y - 0.05f, spawn.z), facing);
            var zone = Object.FindObjectOfType<AssemblyPointZone>();
            if (zone != null) { spot.SetParent(zone.transform, true); zone.startSpot = spot; }
            LayoutLog(string.Format("restart spot: x {0:F1}, z {1:F1}, facing {2:F0} deg{3}", spawn.x, spawn.z, facing.eulerAngles.y,
                                    zone != null ? "" : " - WARNING: no AssemblyPointZone, RESTART will not move the player"));
            if (s.XrRig != null) { s.XrRig.transform.position = spawn; s.XrRig.transform.rotation = facing; }
            if (s.DesktopRig != null)
            {
                s.DesktopRig.transform.position = spawn + Vector3.up * 0.05f; s.DesktopRig.transform.rotation = facing;
                var cc = s.DesktopRig.GetComponent<CharacterController>(); if (cc != null) { cc.stepOffset = 0.35f; cc.slopeLimit = 50f; }
            }
            foreach (var cam in Object.FindObjectsOfType<Camera>(true)) cam.farClipPlane = 220f;   // the fog ends at 190 m: nothing to see beyond
        }
    }
}
