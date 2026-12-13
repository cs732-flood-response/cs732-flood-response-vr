using System.IO;
using FloodResponse.AI;
using FloodResponse.Audio;
using FloodResponse.Core;
using FloodResponse.Interaction;
using FloodResponse.Perf;
using FloodResponse.Player;
using FloodResponse.Residents;
using FloodResponse.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
#if XRI_PRESENT
using FloodResponse.XR;
using UnityEngine.XR.Interaction.Toolkit;
#endif
#if POSTPROCESSING_PRESENT
using UnityEngine.Rendering.PostProcessing;
#endif

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Generates the complete demo scene from primitives (no third-party art). Menu: Flood Response > 2. Build Demo Scene.
    ///
    /// Layout (metres, y up, outdoor street scene in heavy rain):
    ///   Staging area (0,0,0) 8x8   - Civil Defense vehicle, command-post table (start/results), alert board, situation console, SANAD
    ///   Street 12  x 4..10          - compound walls both sides, water on the road
    ///   Underpass stub north of staging - barrier gate "FLOODED - DO NOT ENTER" (route decision)
    ///   Family yard (14,0,0) 8x8  - garage (barrier gap + sandbag pile), distribution board, family gate, SANAD
    ///   School Street z 4..10   - alley to the school
    ///   School courtyard (14,0,14)  - assembly point, SANAD
    /// </summary>
    public static partial class SceneBuilder
    {
        const string ScenePath = "Assets/Scenes/FloodResponse.unity";
        const string MatDir = "Assets/Materials";
        const float WallH = 2.2f;      // compound walls
        const float WallT = 0.2f;
        const float DoorW = 1.8f;
        const float DoorH = 2.2f;

        static Material _road, _pavement, _wall, _houseWall, _trim, _console, _accent, _warning, _green, _grey, _orange, _emissiveWhite,
                        _skin, _thobe, _abaya, _water, _vehicle, _sand, _sandTorn, _metal, _concrete, _glass, _roof, _palmTrunk, _palmLeaf, _cone, _sky, _courtyard, _rain, _sandEmpty;

        [MenuItem("Flood Response/2. Build Demo Scene", priority = 2)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Build Demo Scene", "Stop Play mode first, then run this menu item again.", "OK");
                return;
            }
            if (!ScriptsUpToDate()) return;                                       // Stage 12b: never build with old code
            if (CityPackAvailable())
            {
                if (!EditorUtility.DisplayDialog("Build Demo Scene",
                    "The CITY package demo scene was found.\nThis creates/overwrites " + CityScenePath + " (a copy of the city with the mission placed inside it).\nContinue?", "Build", "Cancel")) return;
                BuildCity();
                return;
            }
            if (!EditorUtility.DisplayDialog("Build Demo Scene",
                "This creates/overwrites Assets/Scenes/FloodResponse.unity with the generated street.\nContinue?", "Build", "Cancel")) return;

            EnsureTmpEssentials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Assets/Scenes");
            CreateMaterials();
            SetupLighting();

            ArtLibrary.ResetIndex();
            _report.Clear();
            ArtLibrary.OnWarning = w => _report.Add("model: " + w);
            var systems = BuildSystems();
            Section("street", () => BuildStreet(systems));
            Section("skyline", () => BuildSkyline(systems));
            Section("rigs", () => BuildRigs(systems));
            Section("post-processing", () => SetupPostProcessing(systems));
            Section("cleanup", RemoveMissingScripts);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Flood Response] Scene built and saved to " + ScenePath);
            ShowReport();
        }

        class Systems
        {
            public GameObject Root;
            public MissionManager Mission;
            public SirenController Siren;
            public WeatherController Weather;
            public System.Collections.Generic.List<Light> Beacons = new System.Collections.Generic.List<Light>();
            public Gate FamilyGate;
            public GameObject XrRig, DesktopRig;
            public Transform XrHead;
        }

        static Systems BuildSystems()
        {
            var s = new Systems();
            s.Root = new GameObject("[Mission Systems]");
            s.Mission = s.Root.AddComponent<MissionManager>();
            s.Root.AddComponent<AudioManager>();
            s.Root.AddComponent<AIAssistant>();
            s.Root.AddComponent<PerformanceMonitor>();
            s.Weather = s.Root.AddComponent<WeatherController>();
            s.Root.AddComponent<ObjectiveGuide>();

            new GameObject("[Mission HUD]").AddComponent<MissionHUD>();
            Section("results in view", BuildResultsInView);

            var zone = new GameObject("[Assembly Point - School]");
            zone.transform.position = new Vector3(14, 0, 14);
            zone.AddComponent<AssemblyPointZone>().halfExtents = new Vector3(3.6f, 2f, 3.6f);
            var zt = zone.AddComponent<ObjectiveTarget>(); zt.phase = MissionPhase.MoveUp; zt.order = 1; zt.markerHeight = 3.2f;
            return s;
        }

        // ------------------------------------------------------------------ street
        static void BuildStreet(Systems s)
        {
            var env = new GameObject("[Street]").transform;

            // Ground: one big asphalt slab, then pavement slabs under each area
            Box("Asphalt", env, new Vector3(7, -0.06f, 7), new Vector3(120, 0.1f, 120), _road, isStatic: true);
            Area(env, "Staging Area", new Vector3(0, 0, 0), 8, 8, east: true, north: true, south: false);
            Area(env, "Family Yard", new Vector3(14, 0, 0), 8, 8, west: true, north: true, south: false);
            Area(env, "School Courtyard", new Vector3(14, 0.4f, 14), 8, 8, south: true, floorThickness: 0.8f, floor: _courtyard);
            var ramp = Box("School ramp", env, new Vector3(14, 0.17f, 7), new Vector3(3f, 0.1f, 6.05f), _pavement, isStatic: true);
            ramp.transform.rotation = Quaternion.Euler(-3.8f, 0, 0);
            Lane(env, "Street 12", new Vector3(4, 0, 0), new Vector3(10, 0, 0), 3f);
            Lane(env, "School Street", new Vector3(14, 0, 4), new Vector3(14, 0, 10), 3f);
            Lane(env, "Underpass (stub)", new Vector3(0, 0, 4), new Vector3(0, 0, 7), 3f, capEnd: true);

            // Houses along the south edge of the yard: garage (west) and home (east)
            House(env, "Family Garage", new Vector3(11.5f, 0, -6.5f), 5f, 5f, doorwayNorth: true);
            House(env, "Family Home", new Vector3(16.5f, 0, -6.5f), 5f, 5f, doorwayNorth: true);
            // neighbourhood backdrop houses
            House(env, "School Block", new Vector3(14, 0.4f, 22), 12, 6, height: 6.8f);

            // Water plane over the whole street (rises with time)
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane); water.name = "Flood Water"; water.transform.SetParent(env);
            water.transform.position = new Vector3(7, 0.05f, 7); water.transform.localScale = new Vector3(12f, 1, 12f);
            water.GetComponent<Renderer>().sharedMaterial = _water; Object.DestroyImmediate(water.GetComponent<Collider>());
            s.Weather.waterPlane = water.transform;

            // Rain
            Rain(env, new Vector3(7, 12, 7));

            // Gates
            Gate(env, "Gate Staging-Street 12", new Vector3(4, 0, 0), Quaternion.Euler(0, 90, 0), "STREET 12", locked: false);
            var under = Gate(env, "Underpass Barrier", new Vector3(0, 0, 4), Quaternion.identity, "UNDERPASS", locked: true);
            under.permanentlyClosed = true;
            s.FamilyGate = Gate(env, "Family Gate", new Vector3(16.5f, 0, -4), Quaternion.Euler(0, 180, 0), "FAMILY GATE", locked: true,
                                lockedMsg: "Family gate closed. Close the garage barrier first.");
            Gate(env, "School Gate", new Vector3(14, 0.4f, 10), Quaternion.identity, "SCHOOL - ASSEMBLY POINT", locked: false);

            // Way-finding signs
            Sign(env, "Sign Street 12", new Vector3(3.9f, 2.5f, 0), Quaternion.Euler(0, 90, 0), "STREET 12  >  FAMILY HOUSE");
            Sign(env, "Sign Underpass", new Vector3(0, 2.5f, 3.9f), Quaternion.identity, "UNDERPASS  -  FLOODED  -  DO NOT ENTER");
            Sign(env, "Sign Madaris", new Vector3(14, 2.5f, 3.9f), Quaternion.identity, "SCHOOL STREET  >  SCHOOL (ASSEMBLY POINT)");
            Sign(env, "Sign Back", new Vector3(10.1f, 2.5f, 0), Quaternion.Euler(0, -90, 0), "<  STAGING AREA");
            Sign(env, "Sign School", new Vector3(14, 2.9f, 10.1f), Quaternion.Euler(0, 180, 0), "<  AL-MADARIS STREET");

            // ---- Staging area
            var st = new GameObject("[Staging Props]").transform; st.SetParent(env);
            Section("vehicle", () => Vehicle(st, s, new Vector3(0, 0, -6.2f)));
            Section("start table", () => BuildStartTable(st, new Vector3(0, 0, -2.6f)));       // Stage 13: one table, no alert board
            Section("sanad staging", () => BuildSanadConsole(st, "SANAD Console (Staging)", new Vector3(-2.6f, 0, -3.3f), Quaternion.identity));
            Section("lamp 1", () => StreetLamp(st, new Vector3(3.5f, 0, 3.5f)));
            Sign(st, "Assembly label", new Vector3(0, 0.02f, 0), Quaternion.Euler(90, 0, 0), "CIVIL DEFENSE  -  STAGING AREA", 3.2f, 0.5f);

            // ---- Family yard
            var yd = new GameObject("[Yard Props]").transform; yd.SetParent(env);
            BarrierGap gap = null; Section("barrier", () => gap = BuildBarrier(yd, new Vector3(11.5f, 0, -4)));
            Section("sandbag pile", () => BuildSandbagPile(yd, new Vector3(12.0f, 0, -1.6f)));
            Section("distribution board", () => BuildDistributionBoard(yd, new Vector3(14, 0, -3.8f)));
            Section("sanad yard", () => BuildSanadConsole(yd, "SANAD Console (Yard)", new Vector3(11.2f, 0, 2.8f), Quaternion.Euler(0, 90, 0)));
            Section("family", () => BuildFamily(yd, new Vector3(16.5f, 0, -5.6f)));
            Section("lamp 2", () => StreetLamp(yd, new Vector3(17.5f, 0, 3.5f)));
            Box("Storm drain", yd, new Vector3(17.2f, 0.02f, 1.5f), new Vector3(0.8f, 0.04f, 0.5f), _metal, collider: false);
            if (ArtLibrary.Place(yd, new Vector3(13.0f, 0, 1.4f), 90f, 1.5f, 1, true, "Parked car (model)", "covered_car", "normalcar1", "normalcar", "car") == null)
                Box("Parked car", yd, new Vector3(13.0f, 0.7f, 1.4f), new Vector3(1.8f, 1.4f, 4.2f), _grey);
            if (gap.onBarrierClosed == null) gap.onBarrierClosed = new UnityEngine.Events.UnityEvent();
            if (gap != null && s.FamilyGate != null) UnityEditor.Events.UnityEventTools.AddPersistentListener(gap.onBarrierClosed, s.FamilyGate.Unlock);

            // ---- School courtyard
            var sc = new GameObject("[School Props]").transform; sc.SetParent(env);
            Section("sanad school", () => BuildSanadConsole(sc, "SANAD Console (School)", new Vector3(17.2f, 0.4f, 12.2f), Quaternion.Euler(0, -90, 0)));
            var pole = Box("Flag pole", sc, new Vector3(11, 2.9f, 17), new Vector3(0.1f, 5f, 0.1f), _metal);
            Box("Flag", sc, new Vector3(11.5f, 5.0f, 17), new Vector3(1.0f, 0.6f, 0.02f), _green, collider: false);
            Sign(sc, "School sign", new Vector3(14, 3.3f, 17.9f), Quaternion.identity, "SCHOOL  -  ASSEMBLY POINT", 4f, 0.4f);
            Sign(sc, "Assembly floor", new Vector3(14, 0.42f, 14), Quaternion.Euler(90, 0, 0), "ASSEMBLY POINT  -  STAY HERE", 3.4f, 0.5f);
            Box("Shelter canopy", sc, new Vector3(14, 3.2f, 14), new Vector3(7f, 0.08f, 5f), _trim, collider: false);
            Box("Canopy post 1", sc, new Vector3(10.6f, 1.8f, 11.6f), new Vector3(0.12f, 2.8f, 0.12f), _metal);
            Box("Canopy post 2", sc, new Vector3(17.4f, 1.8f, 11.6f), new Vector3(0.12f, 2.8f, 0.12f), _metal);
            Box("Canopy post 3", sc, new Vector3(10.6f, 1.8f, 16.4f), new Vector3(0.12f, 2.8f, 0.12f), _metal);
            Box("Canopy post 4", sc, new Vector3(17.4f, 1.8f, 16.4f), new Vector3(0.12f, 2.8f, 0.12f), _metal);

            // Optional photoreal clutter (Poly Haven, CC0)
            var cl = new GameObject("[Clutter]").transform; cl.SetParent(env);
            Section("clutter", () => {
            ArtLibrary.Place(cl, new Vector3(17.2f, 0, -1.0f), 20f, 0.6f, 1, true, "Crate", "wooden_crate_01", "wooden_crate");
            ArtLibrary.Place(cl, new Vector3(17.3f, 0.6f, -1.0f), 65f, 0.5f, 1, false, "Crate 2", "plastic_crate_01", "plastic_crate");
            ArtLibrary.Place(cl, new Vector3(10.7f, 0, -3.3f), 0f, 0.65f, 0, true, "Tyre", "old_tyre", "tyre", "tire");
            ArtLibrary.Place(cl, new Vector3(16.9f, 0, 3.3f), 30f, 0.7f, 1, true, "Trash bag", "trashbag", "trash_bag");
            // x = 5: clear of the Situation Console pedestal (x 1.65..3.55), which it used to sit inside
            ArtLibrary.Place(cl, new Vector3(5.0f, 0, -3.4f), 0f, 1.0f, 1, true, "Trash can", "metal_trash_can", "trash_can", "trashcan");
            ArtLibrary.Place(cl, new Vector3(-3.4f, 0, 3.4f), 0f, 0.8f, 1, true, "Cardboard box", "cardboard_box_01", "cardboard");
            ArtLibrary.Place(cl, new Vector3(7f, 0.01f, 0.6f), 0f, 0.7f, 0, false, "Manhole", "water_manhole_cover", "manhole");
            ArtLibrary.Place(cl, new Vector3(11.2f, 0.4f, 16.2f), 0f, 0.75f, 1, true, "Table set", "outdoor_table_chair_set_01", "table");
            ArtLibrary.Place(cl, new Vector3(16.8f, 0.4f, 16.0f), 200f, 0.85f, 1, true, "Chair", "plastic_monobloc_chair_01", "chair");
            ArtLibrary.Place(cl, new Vector3(10.8f, 0.4f, 12.0f), 0f, 0.5f, 1, true, "Planter", "planter_box_01", "planter");
            ArtLibrary.Place(cl, new Vector3(17.2f, 0.4f, 17.2f), 0f, 0.5f, 1, true, "Planter 2", "planter_box_01", "planter");
            ArtLibrary.Place(cl, new Vector3(5.5f, 0, -5.2f), 100f, 1.45f, 1, true, "Parked car 2", "normalcar2", "normalcar", "sportscar");
            ArtLibrary.Place(cl, new Vector3(3.6f, 0, 2.2f), 0f, 2.3f, 1, true, "Stop sign", true, "sign_stop", "sign");
            ArtLibrary.Place(cl, new Vector3(10.4f, 0, -1.9f), 180f, 2.3f, 1, true, "No parking sign", true, "sign_noparking", "sign_triangle");
            ArtLibrary.Place(cl, new Vector3(18.6f, 0, 4.6f), 270f, 4.2f, 1, true, "Traffic light", true, "trafficlight", "traffic_light");
            });
            ArtLibrary.Place(cl, new Vector3(-5.8f, 0, -5.4f), 80f, 1.45f, 1, true, "Parked car 3", "sportscar", "normalcar1", "cop");

            if (s.Siren == null) s.Siren = s.Root.AddComponent<SirenController>();
            s.Siren.beaconLights = s.Beacons.ToArray();
        }

        // ------------------------------------------------------------------ rigs
        static void BuildRigs(Systems s)
        {
            Vector3 spawn = new Vector3(0, 0, 0.8f);
            var selector = s.Root.AddComponent<RigSelector>();

            GameObject xr = null;
            foreach (var query in new[] { "\"XR Interaction Setup\" t:Prefab", "\"XR Origin (XR Rig)\" t:Prefab", "\"XR Origin\" t:Prefab" })
            {
                var guids = AssetDatabase.FindAssets(query);
                if (guids.Length == 0) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[0]));
                if (prefab == null) continue;
                xr = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                xr.name = "[XR Rig] " + prefab.name;
                xr.transform.position = spawn;
                xr.transform.rotation = Quaternion.Euler(0, 180, 0);
                break;
            }
            if (xr == null)
                Debug.LogWarning("[Flood Response] XR rig prefab not found. Import Package Manager > XR Interaction Toolkit > Samples > Starter Assets, " +
                                 "then rebuild the scene. The desktop test rig will be used until then.");
            s.XrRig = xr;
            if (xr != null)
            {
                var cam = xr.GetComponentInChildren<Camera>(true);
                if (cam != null) { s.XrHead = cam.transform; cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.Skybox; }
            }

            var desk = new GameObject("[Desktop Test Rig]");
            desk.transform.position = spawn + Vector3.up * 0.05f;
            desk.transform.rotation = Quaternion.Euler(0, 180, 0);
            var cc = desk.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.center = new Vector3(0, 0.875f, 0); cc.radius = 0.3f;
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(desk.transform, false);
            camGo.transform.localPosition = new Vector3(0, 1.6f, 0);
            var dcam = camGo.AddComponent<Camera>();
            dcam.nearClipPlane = 0.05f; dcam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            desk.AddComponent<DesktopRig>().cam = dcam;
            s.DesktopRig = desk;

            selector.xrRig = xr; selector.desktopRig = desk; selector.xrHead = s.XrHead;
        }

        // ------------------------------------------------------------------ staging builders
        static void Vehicle(Transform parent, Systems s, Vector3 pos)
        {
            var root = new GameObject("Civil Defense Vehicle").transform; root.SetParent(parent); root.position = pos;
            var model = ArtLibrary.Place(root, pos, 90f, 2.6f, 1, true, "Vehicle (model)", "firetruck", "fire_truck", "ambulance", "truck", "van", "suv", "cop");
            if (model != null)
            {
                TintVehicle(model, new Color(0.78f, 0.08f, 0.06f));
                foreach (float x in new[] { -0.6f, 0.6f })
                {
                    var lg = new GameObject("Beacon Light"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(x, 2.9f, 0);
                    var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.45f, 0.05f); l.range = 7f; l.intensity = 1.4f; l.shadows = LightShadows.None;
                    s.Beacons.Add(l);
                }
                Box("Beacon bar", root, new Vector3(0, ArtLibrary.RendererBounds(model).max.y - pos.y + 0.1f, 0), new Vector3(1.4f, 0.18f, 0.4f), _orange);
                s.Siren = root.gameObject.AddComponent<SirenController>();
                Sign(root, "Vehicle label", new Vector3(0, 1.9f, 1.4f), Quaternion.identity, "CIVIL DEFENSE  -  الدفاع المدني", 3.0f, 0.4f);
                return;
            }
            Box("Body", root, new Vector3(0, 1.25f, 0), new Vector3(5.2f, 2.3f, 2.3f), _vehicle);
            Box("Cab", root, new Vector3(-3.1f, 1.0f, 0), new Vector3(1.6f, 1.8f, 2.3f), _vehicle);
            Box("Stripe", root, new Vector3(0, 1.0f, 1.16f), new Vector3(5.0f, 0.25f, 0.02f), _emissiveWhite, collider: false);
            for (int i = 0; i < 4; i++) { var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder); w.name = "Wheel"; w.transform.SetParent(root, false);
                w.transform.localPosition = new Vector3(i < 2 ? -2.6f : 1.8f, 0.45f, i % 2 == 0 ? 1.0f : -1.0f); w.transform.localRotation = Quaternion.Euler(90, 0, 0);
                w.transform.localScale = new Vector3(0.9f, 0.2f, 0.9f); w.GetComponent<Renderer>().sharedMaterial = _console; }
            Box("Beacon bar", root, new Vector3(0, 2.5f, 0), new Vector3(1.6f, 0.2f, 0.4f), _orange);
            Box("Cab window", root, new Vector3(-3.95f, 1.35f, 0), new Vector3(0.05f, 0.7f, 1.8f), _glass, collider: false);
            Box("Side window", root, new Vector3(-3.1f, 1.35f, 1.16f), new Vector3(1.2f, 0.7f, 0.04f), _glass, collider: false);
            Box("Bumper", root, new Vector3(-4.0f, 0.5f, 0), new Vector3(0.3f, 0.3f, 2.3f), _metal);
            foreach (float x in new[] { -0.6f, 0.6f })
            {
                var lg = new GameObject("Beacon Light"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(x, 2.9f, 0);
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.45f, 0.05f); l.range = 12f; l.intensity = 2f; l.shadows = LightShadows.None;
                s.Beacons.Add(l);
            }
            s.Siren = root.gameObject.AddComponent<SirenController>();
            Sign(root, "Vehicle label", new Vector3(0, 1.7f, 1.17f), Quaternion.identity, "CIVIL DEFENSE  -  الدفاع المدني", 3.2f, 0.4f);
        }

        /// <summary>Recolours a car model's body materials; glass, wheels and lights keep their own colour.</summary>
        static void TintVehicle(GameObject model, Color body, string tag = "")
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.ToLowerInvariant();
                    if (n.Contains("glass") || n.Contains("window") || n.Contains("wheel") || n.Contains("tire") || n.Contains("tyre") || n.Contains("light") || n.Contains("black") || n.Contains("rubber")) continue;
                    string path = MatDir + "/Vehicle_" + tag + mats[i].name.Replace(' ', '_').Replace('/', '_') + ".mat";   // tag: one copy per vehicle colour
                    var tinted = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (tinted == null) { tinted = new Material(mats[i]); AssetDatabase.CreateAsset(tinted, path); }
                    tinted.color = body;
                    if (tinted.HasProperty("_Glossiness")) tinted.SetFloat("_Glossiness", 0.7f);
                    if (tinted.HasProperty("_Metallic")) tinted.SetFloat("_Metallic", 0.3f);
                    EditorUtility.SetDirty(tinted);
                    mats[i] = tinted;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Half the start table's width (metres): the city layout keeps this clear around it.</summary>
        public const float StartTableHalfWidth = 1.25f;

        /// <summary>
        /// Stage 13 (Reem): the one start table. One screen (the alert, the mission briefing and the controls before START,
        /// the situation report after it), the three hazard buttons under it and START RESPONSE in front. The results and
        /// RESTART are no longer on the table: they appear in front of the player (BuildResultsInView).
        /// </summary>
        static void BuildStartTable(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Start Table").transform; root.SetParent(parent); root.position = pos;
            const float W = StartTableHalfWidth * 2f;
            Box("Table", root, new Vector3(0, 0.5f, 0), new Vector3(W - 0.1f, 1f, 0.7f), _metal);
            Box("Top", root, new Vector3(0, 1.02f, 0), new Vector3(W, 0.06f, 0.85f), _trim);
            // the screen on a post at the back of the table, with a solid back so nothing shows from behind. Stage 13d (shots
            // 03c-03f: the 10 degree tilt made the text on the right lean like italics; upright it is clean): the screen and
            // its back plate stand upright, the post right behind the plate, up to the screen's middle
            Box("Screen post", root, new Vector3(0, 1.5f, 0.42f), new Vector3(0.12f, 0.9f, 0.06f), _metal);
            Box("Screen back", root, new Vector3(0, 2.0f, 0.37f), new Vector3(W - 0.02f, 1.62f, 0.04f), _trim, collider: false);
            var screen = WorldTextPanel.Create("Screen", root, new Vector3(0, 2.0f, 0.34f), Quaternion.identity, W - 0.12f, 1.55f, 22,
                                               new Color(0.05f, 0.05f, 0.08f, 0.97f));
            // the hazard buttons (Task 1) in a row, START RESPONSE in front of them
            var hc = root.gameObject.AddComponent<HazardConsole>();
            hc.display = screen;
            hc.drainButton      = Button(root, "DRAIN", new Vector3(-0.6f, 1.08f, 0.02f), _accent);
            hc.electricalButton = Button(root, "ELECTRICAL", new Vector3(0f, 1.08f, 0.02f), _accent);
            hc.carButton        = Button(root, "CAR", new Vector3(0.6f, 1.08f, 0.02f), _accent);
            var startBtn = Button(root, "START RESPONSE", new Vector3(0f, 1.08f, -0.26f), _green, 0.6f);
            var sc = root.gameObject.AddComponent<StartConsole>(); sc.display = screen; sc.startButton = startBtn;
            var hcT = root.gameObject.AddComponent<ObjectiveTarget>(); hcT.phase = MissionPhase.Assess; hcT.markerHeight = 3.0f;
            root.rotation = Quaternion.Euler(0, 180, 0);                         // front faces +z where the volunteer spawns
        }

        /// <summary>
        /// Stage 13 (Reem): the results panel with RESTART under it. Hidden until the response ends; then ResultsScreen shows it
        /// right in front of the player, wherever they are. The button is a child of the panel (the canvas is scaled 1/400,
        /// so the button is scaled back up), turned so its top faces the player.
        /// </summary>
        static void BuildResultsInView()
        {
            var root = new GameObject("[Results]");
            var rs = root.AddComponent<ResultsScreen>();
            const float PW = 1.1f, PH = 1.05f, Ppm = 400f;
            var popup = WorldTextPanel.Create("Results (in view)", root.transform, Vector3.zero, Quaternion.identity, PW, PH, 20,
                                              new Color(0.03f, 0.08f, 0.05f, 0.96f));
            var btn = Button(popup.transform, "RESTART", Vector3.zero, _orange, 0.6f);
            btn.transform.localScale *= Ppm;
            btn.transform.localPosition = new Vector3(0f, -(PH * 0.5f + 0.13f) * Ppm, 0f);
            btn.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);       // top face (with the label) towards the player
            rs.popup = popup; rs.popupRestart = btn;
            popup.gameObject.SetActive(false);
        }

        static void BuildSanadConsole(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            var root = new GameObject(name).transform; root.SetParent(parent); root.SetPositionAndRotation(pos, rot);
            Box("Pedestal", root, new Vector3(0, 0.5f, 0), new Vector3(1.8f, 1f, 0.5f), _metal);
            Box("Desk", root, new Vector3(0, 1.02f, 0), new Vector3(1.9f, 0.06f, 0.7f), _trim);
            var display = WorldTextPanel.Create("Display", root, new Vector3(0, 1.72f, 0.2f), Quaternion.Euler(-10, 0, 0), 1.6f, 1.0f, 24,
                                                new Color(0.05f, 0.08f, 0.12f, 0.95f));
            var panel = root.gameObject.AddComponent<AIQuestionPanel>();
            panel.display = display;
            panel.presetButtons = new[]
            {
                Button(root, "NEXT STEP?", new Vector3(-0.63f, 1.08f, -0.1f), _accent, 0.3f),
                Button(root, "WHICH BAG?", new Vector3(-0.21f, 1.08f, -0.1f), _accent, 0.3f),
                Button(root, "BREAKER ORDER?", new Vector3(0.21f, 1.08f, -0.1f), _accent, 0.3f),
                Button(root, "THE DRIVER?", new Vector3(0.63f, 1.08f, -0.1f), _accent, 0.3f),
            };
            panel.freeTextButton = Button(root, "ASK (KEYBOARD)", new Vector3(0, 1.08f, 0.14f), _orange, 0.4f);
            root.rotation = rot * Quaternion.Euler(0, 180, 0);
            Sign(root, "Label", new Vector3(0, 2.35f, 0.2f), Quaternion.identity, "SANAD  -  CIVIL DEFENSE ASSISTANT");
        }

        static void StreetLamp(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Street Lamp").transform; root.SetParent(parent); root.position = pos;
            if (ArtLibrary.Place(root, pos, 0f, 4.6f, 1, true, "Lamp (model)", true, "street_lamp_01", "streetlight_single", "street_lamp", "streetlamp", "lamp") == null)
            {
                Box("Pole", root, new Vector3(0, 2.2f, 0), new Vector3(0.12f, 4.4f, 0.12f), _metal);
                Box("Head", root, new Vector3(0, 4.4f, 0), new Vector3(0.5f, 0.15f, 0.3f), _emissiveWhite, collider: false);
            }
            var lg = new GameObject("Lamp Light"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0, 4.1f, 0);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 12f; l.intensity = 1.3f; l.color = new Color(1f, 0.93f, 0.8f); l.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ yard builders
        static BarrierGap BuildBarrier(Transform parent, Vector3 pos)
        {
            // Garage opening at (11.5, 0, -4): two stacked rows of bags left and right, one gap in the middle.
            var root = new GameObject("Garage Sandbag Barrier").transform; root.SetParent(parent); root.position = pos;
            const float L = SandbagMesh.Length + 0.02f, H = SandbagMesh.Height * 0.85f;
            foreach (float x in new[] { -1.5f * L, -0.5f * L, 0.5f * L, 1.5f * L })            // bottom row: 4 bags
                Bag(root, "Placed bag", new Vector3(x, H * 0.5f, 0.1f), _sand);
            foreach (float x in new[] { -1.0f * L, 1.0f * L })                                   // second row: gap in the middle
                Bag(root, "Placed bag", new Vector3(x, H * 1.5f, 0.1f), _sand);
            foreach (float x in new[] { -1.5f * L, 1.5f * L })                                   // short third row on the sides
                Bag(root, "Placed bag", new Vector3(x, H * 2.5f, 0.1f), _sand);
            var attach = new GameObject("Attach").transform; attach.SetParent(root, false); attach.localPosition = new Vector3(0, H * 1.5f, 0.1f);
            var display = WorldTextPanel.Create("Display", root, new Vector3(1.4f, 1.4f, 0.15f), Quaternion.Euler(0, 180, 0), 0.9f, 0.55f, 22);
            var gap = root.gameObject.AddComponent<BarrierGap>();
            gap.attachPoint = attach; gap.display = display;
            var gapT = root.gameObject.AddComponent<ObjectiveTarget>(); gapT.phase = MissionPhase.BuildBarrier; gapT.markerHeight = 1.6f; gapT.pointAt = attach;
#if XRI_PRESENT
            var trigger = new GameObject("XR Socket"); trigger.transform.SetParent(root, false); trigger.transform.localPosition = attach.localPosition;
            var col = trigger.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 0.25f;
            var xrSocket = trigger.AddComponent<XRSocketInteractor>();
            xrSocket.attachTransform = attach; xrSocket.showInteractableHoverMeshes = true;
            xrSocket.enabled = false;                                       // Stage 11d: XRISocketBridge switches it on in play
            trigger.AddComponent<XRISocketBridge>().socket = gap;
#endif
            Sign(root, "Label", new Vector3(0, 1.9f, 0.2f), Quaternion.Euler(0, 180, 0), "GARAGE  -  SANDBAG BARRIER", 1.8f, 0.2f);
            return gap;
        }

        static GameObject Bag(Transform parent, string name, Vector3 localPos, Material mat)
        {
            var go = SandbagMesh.Create(name, parent, localPos, mat);
            go.transform.localRotation = Quaternion.Euler(0, Random.Range(-4f, 4f), 0);   // slightly irregular, like a real stack
            return go;
        }

        static void BuildSandbagPile(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Sandbag Pile").transform; root.SetParent(parent); root.position = pos;
            Box("Pallet", root, new Vector3(0, 0.07f, 0), new Vector3(2.4f, 0.14f, 1.0f), _palmTrunk);
            Sign(root, "Label", new Vector3(0, 1.3f, -0.4f), Quaternion.Euler(0, 180, 0), "SANDBAGS  -  check each bag before use", 2.0f, 0.16f);
            Box("Sign post", root, new Vector3(0, 0.65f, -0.4f), new Vector3(0.05f, 1.3f, 0.05f), _metal);   // from the ground up to the label
            CreateSandbag(root, "Sandbag (Torn)", new Vector3(-0.8f, 0.3f, 0), SandbagState.Torn);
            CreateSandbag(root, "Sandbag (Filled)", new Vector3(0f, 0.3f, 0), SandbagState.Filled);
            CreateSandbag(root, "Sandbag (Empty)", new Vector3(0.8f, 0.3f, 0), SandbagState.Empty);
        }

        /// <summary>A grabbable sandbag on the pile. big = the large city-scene bag (Task 5, about 55 cm tall).</summary>
        static void CreateSandbag(Transform parent, string name, Vector3 localPos, SandbagState state, bool big = false)
        {
            float hScale = state == SandbagState.Empty ? 0.35f : 1f;                 // an empty sack lies flat
            float bh = big ? SandbagMesh.BigHeight : SandbagMesh.Height, bw = big ? SandbagMesh.BigWidth : SandbagMesh.Width;
            float k = big ? SandbagMesh.BigLength / SandbagMesh.Length : 1f;         // size of the tag, tear and spill
            var mat = state == SandbagState.Torn ? _sandTorn : state == SandbagState.Empty ? _sandEmpty : _sand;
            float centreY = (big ? SandbagMesh.CentreAboveGround(true) : SandbagMesh.Height * 0.5f) * hScale + 0.14f;
            var go = SandbagMesh.Create(name, parent, new Vector3(localPos.x, centreY, localPos.z), mat, hScale, big);
            go.transform.SetParent(parent, false);
            var rb = go.AddComponent<Rigidbody>(); rb.mass = state == SandbagState.Filled ? 20f : 2f; rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            var bag = go.AddComponent<Sandbag>(); bag.state = state;
            var label = WorldTextPanel.Create("Label", go.transform, Vector3.zero, Quaternion.Euler(0, 180, 0), 0.26f, 0.1f, 18, new Color(0, 0, 0, 0.75f));
            // tag on the street-facing side. Big bag: 0.17 m above its centre (about 0.38 m above the ground, its lower edge
            // above the highest flood) and 4 cm out from the side, so the tilted tag never dips into the curved bag
            label.transform.localPosition = big ? new Vector3(0, bh * 0.34f, bw * 0.5f + 0.04f) : new Vector3(0, 0, bw * 0.5f + 0.01f);
            label.transform.localRotation = Quaternion.Euler(-35, 180, 0);                         // tilted up so it reads from standing height
            label.transform.localScale = new Vector3(k / 400f, k / 400f / hScale, k / 400f);
            label.SetText(bag.Label);
            if (state == SandbagState.Torn)
            {   // visible tear with spilled sand
                var tear = Box("Tear", go.transform, new Vector3(0.12f * k, bh * 0.45f, 0.05f * k), new Vector3(0.14f * k, 0.01f, 0.06f * k), _console, collider: false);
                var spill = Box("Spilled sand", parent, Vector3.zero, new Vector3(0.35f * k, 0.02f, 0.3f * k), _sandTorn, collider: false);
                spill.transform.localPosition = new Vector3(localPos.x + 0.2f * k, 0.15f, localPos.z + 0.15f * k);
                // a thin stream of sand trickling from the tear, so the torn bag can be spotted on the pile and in the hand
                var tr = new GameObject("Sand trickle"); tr.transform.SetParent(go.transform, false);
                tr.transform.localPosition = new Vector3(0.12f * k, bh * 0.45f, 0.08f * k);
                var ps = tr.AddComponent<ParticleSystem>();
                var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.025f); main.startColor = new Color(1f, 1f, 1f, 0.95f);
                main.gravityModifier = 1f; main.maxParticles = 150; main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = 25f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.02f;
                tr.GetComponent<ParticleSystemRenderer>().sharedMaterial = SoftParticleMaterial("SandGrains.mat", new Color(0.78f, 0.64f, 0.42f, 1f));
                bag.sandTrickle = ps;
            }
#if XRI_PRESENT
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = false; grab.useDynamicAttach = true;
            go.AddComponent<XRIGrabBridge>();
#endif
        }

        static PowerIsolationPanel BuildDistributionBoard(Transform parent, Vector3 pos, float yaw = 0f)
        {
            // Mounted on the house front between garage and home, facing north (+z) into the yard.
            var root = new GameObject("Distribution Board").transform; root.SetParent(parent); root.position = pos;
            // flat panel behind the breakers so every handle is visible and reachable
            Box("Cabinet", root, new Vector3(0, 1.3f, -0.12f), new Vector3(1.7f, 1.5f, 0.2f), _metal);
            Box("Cabinet roof", root, new Vector3(0, 2.08f, -0.05f), new Vector3(1.8f, 0.06f, 0.4f), _trim);
            Box("Cabinet leg L", root, new Vector3(-0.7f, 0.28f, -0.12f), new Vector3(0.1f, 0.56f, 0.1f), _trim);
            Box("Cabinet leg R", root, new Vector3(0.7f, 0.28f, -0.12f), new Vector3(0.1f, 0.56f, 0.1f), _trim);
            var display = WorldTextPanel.Create("Display", root, new Vector3(0, 2.55f, 0.0f), Quaternion.Euler(0, 180, 0), 1.6f, 0.75f, 22, new Color(0.25f, 0.05f, 0.02f, 0.95f));
            var panel = root.gameObject.AddComponent<PowerIsolationPanel>();
            panel.display = display;
            var boardT = root.gameObject.AddComponent<ObjectiveTarget>(); boardT.phase = MissionPhase.IsolatePower; boardT.markerHeight = 3.0f;
            panel.breakers = new[]
            {
                CreateBreaker(root, 'A', new Vector3(-0.5f, 1.2f, 0.02f)),
                CreateBreaker(root, 'B', new Vector3(0f, 1.2f, 0.02f)),
                CreateBreaker(root, 'C', new Vector3(0.5f, 1.2f, 0.02f)),
            };
            Sign(root, "Label", new Vector3(0, 3.05f, 0), Quaternion.Euler(0, 180, 0), "DISTRIBUTION BOARD  -  DANGER LIVE", 1.8f, 0.2f);
            root.rotation = Quaternion.Euler(0, yaw, 0);
            return panel;
        }

        static BreakerSwitch CreateBreaker(Transform parent, char id, Vector3 localPos)
        {
            // Pivot's parent is the board root; BreakerSwitch rotates the pivot about local Z, tilting the handle toward -X.
            // We want the handle to tilt down/toward the volunteer (+Z), so give each breaker its own rotated holder.
            var holder = new GameObject("Breaker " + id).transform; holder.SetParent(parent, false);
            holder.localPosition = localPos; holder.localRotation = Quaternion.Euler(0, 90, 0); // holder.right = world -Z (into the board), so PullDirection = +Z
            var baseBox = Box("Base", holder, Vector3.zero, new Vector3(0.1f, 0.25f, 0.25f), _trim);
            var pivot = new GameObject("Pivot").transform; pivot.SetParent(holder, false); pivot.localPosition = new Vector3(-0.06f, 0, 0);
            var handle = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            handle.name = "Breaker " + id + " handle"; handle.transform.SetParent(pivot, false);
            handle.transform.localPosition = new Vector3(0, 0.15f, 0); handle.transform.localScale = new Vector3(0.05f, 0.15f, 0.05f);
            handle.GetComponent<Renderer>().sharedMaterial = id == 'A' ? _green : id == 'B' ? _accent : _warning;
            var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere); knob.name = "Knob"; knob.transform.SetParent(pivot, false);
            knob.transform.localPosition = new Vector3(0, 0.32f, 0); knob.transform.localScale = Vector3.one * 0.09f; knob.GetComponent<Renderer>().sharedMaterial = _orange;
            var sw = handle.AddComponent<BreakerSwitch>(); sw.breakerId = id; sw.handlePivot = pivot;
            // the whole breaker is clickable: thin handle (thicker collider), orange knob and grey base
            var hc = handle.GetComponent<CapsuleCollider>(); if (hc != null) hc.radius = 1.6f;
            baseBox.AddComponent<InteractableProxy>().target = sw;
            knob.AddComponent<InteractableProxy>().target = sw;
            Sign(parent, "Breaker label " + id, localPos + new Vector3(0, -0.25f, 0.06f), Quaternion.Euler(0, 180, 0), "BREAKER " + id, 0.35f, 0.1f);
#if XRI_PRESENT
            handle.AddComponent<XRSimpleInteractable>();
            handle.AddComponent<XRILeverBridge>();
#endif
            return sw;
        }

        static void BuildFamily(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Family").transform; root.SetParent(parent); root.position = pos; root.rotation = Quaternion.identity;
            var gmModel = ArtLibrary.Place(root, pos + new Vector3(-0.4f, 0, 0), 0f, 1.64f, 1, false, "Mother (model)", true, "female_adult_14", "female_casual", "female_dress");
            var boyModel = ArtLibrary.Place(root, pos + new Vector3(0.45f, 0, 0), 0f, 1.38f, 1, false, "Son (model)", true, "male_child_01", "male_shirt", "male_casual");
            if (gmModel != null || boyModel != null)
            {
                var anims = new System.Collections.Generic.List<Animator>();
                bool realistic = IsRocketbox(gmModel) || IsRocketbox(boyModel);
                if (realistic)
                {
                    // realistic Microsoft Rocketbox people with their own clothes, textures and motion-captured idle/walk
                    FixRocketboxMaterials(gmModel); FixRocketboxMaterials(boyModel);
                    var a1 = SetupClipAnimator(gmModel, "Rocketbox_Female", "f_idle_neutral_01", "f_walk_neutral", "f_sit_chair_idle_neutral_01"); if (a1 != null) anims.Add(a1);
                    var a2 = SetupClipAnimator(boyModel, "Rocketbox_Child", "m_idle_neutral_01", "m_walk_neutral", "m_sit_chair_idle_neutral_01"); if (a2 != null) anims.Add(a2);
                }
                else
                {
                    // everyday clothes that come with the low-poly models: blouse + long trousers / shirt + long trousers
                    DressCharacter(gmModel, "Mother", new Color(0.20f, 0.33f, 0.52f), new Color(0.14f, 0.14f, 0.16f), new Color(0.07f, 0.05f, 0.04f));
                    DressCharacter(boyModel, "Son", new Color(0.85f, 0.85f, 0.82f), new Color(0.20f, 0.25f, 0.36f), new Color(0.08f, 0.06f, 0.05f));
                    foreach (var m in new[] { gmModel, boyModel }) { var a = SetupCharacterAnimator(m); if (a != null) anims.Add(a); }
                }
                var bubble2 = WorldTextPanel.Create("Speech", root, new Vector3(0, 2.75f, 0), Quaternion.identity, 1.2f, 0.42f, 22, new Color(0.05f, 0.05f, 0.08f, 0.85f));
                var npc2 = root.gameObject.AddComponent<FamilyNPC>(); npc2.speechBubble = bubble2; npc2.animators = anims.ToArray();
                var cc2 = root.gameObject.AddComponent<CapsuleCollider>(); cc2.center = new Vector3(0, 0.9f, 0); cc2.height = 1.9f; cc2.radius = 0.7f;
                MakeInteractable(root.gameObject);
                return;
            }
            // primitive fallback: mother and son
            var gm = GameObject.CreatePrimitive(PrimitiveType.Capsule); gm.name = "Mother"; gm.transform.SetParent(root, false);
            gm.transform.localPosition = new Vector3(-0.35f, 0.8f, 0); gm.transform.localScale = new Vector3(0.5f, 0.75f, 0.5f); gm.GetComponent<Renderer>().sharedMaterial = _abaya;
            var gmHead = GameObject.CreatePrimitive(PrimitiveType.Sphere); gmHead.name = "Head"; gmHead.transform.SetParent(root, false);
            gmHead.transform.localPosition = new Vector3(-0.35f, 1.62f, 0); gmHead.transform.localScale = Vector3.one * 0.24f; gmHead.GetComponent<Renderer>().sharedMaterial = _abaya;
            var boy = GameObject.CreatePrimitive(PrimitiveType.Capsule); boy.name = "Son"; boy.transform.SetParent(root, false);
            boy.transform.localPosition = new Vector3(0.35f, 0.6f, 0); boy.transform.localScale = new Vector3(0.35f, 0.55f, 0.35f); boy.GetComponent<Renderer>().sharedMaterial = _thobe;
            var boyHead = GameObject.CreatePrimitive(PrimitiveType.Sphere); boyHead.name = "Head"; boyHead.transform.SetParent(root, false);
            boyHead.transform.localPosition = new Vector3(0.35f, 1.28f, 0); boyHead.transform.localScale = Vector3.one * 0.2f; boyHead.GetComponent<Renderer>().sharedMaterial = _skin;
            var bubble = WorldTextPanel.Create("Speech", root, new Vector3(0, 2.75f, 0), Quaternion.identity, 1.2f, 0.42f, 22, new Color(0.05f, 0.05f, 0.08f, 0.85f));
            var npc = root.gameObject.AddComponent<FamilyNPC>(); npc.speechBubble = bubble;
            var cc = root.gameObject.AddComponent<CapsuleCollider>(); cc.center = new Vector3(0, 0.9f, 0); cc.height = 1.9f; cc.radius = 0.6f;
            MakeInteractable(root.gameObject);
        }

        /// <summary>
        /// Matte, locally dressed look for the low-poly characters: clothing materials get the given colour, skin, hair,
        /// eyes and shoes keep theirs; everything loses the glossy "plastic" shine.
        /// </summary>
        static void DressCharacter(GameObject model, string tag, Color top, Color trousers, Color hair)
        {
            if (model == null) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.ToLowerInvariant();
                    string path = MatDir + "/Character_" + tag + "_" + mats[i].name.Replace(' ', '_').Replace('/', '_').Replace('.', '_') + ".mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) { m = new Material(Shader.Find("Standard")); m.CopyPropertiesFromMaterial(mats[i]); AssetDatabase.CreateAsset(m, path); }
                    if (n.Contains("shirt") || n.Contains("dress") || n.Contains("top")) m.color = n.EndsWith("2") ? top * 0.8f : top;
                    else if (n.Contains("pant") || n.Contains("trouser")) m.color = trousers;
                    else if (n.Contains("hair")) m.color = hair;
                    else if (n.Contains("shoe") || n.Contains("sock")) m.color = new Color(0.12f, 0.1f, 0.09f);
                    m.SetFloat("_Glossiness", n.Contains("hair") ? 0.25f : 0.08f);
                    m.SetFloat("_Metallic", 0f);
                    EditorUtility.SetDirty(m);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        static bool IsRocketbox(GameObject instance)
        {
            if (instance == null) return false;
            var src = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            return src != null && AssetDatabase.GetAssetPath(src).Contains("/Rocketbox/");
        }

        /// <summary>Safety net: if a Rocketbox material imported before its textures, assign them now.</summary>
        static void FixRocketboxMaterials(GameObject model)
        {
            if (!IsRocketbox(model)) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    // "Female_Adult_14_f017_body" -> "f017_body", "Male_Adult_19_m250_keffiyeh" -> "m250_keffiyeh"
                    var match = System.Text.RegularExpressions.Regex.Match(m.name.Split(' ')[0], @"(cm|f|m)\d{3}_[A-Za-z]+$");
                    string b = match.Success ? match.Value : m.name.Split(' ')[0];
                    if (m.mainTexture == null)
                    {
                        var col = ArtPackPostprocessor.RocketboxTexture(b, "_color");
                        if (col != null) { m.mainTexture = col; m.color = Color.white; EditorUtility.SetDirty(m); }
                        else Debug.LogWarning("[Flood Response] Rocketbox texture not found for material " + m.name + " (looked for " + b + "_color)");
                    }
                    if (m.GetTexture("_BumpMap") == null)
                    {
                        var nor = ArtPackPostprocessor.RocketboxTexture(b, "_normal");
                        if (nor != null) { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 1f); EditorUtility.SetDirty(m); }
                    }
                    m.SetFloat("_Metallic", 0f);
                    m.SetFloat("_Glossiness", b.EndsWith("head") ? 0.3f : 0.15f);
                }
            }
        }

        static AnimationClip LoadClip(string file)
        {
            string path = ArtLibrary.Find(file);
            if (path == null) return null;
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
            {
                var c = o as AnimationClip;
                if (c != null && !c.name.StartsWith("__preview__")) return c;
            }
            return null;
        }

        /// <summary>Idle/Walk controller from two separate animation files (Humanoid clips retarget onto any Rocketbox body).</summary>
        static Animator SetupClipAnimator(GameObject instance, string ctrlName, string idleFile, string walkFile, string sitFile = null)
        {
            if (instance == null) return null;
            try
            {
                var idle = LoadClip(idleFile); var walk = LoadClip(walkFile);
                if (idle == null && walk == null) { Debug.LogWarning("[Flood Response] No idle/walk clips found for " + instance.name); return null; }
                if (!AssetDatabase.IsValidFolder("Assets/Animation")) AssetDatabase.CreateFolder("Assets", "Animation");
                string ctrlPath = "Assets/Animation/" + ctrlName + "_Controller.controller";
                if (AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ctrlPath) != null) AssetDatabase.DeleteAsset(ctrlPath);
                var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                ctrl.AddParameter("Walking", AnimatorControllerParameterType.Bool);
                var sm = ctrl.layers[0].stateMachine;
                var sIdle = sm.AddState("Idle"); sIdle.motion = idle ?? walk;
                var sWalk = sm.AddState("Walk"); sWalk.motion = walk ?? idle;
                sm.defaultState = sIdle;
                var toWalk = sIdle.AddTransition(sWalk); toWalk.hasExitTime = false; toWalk.duration = 0.25f; toWalk.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Walking");
                var toIdle = sWalk.AddTransition(sIdle); toIdle.hasExitTime = false; toIdle.duration = 0.25f; toIdle.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Walking");
                var sit = string.IsNullOrEmpty(sitFile) ? null : LoadClip(sitFile);
                if (sit != null)
                {
                    ctrl.AddParameter("Sitting", AnimatorControllerParameterType.Bool);
                    var sSit = sm.AddState("Sit"); sSit.motion = sit;
                    var toSit = sIdle.AddTransition(sSit); toSit.hasExitTime = false; toSit.duration = 0.6f; toSit.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Sitting");
                    var stand = sSit.AddTransition(sIdle); stand.hasExitTime = false; stand.duration = 0.4f; stand.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Sitting");
                }
                var animator = instance.GetComponentInChildren<Animator>();
                if (animator == null) animator = instance.AddComponent<Animator>();
                if (animator.avatar == null)
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(instance);
                    foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(AssetDatabase.GetAssetPath(src))) { var av = o as Avatar; if (av != null) { animator.avatar = av; break; } }
                }
                animator.runtimeAnimatorController = ctrl;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                return animator;
            }
            catch (System.Exception e) { Debug.LogWarning("[Flood Response] Animator skipped for " + instance.name + ": " + e.Message); return null; }
        }

        /// <summary>Creates (once) an AnimatorController with Idle/Walk states driven by a "Walking" bool from the clips inside the model asset.</summary>
        static Animator SetupCharacterAnimator(GameObject instance)
        {
            try { return SetupCharacterAnimatorInternal(instance); }
            catch (System.Exception e) { Debug.LogWarning("[Flood Response] Character animator skipped: " + e.Message); return null; }
        }

        static Animator SetupCharacterAnimatorInternal(GameObject instance)
        {
            if (instance == null) return null;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            string modelPath = source != null ? AssetDatabase.GetAssetPath(source) : null;
            if (string.IsNullOrEmpty(modelPath)) return null;
            AnimationClip idle = null, walk = null;
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(modelPath))
            {
                var clip = o as AnimationClip; if (clip == null) continue;
                string n = clip.name.ToLowerInvariant();
                if (idle == null && n.Contains("idle")) idle = clip;
                if (walk == null && n.Contains("walk") && !n.Contains("jump")) walk = clip;
            }
            if (idle == null && walk == null) return null;
            if (!AssetDatabase.IsValidFolder("Assets/Animation")) AssetDatabase.CreateFolder("Assets", "Animation");
            string ctrlPath = "Assets/Animation/" + Path.GetFileNameWithoutExtension(modelPath) + "_Controller.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ctrlPath);
            if (ctrl == null)
            {
                ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                ctrl.AddParameter("Walking", AnimatorControllerParameterType.Bool);
                var sm = ctrl.layers[0].stateMachine;
                var sIdle = sm.AddState("Idle"); sIdle.motion = idle ?? walk;
                var sWalk = sm.AddState("Walk"); sWalk.motion = walk ?? idle;
                sm.defaultState = sIdle;
                var toWalk = sIdle.AddTransition(sWalk); toWalk.hasExitTime = false; toWalk.duration = 0.2f; toWalk.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Walking");
                var toIdle = sWalk.AddTransition(sIdle); toIdle.hasExitTime = false; toIdle.duration = 0.2f; toIdle.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "Walking");
            }
            var animator = instance.GetComponentInChildren<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            return animator;
        }

        // ------------------------------------------------------------------ generic helpers
        static void Rain(Transform parent, Vector3 pos, float sizeX = 60f, float sizeZ = 60f)
        {
            var go = new GameObject("Rain"); go.transform.SetParent(parent); go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.loop = true; main.startLifetime = 1.8f; main.startSpeed = 11f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.03f);
            main.startColor = new Color(0.82f, 0.88f, 1f, 0.5f); main.maxParticles = 6000;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0.5f;
            main.prewarm = true;
            var em = ps.emission; em.rateOverTime = 3000f;
            // flat emitter area in the sky: box shape emits along its local +z, so tilt it to point down.
            // After the 90 degree tilt, local x stays world x, local y becomes world z, local z becomes height.
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box;
            sh.rotation = new Vector3(90f, 0f, 0f);
            sh.scale = new Vector3(sizeX, sizeZ, 0.5f);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 5f; r.velocityScale = 0.04f;
            r.sharedMaterial = _rain != null ? _rain : _water;
            go.AddComponent<RainFollower>();
        }

        static ConsoleButton Button(Transform parent, string label, Vector3 localPos, Material mat, float size = 0.3f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Button " + label; go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localScale = new Vector3(size, 0.07f, 0.17f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var btn = go.AddComponent<ConsoleButton>();
            var lbl = WorldTextPanel.Create("Label", go.transform, Vector3.zero, Quaternion.Euler(90, 0, 0), size, 0.12f, 20, new Color(0, 0, 0, 0f));
            lbl.transform.localPosition = new Vector3(0, 0.52f, 0);
            lbl.transform.localScale = new Vector3(1f / size / 400f, 1f / 0.17f / 400f, 1f / 0.07f / 400f);
            lbl.text.alignment = TextAlignmentOptions.Center; lbl.text.color = Color.black; lbl.text.fontStyle = FontStyles.Bold;
            lbl.SetText(label);
            MakeInteractable(go);
            return btn;
        }

        static void MakeInteractable(GameObject go)
        {
#if XRI_PRESENT
            if (go.GetComponent<XRBaseInteractable>() == null) go.AddComponent<XRSimpleInteractable>();
            if (go.GetComponent<XRIInteractableBridge>() == null) go.AddComponent<XRIInteractableBridge>();
#endif
        }

        static Gate Gate(Transform parent, string name, Vector3 pos, Quaternion rot, string label, bool locked, string lockedMsg = "")
        {
            var root = new GameObject(name).transform; root.SetParent(parent); root.SetPositionAndRotation(pos, rot);
            Box("Post L", root, new Vector3(-DoorW / 2 - 0.08f, DoorH / 2, 0), new Vector3(0.16f, DoorH, 0.25f), _trim);
            Box("Post R", root, new Vector3(DoorW / 2 + 0.08f, DoorH / 2, 0), new Vector3(0.16f, DoorH, 0.25f), _trim);
            Box("Lintel", root, new Vector3(0, DoorH + 0.1f, 0), new Vector3(DoorW + 0.32f, 0.2f, 0.25f), _trim);
            var panel = Box("Panel", root, new Vector3(0, DoorH / 2, 0), new Vector3(DoorW, DoorH, 0.08f), locked ? _warning : _accent);
            var display = WorldTextPanel.Create("Display", root, new Vector3(DoorW / 2 + 0.55f, 1.5f, -0.14f), Quaternion.identity, 0.6f, 0.4f, 20);
            var gate = panel.AddComponent<Gate>();
            gate.panel = panel.transform; gate.locked = locked; gate.gateName = label; gate.display = display;
            if (!string.IsNullOrEmpty(lockedMsg)) gate.lockedMessage = lockedMsg;
            MakeInteractable(panel);
            return gate;
        }

        static void Sign(Transform parent, string name, Vector3 pos, Quaternion rot, string text, float w = 2.2f, float h = 0.22f)
        {
            var p = WorldTextPanel.Create(name, parent, Vector3.zero, Quaternion.identity, w, h, 26, new Color(0.08f, 0.1f, 0.14f, 0.9f));
            p.transform.localPosition = pos; p.transform.localRotation = rot;
            p.text.alignment = TextAlignmentOptions.Center; p.text.color = new Color(1f, 0.85f, 0.3f); p.text.fontStyle = FontStyles.Bold;
            p.SetText(text);
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool collider = true, bool isStatic = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = isStatic;
            return go;
        }

        /// <summary>Open-air square area with compound walls; booleans mark which walls get a centred opening. south=false removes the wall.</summary>
        static void Area(Transform parent, string name, Vector3 c, float w, float d, bool north = false, bool? south = null, bool east = false, bool west = false, float floorThickness = 0.06f, Material floor = null)
        {
            var r = new GameObject(name).transform; r.SetParent(parent); r.position = c;
            Box("Pavement", r, new Vector3(0, -floorThickness / 2 + 0.01f, 0), new Vector3(w, floorThickness, d), floor != null ? floor : _pavement, isStatic: true);
            Wall(r, "Wall N", new Vector3(0, 0, d / 2), w, 0f, north);
            if (south != false) Wall(r, "Wall S", new Vector3(0, 0, -d / 2), w, 0f, south == true);
            Wall(r, "Wall E", new Vector3(w / 2, 0, 0), d, 90f, east);
            Wall(r, "Wall W", new Vector3(-w / 2, 0, 0), d, 90f, west);
        }

        static void Wall(Transform parent, string name, Vector3 localCenter, float length, float yRot, bool doorway)
        {
            var w = new GameObject(name).transform; w.SetParent(parent, false); w.localPosition = localCenter; w.localRotation = Quaternion.Euler(0, yRot, 0);
            if (!doorway) { Box("Segment", w, new Vector3(0, WallH / 2, 0), new Vector3(length, WallH, WallT), _wall, isStatic: true); return; }
            float side = (length - DoorW) / 2f;
            Box("Segment L", w, new Vector3(-(DoorW / 2 + side / 2), WallH / 2, 0), new Vector3(side, WallH, WallT), _wall, isStatic: true);
            Box("Segment R", w, new Vector3((DoorW / 2 + side / 2), WallH / 2, 0), new Vector3(side, WallH, WallT), _wall, isStatic: true);
        }

        static void Lane(Transform parent, string name, Vector3 a, Vector3 b, float width, bool capEnd = false)
        {
            var r = new GameObject(name).transform; r.SetParent(parent);
            Vector3 mid = (a + b) / 2f; float len = Vector3.Distance(a, b);
            r.position = mid; r.rotation = Quaternion.LookRotation(b - a);
            Box("Wall L", r, new Vector3(-width / 2, WallH / 2, 0), new Vector3(WallT, WallH, len), _wall, isStatic: true);
            Box("Wall R", r, new Vector3(width / 2, WallH / 2, 0), new Vector3(WallT, WallH, len), _wall, isStatic: true);
            if (capEnd) Box("End", r, new Vector3(0, WallH / 2, len / 2), new Vector3(width, WallH, WallT), _wall, isStatic: true);
        }

        /// <summary>Simple house block: walls + flat roof, optional doorway in the north wall.</summary>
        static void House(Transform parent, string name, Vector3 c, float w, float d, bool doorwayNorth = false, float height = 3.4f)
        {
            var r = new GameObject(name).transform; r.SetParent(parent); r.position = c;
            float half = height / 2f;
            // north wall (facade)
            var n = new GameObject("Facade").transform; n.SetParent(r, false); n.localPosition = new Vector3(0, 0, d / 2);
            if (!doorwayNorth) Box("Segment", n, new Vector3(0, half, 0), new Vector3(w, height, WallT), _houseWall, isStatic: true);
            else
            {
                float side = (w - DoorW) / 2f;
                Box("Segment L", n, new Vector3(-(DoorW / 2 + side / 2), half, 0), new Vector3(side, height, WallT), _houseWall, isStatic: true);
                Box("Segment R", n, new Vector3((DoorW / 2 + side / 2), half, 0), new Vector3(side, height, WallT), _houseWall, isStatic: true);
                Box("Header", n, new Vector3(0, DoorH + (height - DoorH) / 2, 0), new Vector3(DoorW, height - DoorH, WallT), _houseWall, isStatic: true);
            }
            Box("Wall S", r, new Vector3(0, half, -d / 2), new Vector3(w, height, WallT), _houseWall, isStatic: true);
            Box("Wall E", r, new Vector3(w / 2, half, 0), new Vector3(WallT, height, d), _houseWall, isStatic: true);
            Box("Wall W", r, new Vector3(-w / 2, half, 0), new Vector3(WallT, height, d), _houseWall, isStatic: true);
            Box("Roof", r, new Vector3(0, height + 0.05f, 0), new Vector3(w + 0.3f, 0.1f, d + 0.3f), _trim, isStatic: true);
            Box("Window", r, new Vector3(w * 0.25f, 1.8f, d / 2 + 0.11f), new Vector3(0.9f, 0.9f, 0.02f), _emissiveWhite, collider: false);
        }

        // ------------------------------------------------------------------ materials & lighting
        static void CreateMaterials()
        {
            Directory.CreateDirectory(MatDir);
            _road = Mat("Road", new Color(0.75f, 0.76f, 0.78f), 0.05f, 0.7f, tex: "asphalt", tiling: 0.5f);        // wet asphalt: glossy
            _pavement = Mat("Pavement", new Color(0.85f, 0.83f, 0.8f), 0.05f, 0.35f, tex: "pavement", tiling: 1f);
            _wall = Mat("Compound Wall", new Color(0.95f, 0.92f, 0.86f), 0.05f, 0.2f, tex: "plaster", tiling: 0.5f);
            _houseWall = Mat("House Wall", new Color(1f, 0.97f, 0.9f), 0.05f, 0.2f, tex: "plaster", tiling: 0.4f);
            _concrete = Mat("Concrete", new Color(0.8f, 0.8f, 0.78f), 0.05f, 0.3f, tex: "concrete", tiling: 0.5f);
            _roof = Mat("Roof", new Color(0.8f, 0.8f, 0.8f), 0.1f, 0.3f, tex: "roof", tiling: 0.5f);
            _courtyard = Mat("Courtyard", new Color(0.9f, 0.9f, 0.9f), 0.05f, 0.3f, tex: "courtyard", tiling: 0.6f);
            _glass = Mat("Window Glass", new Color(0.8f, 0.85f, 0.9f), 0.6f, 0.9f, tex: "glass", tiling: 1f);
            _trim = Mat("Trim", new Color(0.35f, 0.37f, 0.4f), 0.6f, 0.5f);
            _console = Mat("Console", new Color(0.12f, 0.14f, 0.18f), 0.3f, 0.45f);
            _accent = Mat("Accent Blue", new Color(0.15f, 0.45f, 0.9f), 0.2f, 0.5f);
            _warning = Mat("Warning Red", new Color(0.75f, 0.12f, 0.1f), 0.2f, 0.4f);
            _green = Mat("Green", new Color(0.15f, 0.7f, 0.3f), 0.2f, 0.5f);
            _grey = Mat("Grey", new Color(0.5f, 0.52f, 0.55f), 0.3f, 0.4f);
            _orange = Mat("Orange", new Color(0.95f, 0.5f, 0.1f), 0.2f, 0.5f);
            _cone = Mat("Cone Orange", new Color(1f, 0.4f, 0.05f), 0.1f, 0.4f, new Color(0.3f, 0.1f, 0f));
            _emissiveWhite = Mat("Emissive White", Color.white, 0f, 0.5f, new Color(1.2f, 1.2f, 1.1f));
            _skin = Mat("Skin", new Color(0.8f, 0.62f, 0.5f), 0f, 0.3f);
            _thobe = Mat("Thobe White", new Color(0.93f, 0.93f, 0.91f), 0f, 0.12f);
            _abaya = Mat("Abaya Black", new Color(0.05f, 0.05f, 0.06f), 0f, 0.18f);
            _vehicle = Mat("Vehicle Red", new Color(0.8f, 0.1f, 0.08f), 0.4f, 0.65f);
            _sand = Mat("Sandbag", new Color(0.93f, 0.86f, 0.68f), 0f, 0.08f, tex: "sack", tiling: 1f);
            _sandTorn = Mat("Sandbag Torn", new Color(0.62f, 0.52f, 0.38f), 0f, 0.08f, tex: "sack", tiling: 1f);
            _sandEmpty = Mat("Sandbag Empty", new Color(0.82f, 0.8f, 0.74f), 0f, 0.08f, tex: "sack", tiling: 1f);
            _metal = Mat("Metal", new Color(0.8f, 0.82f, 0.85f), 0.8f, 0.6f, tex: "metal", tiling: 1f);
            _palmTrunk = Mat("Palm Trunk", new Color(0.45f, 0.35f, 0.25f), 0f, 0.2f, tex: "burlap", tiling: 2f);
            _palmLeaf = Mat("Palm Leaf", new Color(0.2f, 0.45f, 0.2f), 0f, 0.35f);
            _water = Mat("Flood Water", new Color(0.34f, 0.27f, 0.17f, 0.9f), 0.05f, 0.93f, null, transparent: true);
            var ripples = TextureFactory.Get("water_height");
            if (ripples != null) { _water.EnableKeyword("_NORMALMAP"); _water.SetTexture("_BumpMap", ripples); _water.SetTextureScale("_BumpMap", new Vector2(14f, 3f)); _water.SetFloat("_BumpScale", 0.6f); }
            // Stage 11c: the flood water shader - see-through where the water is shallow (the ground shows), the full
            // muddy colour from about 40 cm deep; no hard line where it meets the ground
            var floodShader = Shader.Find("FloodResponse/FloodWater");
            if (floodShader != null)
            {
                _water.shader = floodShader;
                _water.color = new Color(0.34f, 0.27f, 0.17f, 0.9f);
                _water.SetFloat("_ClearDepth", 0.4f); _water.SetFloat("_ShallowAlpha", 0.12f); _water.SetFloat("_EdgeSoft", 0.03f);
                _water.renderQueue = 3000;
                EditorUtility.SetDirty(_water);
            }
            else Debug.LogWarning("Flood water: shader FloodResponse/FloodWater not found - the water stays on the Standard shader");

            string rainPath = MatDir + "/Rain_Particles.mat";
            _rain = AssetDatabase.LoadAssetAtPath<Material>(rainPath);
            if (_rain == null) { _rain = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply")); AssetDatabase.CreateAsset(_rain, rainPath); }
            _rain.SetColor("_TintColor", new Color(0.75f, 0.8f, 0.9f, 0.35f));
            // Stage 12a: the soft round particle texture (no texture = hard squares / hard-edged streaks)
            var softTex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (softTex != null) _rain.mainTexture = softTex;
            EditorUtility.SetDirty(_rain);

            string skyPath = MatDir + "/Overcast_Sky.mat";
            _sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (_sky == null || _sky.shader == null || _sky.shader.name != "Skybox/6 Sided")
            {
                if (_sky != null) AssetDatabase.DeleteAsset(skyPath);
                _sky = new Material(Shader.Find("Skybox/6 Sided")); AssetDatabase.CreateAsset(_sky, skyPath);
            }
            var side = TextureFactory.Get("sky_side"); var top = TextureFactory.Get("sky_top");
            _sky.SetTexture("_FrontTex", side); _sky.SetTexture("_BackTex", side); _sky.SetTexture("_LeftTex", side); _sky.SetTexture("_RightTex", side);
            _sky.SetTexture("_UpTex", top); _sky.SetTexture("_DownTex", top);
            _sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f)); _sky.SetFloat("_Exposure", 1.0f);
            EditorUtility.SetDirty(_sky);
            EnsureArabicFontAsset();
        }

        // ---------------------------------------------------------------- Stage 11d: Arabic letters in every text
        const string ArabicTtfPath = "Assets/Resources/Fonts/NotoSansArabic-Regular.ttf";
        const string ArabicFontAssetPath = "Assets/Resources/Fonts/NotoSansArabic SDF.asset";

        /// <summary>
        /// Stage 11d (Console: Arabic letters not found in LiberationSans SDF, drawn as squares on the truck and ambulance
        /// labels): a saved, dynamic TextMeshPro font asset made from Noto Sans Arabic (in the project, SIL OFL), added to
        /// TextMeshPro's global fallback list (TMP Settings), so every text with the default font finds the Arabic
        /// letters - in the editor, on the review shots and in play. Logs any Arabic letter of the labels still missing.
        /// </summary>
        static void EnsureArabicFontAsset()
        {
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ArabicFontAssetPath);
            if (fa == null)
            {
                var ttf = AssetDatabase.LoadAssetAtPath<Font>(ArabicTtfPath);
                if (ttf == null) { Debug.LogWarning("Arabic font: " + ArabicTtfPath + " not found - Arabic text will show as squares"); return; }
                fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                if (fa == null) { Debug.LogWarning("Arabic font: the font asset could not be made from " + ArabicTtfPath); return; }
                fa.name = "NotoSansArabic SDF";
                AssetDatabase.CreateAsset(fa, ArabicFontAssetPath);
                // the atlas and the material live inside the font asset file, or they are lost when it is saved
                if (fa.atlasTexture != null) { fa.atlasTexture.name = "NotoSansArabic SDF Atlas"; AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa); }
                if (fa.material != null) { fa.material.name = "NotoSansArabic SDF Material"; AssetDatabase.AddObjectToAsset(fa.material, fa); }
                EditorUtility.SetDirty(fa);
                AssetDatabase.SaveAssets();
            }
            var list = TMP_Settings.fallbackFontAssets;
            if (list != null && !list.Contains(fa))
            {
                list.Add(fa);
                EditorUtility.SetDirty(TMP_Settings.instance);
                AssetDatabase.SaveAssets();
            }
            // the shaped forms the labels use (presentation forms, as ArabicText makes them)
            string sample = ArabicText.PrepareRtl("الدفاع المدني") + ArabicText.PrepareRtl("إسعاف");
            string note;
            // (TMP 3.0.6: the overload with searchFallbacks / tryAddCharacter returns the missing ones as uint[])
            if (fa.HasCharacters(sample, out uint[] missing, false, true))
                note = "all Arabic letters of the vehicle labels found";
            else
            {
                var codes = new System.Text.StringBuilder();
                if (missing != null) foreach (var cp in missing) codes.Append(" \\u").Append(cp.ToString("X4"));
                note = "WARNING: still missing:" + codes;
            }
            EditorUtility.SetDirty(fa);
            Debug.Log("Arabic font (Stage 11d): " + ArabicFontAssetPath + " in TMP Settings' fallback list (" + (list != null ? list.Count : 0) + " fallback font(s)); " + note);
        }

        static Material Mat(string name, Color color, float metallic, float smoothness, Color? emission = null, bool transparent = false, string tex = null, float tiling = 1f)
        {
            string path = MatDir + "/" + name.Replace(' ', '_') + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
            m.color = color;
            if (!string.IsNullOrEmpty(tex))
            {
                string real = RealTexture(tex);
                if (real != null)
                {
                    m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(real);
                    var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(real.Replace("_diff_1k", "_nor_1k"));
                    if (nor != null) { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 0.8f); }
                    m.color = Color.white;
                }
                else m.mainTexture = TextureFactory.Get(tex);
                m.mainTextureScale = Vector2.one * tiling;
            }
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", smoothness);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emission ?? Color.black);
            if (transparent)
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Maps a generated-texture name to a CC0 Poly Haven texture in Assets/ArtPacks when the pack is present.</summary>
        static string RealTexture(string generatedName)
        {
            string ph;
            switch (generatedName)
            {
                case "asphalt":  ph = "asphalt_02"; break;
                case "plaster":  ph = "plastered_wall_02"; break;
                case "concrete": ph = "painted_concrete_02"; break;
                case "pavement": ph = "concrete_floor_02"; break;
                case "roof":     ph = "corrugated_iron_02"; break;
                case "burlap":   ph = "sand_01"; break;
                case "courtyard": ph = "cobblestone_floor_08"; break;
                default: return null;
            }
            string path = "Assets/ArtPacks/PolyHaven_Textures/" + ph + "_diff_1k.jpg";
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null ? path : null;
        }

        static void SetupLighting()
        {
            RenderSettings.skybox = _sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.56f, 0.59f, 0.65f);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 160f;
            RenderSettings.fogColor = new Color(0.7f, 0.72f, 0.76f);
            var sun = new GameObject("Overcast Light (Directional)").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 0.95f; sun.color = new Color(0.85f, 0.88f, 0.95f);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(52, 35, 0);
            RenderSettings.sun = sun;
            QualitySettings.shadowDistance = 35f;
        }

        /// <summary>Bloom, ambient occlusion, ACES tonemapping and a soft vignette (Post Processing Stack v2). Skipped if the package is missing.</summary>
        static void SetupPostProcessing(Systems s)
        {
#if POSTPROCESSING_PRESENT
            bool android = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            string profilePath = MatDir + "/PostProcess_Profile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(profilePath);
            if (profile != null) AssetDatabase.DeleteAsset(profilePath);
            profile = ScriptableObject.CreateInstance<PostProcessProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);

            var bloom = profile.AddSettings<Bloom>(); bloom.intensity.Override(1.6f); bloom.threshold.Override(1.05f); bloom.softKnee.Override(0.6f); bloom.fastMode.Override(android);
            AssetDatabase.AddObjectToAsset(bloom, profile);
            var grading = profile.AddSettings<ColorGrading>(); grading.tonemapper.Override(Tonemapper.ACES); grading.contrast.Override(10f); grading.saturation.Override(8f);
            grading.temperature.Override(-3f); grading.postExposure.Override(0.55f);
            AssetDatabase.AddObjectToAsset(grading, profile);
            var vignette = profile.AddSettings<Vignette>(); vignette.intensity.Override(0.12f); vignette.smoothness.Override(0.5f);
            AssetDatabase.AddObjectToAsset(vignette, profile);
            if (!android)
            {
                var ao = profile.AddSettings<AmbientOcclusion>(); ao.mode.Override(AmbientOcclusionMode.MultiScaleVolumetricObscurance); ao.intensity.Override(0.55f); ao.thicknessModifier.Override(1f);
                AssetDatabase.AddObjectToAsset(ao, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volGo = new GameObject("[Post-Processing Volume]");
            var vol = volGo.AddComponent<PostProcessVolume>();
            vol.isGlobal = true; vol.priority = 1f; vol.profile = profile;

            var resources = AssetDatabase.LoadAssetAtPath<PostProcessResources>("Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset");
            foreach (var rig in new[] { s.XrRig, s.DesktopRig })
            {
                if (rig == null) continue;
                foreach (var cam in rig.GetComponentsInChildren<Camera>(true))
                {
                    cam.allowHDR = true;
                    var layer = cam.gameObject.GetComponent<PostProcessLayer>() ?? cam.gameObject.AddComponent<PostProcessLayer>();
                    if (resources != null) layer.Init(resources);
                    layer.volumeTrigger = cam.transform;
                    layer.volumeLayer = ~0;
                    layer.antialiasingMode = PostProcessLayer.Antialiasing.None; // MSAA from Quality settings
                }
            }
#else
            Debug.Log("[Flood Response] Post Processing package not installed; skipping bloom/AO. Add com.unity.postprocessing to the manifest.");
#endif
        }

        /// <summary>Runs one build step; an exception is reported but does not abort the remaining steps.</summary>
        static readonly System.Collections.Generic.List<string> _report = new System.Collections.Generic.List<string>();

        static void Section(string name, System.Action step)
        {
            try { step(); }
            catch (System.Exception e)
            {
                string first = (e.StackTrace ?? "").Split('\n').Length > 0 ? (e.StackTrace ?? "").Split('\n')[0].Trim() : "";
                _report.Add(name + ": " + e.GetType().Name + ": " + e.Message + "  " + first);
                Debug.LogError("[Flood Response] Build step '" + name + "' failed: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
            }
        }

        static void ShowReport()
        {
            string msg = _report.Count == 0
                ? "Scene built with no errors.\nPress Play to test on the desktop rig."
                : "Scene built, but " + _report.Count + " step(s) failed and used fallbacks:\n\n" + string.Join("\n\n", _report) + "\n\n(Send a screenshot of this dialog to get it fixed.)";
            if (msg.Length > 1500) msg = msg.Substring(0, 1500) + "...";
            EditorUtility.DisplayDialog("Flood Response - build report", msg, "OK");
        }

        /// <summary>Imports TextMeshPro essential resources (default font) if they are not in the project yet.</summary>
        static void EnsureTmpEssentials()
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") != null) return;
            var type = System.Type.GetType("TMPro.TMP_PackageResourceImporter, Unity.TextMeshPro.Editor");
            var method = type != null ? type.GetMethod("ImportResources", new[] { typeof(bool), typeof(bool), typeof(bool) }) : null;
            if (method != null) { method.Invoke(null, new object[] { true, false, false }); AssetDatabase.Refresh(); }
            else Debug.LogWarning("[Flood Response] Could not import TMP Essentials automatically. Use Window > TextMeshPro > Import TMP Essential Resources, then rebuild the scene.");
        }

        /// <summary>Strips components whose script could not be found (e.g. optional sample scripts) to silence warnings.</summary>
        /// <summary>
        /// Stage 12b (the intro was missing after a rebuild): the builder's own code was saved after Unity last compiled
        /// it, so the build ran the old code. Before building, every script under Assets/Editor and Assets/Scripts is
        /// compared with its compiled assembly; if one is newer, Unity is asked to refresh and recompile and the build
        /// stops (run it again when the compile has finished). "Build anyway" is offered for a file that was only touched.
        /// </summary>
        static bool ScriptsUpToDate()
        {
            if (EditorApplication.isCompiling)
            {
                EditorUtility.DisplayDialog("Build Demo Scene", "Unity is still compiling the scripts.\nWait until it has finished, then run this menu item again.", "OK");
                return false;
            }
            string stale = null; System.DateTime staleTime = default, dllTime = default;
            foreach (var (dir, dll) in new[] { ("Assets/Editor", "FloodResponse.Editor.dll"), ("Assets/Scripts", "FloodResponse.Runtime.dll") })
            {
                string dllPath = Path.Combine("Library/ScriptAssemblies", dll);
                if (!File.Exists(dllPath) || !Directory.Exists(dir)) continue;
                var built = File.GetLastWriteTime(dllPath);
                foreach (var f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
                {
                    var t = File.GetLastWriteTime(f);
                    if (t > built.AddSeconds(2) && t > staleTime) { stale = f.Replace('\\', '/'); staleTime = t; dllTime = built; }
                }
            }
            if (stale == null) return true;
            int choice = EditorUtility.DisplayDialogComplex("Build Demo Scene",
                string.Format("{0} was changed at {1:HH:mm:ss}, after Unity last compiled the scripts ({2:HH:mm:ss}). The build would run the old code.\n\n" +
                              "Unity will now refresh and recompile. When it has finished, run Build Demo Scene again.", stale, staleTime, dllTime),
                "Recompile (recommended)", "Cancel", "Build anyway");
            if (choice == 0) { Debug.Log("[Flood Response] Scripts changed after the last compile (" + stale + "): refreshing - run Build Demo Scene again when the compile has finished."); AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate); return false; }
            return choice == 2;
        }

        /// <summary>
        /// Removes components whose script is missing. Stage 12b: some are inside prefab instances (the Urban buildings'
        /// shop-title decals carry a URP DecalProjector, which this Built-in project does not have), where they cannot be
        /// removed - those prefab instances are unpacked first (in the scene only; the prefab assets stay as they are).
        /// </summary>
        static void RemoveMissingScripts()
        {
            int removed = 0, unpacked = 0;
            foreach (var go in Object.FindObjectsOfType<GameObject>(true))
            {
                if (go == null || GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) == 0) continue;
                var outer = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                if (outer != null) { PrefabUtility.UnpackPrefabInstance(outer, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); unpacked++; }
            }
            foreach (var go in Object.FindObjectsOfType<GameObject>(true))
                if (go != null) removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            Debug.Log("[Flood Response] Removed " + removed + " missing-script component(s)" + (unpacked > 0 ? " (" + unpacked + " prefab instance(s) unpacked to reach them)." : "."));
        }

        // ------------------------------------------------------------------ skyline and street dressing
        static void BuildSkyline(Systems s)
        {
            var sky = new GameObject("[Skyline]").transform;
            // Taller backdrop buildings around the block
            Building(sky, new Vector3(-9, 0, -12), 8, 7, 3);
            Building(sky, new Vector3(8, 0, -13), 10, 7, 4);
            Building(sky, new Vector3(25, 0, -8), 8, 8, 3);
            Building(sky, new Vector3(26, 0, 8), 8, 8, 4);
            Building(sky, new Vector3(-10, 0, 10), 8, 8, 2);
            Building(sky, new Vector3(-12, 0, 24), 10, 8, 3);
            Building(sky, new Vector3(30, 0, 24), 12, 8, 5);
            Building(sky, new Vector3(2, 0, 34), 14, 8, 4);
            // Minaret silhouette in the distance
            var minaret = new GameObject("Minaret").transform; minaret.SetParent(sky); minaret.position = new Vector3(38, 0, 40);
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder); shaft.transform.SetParent(minaret, false); shaft.transform.localPosition = new Vector3(0, 14, 0); shaft.transform.localScale = new Vector3(2.2f, 14f, 2.2f); shaft.GetComponent<Renderer>().sharedMaterial = _concrete;
            var balcony = GameObject.CreatePrimitive(PrimitiveType.Cylinder); balcony.transform.SetParent(minaret, false); balcony.transform.localPosition = new Vector3(0, 22, 0); balcony.transform.localScale = new Vector3(3.4f, 0.3f, 3.4f); balcony.GetComponent<Renderer>().sharedMaterial = _concrete;
            var top = GameObject.CreatePrimitive(PrimitiveType.Sphere); top.transform.SetParent(minaret, false); top.transform.localPosition = new Vector3(0, 29.5f, 0); top.transform.localScale = new Vector3(2.6f, 3.2f, 2.6f); top.GetComponent<Renderer>().sharedMaterial = _concrete;
            // Palms along the streets and behind walls
            foreach (var p in new[] { new Vector3(-5.5f, 0, 5.5f), new Vector3(5.5f, 0, -5.5f), new Vector3(19.5f, 0, 2f), new Vector3(19.5f, 0, 12f),
                                      new Vector3(8.5f, 0, 12f), new Vector3(-5.5f, 0, -5f), new Vector3(7, 0, 17f), new Vector3(21, 0, 17f), new Vector3(24, 0, -2) })
                Palm(sky, p, 4.5f + (p.x * 0.37f + p.z * 0.11f) % 1.6f);
            // Kerbs along Street 12 and School Street
            Box("Kerb S12 L", sky, new Vector3(7, 0.06f, 1.25f), new Vector3(6, 0.12f, 0.25f), _concrete, isStatic: true);
            Box("Kerb S12 R", sky, new Vector3(7, 0.06f, -1.25f), new Vector3(6, 0.12f, 0.25f), _concrete, isStatic: true);
            // Traffic cones around the vehicle and the underpass
            foreach (var p in new[] { new Vector3(-3.2f, 0, -4.6f), new Vector3(3.2f, 0, -4.6f), new Vector3(-1.3f, 0, 3.2f), new Vector3(1.3f, 0, 3.2f) })
                Cone(sky, p);
            // Warning tape across the underpass between two posts
            Box("Tape post L", sky, new Vector3(-1.3f, 0.5f, 3.0f), new Vector3(0.06f, 1f, 0.06f), _metal);
            Box("Tape post R", sky, new Vector3(1.3f, 0.5f, 3.0f), new Vector3(0.06f, 1f, 0.06f), _metal);
            Box("Tape", sky, new Vector3(0, 0.9f, 3.0f), new Vector3(2.6f, 0.08f, 0.01f), _orange, collider: false);
        }

        const bool UseKenneyHouses = false; // Kenney cartoon houses clash with the textured look; kept as an option
        static int _buildingIndex;
        static void Building(Transform parent, Vector3 c, float w, float d, int floors)
        {
            string[] kenney = { "building-small-a", "building-small-b", "building-small-c", "building-small-d" };
            if (UseKenneyHouses && ArtLibrary.Has("building-small-a"))
            {
                // two Kenney houses side by side fill the footprint of one backdrop block
                for (int i = 0; i < 2; i++)
                {
                    string name = kenney[(_buildingIndex++) % kenney.Length];
                    Vector3 pos = c + new Vector3((i == 0 ? -0.26f : 0.26f) * w, 0, 0);
                    ArtLibrary.Place(parent, pos, (c.x + c.z) % 2 == 0 ? 0f : 180f, w * 0.5f, 0, true, "House (Kenney " + name + ")", name);
                }
                return;
            }
            float h = floors * 3.2f;
            var r = new GameObject("Building").transform; r.SetParent(parent); r.position = c;
            Box("Body", r, new Vector3(0, h / 2, 0), new Vector3(w, h, d), _concrete, isStatic: true);
            Box("Roof edge", r, new Vector3(0, h + 0.2f, 0), new Vector3(w + 0.4f, 0.4f, d + 0.4f), _roof, isStatic: true);
            Box("Water tank", r, new Vector3(w * 0.25f, h + 0.9f, 0), new Vector3(1.2f, 1.2f, 1.2f), _metal, isStatic: true);
            // window grid on all four faces
            for (int f = 0; f < floors; f++)
            {
                float y = f * 3.2f + 1.9f;
                for (float x = -w / 2 + 1.2f; x < w / 2 - 0.6f; x += 2.2f)
                {
                    Box("Win", r, new Vector3(x, y, d / 2 + 0.03f), new Vector3(1.2f, 1.3f, 0.05f), _glass, collider: false, isStatic: true);
                    Box("Win", r, new Vector3(x, y, -d / 2 - 0.03f), new Vector3(1.2f, 1.3f, 0.05f), _glass, collider: false, isStatic: true);
                }
                for (float z = -d / 2 + 1.2f; z < d / 2 - 0.6f; z += 2.2f)
                {
                    Box("Win", r, new Vector3(w / 2 + 0.03f, y, z), new Vector3(0.05f, 1.3f, 1.2f), _glass, collider: false, isStatic: true);
                    Box("Win", r, new Vector3(-w / 2 - 0.03f, y, z), new Vector3(0.05f, 1.3f, 1.2f), _glass, collider: false, isStatic: true);
                }
                // AC unit per floor
                Box("AC", r, new Vector3(w / 2 + 0.3f, y - 0.9f, -d / 2 + 1f), new Vector3(0.6f, 0.5f, 0.5f), _metal, isStatic: true);
            }
        }

        static int _palmIndex;
        static void Palm(Transform parent, Vector3 pos, float height)
        {
            string[] names = { "palmtree_1", "palmtree_2", "palmtree_3", "palmtree_4", "palm" };
            string pick = names[_palmIndex++ % 4];
            if (ArtLibrary.Place(parent, pos, pos.x * 40f, Mathf.Clamp(height, 5f, 6.2f), 1, true, "Palm (model)", true, pick, "palm") != null) return;
            var r = new GameObject("Palm").transform; r.SetParent(parent); r.position = pos; r.rotation = Quaternion.Euler(0, pos.x * 40f, 0);
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder); trunk.transform.SetParent(r, false);
            trunk.transform.localPosition = new Vector3(0, height / 2, 0); trunk.transform.localRotation = Quaternion.Euler(0, 0, 4f);
            trunk.transform.localScale = new Vector3(0.35f, height / 2, 0.35f); trunk.GetComponent<Renderer>().sharedMaterial = _palmTrunk;
            Object.DestroyImmediate(trunk.GetComponent<Collider>()); trunk.AddComponent<CapsuleCollider>();
            var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere); crown.transform.SetParent(r, false); crown.transform.localPosition = new Vector3(0.15f, height, 0);
            crown.transform.localScale = Vector3.one * 0.5f; crown.GetComponent<Renderer>().sharedMaterial = _palmTrunk; Object.DestroyImmediate(crown.GetComponent<Collider>());
            for (int i = 0; i < 8; i++)
            {
                var leaf = GameObject.CreatePrimitive(PrimitiveType.Capsule); leaf.name = "Frond"; leaf.transform.SetParent(crown.transform, false);
                leaf.transform.localRotation = Quaternion.Euler(0, i * 45f, 0) * Quaternion.Euler(0, 0, 62f);
                leaf.transform.localPosition = leaf.transform.localRotation * new Vector3(0, 2.6f, 0);
                leaf.transform.localScale = new Vector3(0.55f, 2.8f, 0.12f);
                leaf.GetComponent<Renderer>().sharedMaterial = _palmLeaf; Object.DestroyImmediate(leaf.GetComponent<Collider>());
            }
        }

        static void Cone(Transform parent, Vector3 pos)
        {
            if (ArtLibrary.Place(parent, pos, 0f, 0.7f, 1, true, "Traffic cone (model)", "trafficcone", "traffic_cone", "cone") != null) return;
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); c.name = "Traffic cone"; c.transform.SetParent(parent); c.transform.position = pos + Vector3.up * 0.3f;
            c.transform.localScale = new Vector3(0.28f, 0.3f, 0.28f); c.GetComponent<Renderer>().sharedMaterial = _cone;
            var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder); band.transform.SetParent(c.transform, false); band.transform.localPosition = new Vector3(0, 0.3f, 0);
            band.transform.localScale = new Vector3(1.05f, 0.12f, 1.05f); band.GetComponent<Renderer>().sharedMaterial = _emissiveWhite; Object.DestroyImmediate(band.GetComponent<Collider>());
            var baseP = GameObject.CreatePrimitive(PrimitiveType.Cube); baseP.transform.SetParent(c.transform, false); baseP.transform.localPosition = new Vector3(0, -0.95f, 0);
            baseP.transform.localScale = new Vector3(1.6f, 0.1f, 1.6f); baseP.GetComponent<Renderer>().sharedMaterial = _console; Object.DestroyImmediate(baseP.GetComponent<Collider>());
        }
    }
}
