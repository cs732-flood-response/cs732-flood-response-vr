using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Optional realistic facades: when the "Urban City Buildings Pack" (Asset Store, by Chandan Kumar Singh) is imported,
    /// its buildings replace the CITY package buildings along the mission street. The pack's materials are URP Shader
    /// Graph materials, so they are switched to FloodResponse/UrbanBuilding (Built-in) first. Missing pack = nothing changes.
    /// </summary>
    public static partial class SceneBuilder
    {
        const string UrbanRoot = "Assets/Chandan kumar singh/Art";
        static readonly string[] UrbanBuildings =
        {
            // only buildings with a clear street front (shop canopies, entrances); UB_05 has fire escapes on the sides and
            // UB_12 is blank on every side, so they are not used
            "UB_03", "UB_07", "UB_11", "UB_04", "UB_08", "UB_10",
        };

        static bool UrbanPackAvailable() => AssetDatabase.IsValidFolder(UrbanRoot + "/Urban City Buildings");

        // ------------------------------------------------------------------ materials
        [MenuItem("Flood Response/Art Packs/Convert Urban Buildings Materials", priority = 60)]
        public static void ConvertUrbanMaterials()
        {
            if (!UrbanPackAvailable()) { Debug.Log("[Flood Response] Urban City Buildings Pack not found."); return; }
            var building = Shader.Find("FloodResponse/UrbanBuilding");
            var standard = Shader.Find("Standard");
            if (building == null) { Debug.LogWarning("[Flood Response] Shader FloodResponse/UrbanBuilding missing."); return; }
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Chandan kumar singh" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == building) continue;
                string sn = m.shader != null ? m.shader.name : "";
                bool broken = m.shader == null || sn.Contains("InternalError") || sn.StartsWith("Universal") || sn.StartsWith("Shader Graphs") || sn.Contains("Hidden");
                if (!broken) continue;

                var tex = SavedTextures(m); var col = SavedColors(m); var fl = SavedFloats(m);
                bool urban = tex.ContainsKey("_Normal_Map") || tex.ContainsKey("_BaseMap2") || col.ContainsKey("_BaseColor2");
                if (urban)
                {
                    m.shader = building;
                    SetTex(m, "_BaseMap", tex); SetTex(m, "_BaseMap2", tex); SetTex(m, "_Normal_Map", tex);
                    if (col.TryGetValue("_BaseColor", out var c)) m.SetColor("_BaseColor", c);
                    if (col.TryGetValue("_Tiling", out var t)) m.SetVector("_Tiling", t);
                    if (col.TryGetValue("_Offset", out var o)) m.SetVector("_Offset", o);
                    if (fl.TryGetValue("_MAP2_UV", out var uv2)) m.SetFloat("_MAP2_UV", uv2);
                    if (fl.TryGetValue("_Normal_Strength", out var ns)) m.SetFloat("_Normal_Strength", ns);
                    if (fl.TryGetValue("_Smoothness", out var sm)) m.SetFloat("_Smoothness", sm);
                    // a few materials use map 2 as a second colour layer, not as occlusion
                    bool aoMap = tex.TryGetValue("_BaseMap2", out var t2) && t2 != null && t2.name.ToUpperInvariant().Contains("AO");
                    m.SetFloat("_AOStrength", aoMap ? 1f : 0f);
                }
                else
                {
                    // URP/Lit (or another URP graph): plain Standard with the same maps
                    m.shader = standard;
                    if (tex.TryGetValue("_BaseMap", out var bm) && bm != null) m.mainTexture = bm;
                    if (col.TryGetValue("_BaseColor", out var bc)) m.color = bc;
                    if (tex.TryGetValue("_BumpMap", out var nm) && nm != null) { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", nm); }
                    if (fl.TryGetValue("_Smoothness", out var s2)) m.SetFloat("_Glossiness", s2 * 0.7f);
                    if (fl.TryGetValue("_AlphaClip", out var ac) && ac > 0.5f)
                    {
                        m.SetFloat("_Mode", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                        if (fl.TryGetValue("_Cutoff", out var co)) m.SetFloat("_Cutoff", co);
                    }
                }
                EditorUtility.SetDirty(m); n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Flood Response] Converted " + n + " Urban City Buildings materials to the Built-in pipeline.");
        }

        static void SetTex(Material m, string name, Dictionary<string, Texture> tex)
        {
            if (tex.TryGetValue(name, out var t) && t != null) m.SetTexture(name, t);
        }

        static Dictionary<string, Texture> SavedTextures(Material m)
        {
            var d = new Dictionary<string, Texture>();
            var arr = new SerializedObject(m).FindProperty("m_SavedProperties.m_TexEnvs");
            for (int i = 0; arr != null && i < arr.arraySize; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                d[e.FindPropertyRelative("first").stringValue] = e.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
            }
            return d;
        }

        static Dictionary<string, Color> SavedColors(Material m)
        {
            var d = new Dictionary<string, Color>();
            var arr = new SerializedObject(m).FindProperty("m_SavedProperties.m_Colors");
            for (int i = 0; arr != null && i < arr.arraySize; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                d[e.FindPropertyRelative("first").stringValue] = e.FindPropertyRelative("second").colorValue;
            }
            return d;
        }

        static Dictionary<string, float> SavedFloats(Material m)
        {
            var d = new Dictionary<string, float>();
            var arr = new SerializedObject(m).FindProperty("m_SavedProperties.m_Floats");
            for (int i = 0; arr != null && i < arr.arraySize; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                d[e.FindPropertyRelative("first").stringValue] = e.FindPropertyRelative("second").floatValue;
            }
            return d;
        }

        // ------------------------------------------------------------------ placement
        /// <summary>
        /// Every CITY building that faces the mission street (x -322..-215) is hidden and its plot is refilled with Urban
        /// buildings, front aligned to the old facade line and turned to face the street. Cross streets stay open because
        /// only existing plots are refilled.
        /// </summary>
        static void ReplaceStreetBuildings()
        {
            if (!UrbanPackAvailable()) return;
            ConvertUrbanMaterials();

            var prefabs = new List<GameObject>();
            foreach (var name in UrbanBuildings)
            {
                foreach (var guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { UrbanRoot + "/Urban City Buildings" }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(guid);
                    if (p.Contains("Mobile_Prefab") || System.IO.Path.GetFileNameWithoutExtension(p) != name) continue;
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (go != null) { prefabs.Add(go); break; }
                }
            }
            if (prefabs.Count == 0) { _report.Add("urban buildings: no prefabs found"); return; }

            // the CITY buildings along the street
            var plots = new List<Bounds>();
            var hide = new List<GameObject>();
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name.StartsWith("[")) continue;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var go = t.gameObject;
                    if (!go.activeInHierarchy || !PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                    string src = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(go));
                    if (!src.Contains("/Prefabs/Buildings/")) continue;
                    var b = ArtLibrary.RendererBounds(go);
                    if (b.max.x < -322f || b.min.x > -215f) continue;                 // outside the mission street
                    bool south = b.center.z < StreetZ;
                    float front = south ? b.max.z : b.min.z;
                    if (Mathf.Abs(front - StreetZ) > 14f) continue;                     // not facing this street
                    plots.Add(b); hide.Add(go);
                }
            }
            foreach (var go in hide) go.SetActive(false);

            var parent = new GameObject("Urban Buildings (street)").transform;
            int next = 0, placed = 0;
            foreach (var b in plots)
            {
                bool south = b.center.z < StreetZ;
                float front = south ? b.max.z : b.min.z;
                float x = b.min.x, end = b.max.x;
                int guard = 0;
                while (end - x > 4f && guard++ < 8)
                {
                    var prefab = prefabs[next % prefabs.Count]; next++;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                    inst.name = "Urban Building " + prefab.name;
                    FaceStreet(inst, south);
                    var ib = ArtLibrary.RendererBounds(inst);
                    float width = ib.size.x;
                    if (width > (end - x) + 2.5f && guard > 1) { Object.DestroyImmediate(inst); continue; }
                    // left edge at x, facade on the old front line, base on the ground
                    float groundY = G(x + width / 2f, south ? front + 1.2f : front - 1.2f).y;
                    Vector3 shift = new Vector3(x - ib.min.x, groundY - ib.min.y, south ? front - ib.max.z : front - ib.min.z);
                    inst.transform.position += shift;
                    PrepareUrbanInstance(inst);
                    GameObjectUtility.SetStaticEditorFlags(inst, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                    x += width; placed++;
                }
            }
            Debug.Log("[Flood Response] Replaced " + hide.Count + " street buildings with " + placed + " Urban City buildings.");
        }

        static Material _invisible;

        /// <summary>
        /// Keeps only the full-detail level (no LOD popping while walking), hides the pack's own pavement / grass strip
        /// (it lies exactly on the city sidewalk and flickered), and lights the facades without the city's dark baked probes.
        /// </summary>
        static void PrepareUrbanInstance(GameObject inst)
        {
            foreach (var lg in inst.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = lg.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null) r.gameObject.SetActive(false);
                lg.enabled = false;
            }
            if (_invisible == null)
            {
                string path = MatDir + "/Invisible.mat";
                _invisible = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (_invisible == null)
                {
                    _invisible = new Material(Shader.Find("Standard"));
                    _invisible.SetFloat("_Mode", 2f);
                    _invisible.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _invisible.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _invisible.SetInt("_ZWrite", 0);
                    _invisible.EnableKeyword("_ALPHABLEND_ON");
                    _invisible.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    _invisible.color = new Color(1, 1, 1, 0);
                    AssetDatabase.CreateAsset(_invisible, path);
                }
            }
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.ToLowerInvariant();
                    if (n.Contains("pavement") || n.Contains("grass") || n.Contains("sidewalk") || n.Contains("footpath") || n.Contains("road"))
                    { mats[i] = _invisible; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        /// <summary>
        /// Turns a building so its shop front faces the street. Each building is one mesh with several materials, so the
        /// front is found from the canopy / shop-entrance sub-meshes (their own bounds), with a geometry-detail fallback.
        /// </summary>
        static void FaceStreet(GameObject inst, bool southSide)
        {
            var all = ArtLibrary.RendererBounds(inst);
            Vector3 sum = Vector3.zero; float wsum = 0f;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
                if (r == null || mesh == null || !r.gameObject.activeInHierarchy) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.ToLowerInvariant();
                    if (!(n.Contains("canopy") || n.Contains("entrance"))) continue;
                    var sb = mesh.GetSubMesh(i).bounds;
                    float w = Mathf.Max(0.01f, sb.size.x * sb.size.z + sb.size.y);
                    sum += mf.transform.TransformPoint(sb.center) * w; wsum += w;
                }
            }
            Vector3 frontDir;
            if (wsum > 0f)
            {
                var d = sum / wsum - all.center; d.y = 0f;
                frontDir = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
            }
            else frontDir = DetailSide(inst, all);
            Vector3 want = southSide ? Vector3.forward : Vector3.back;    // south row looks north (+z), north row looks south
            inst.transform.Rotate(Vector3.up, Vector3.SignedAngle(frontDir, want, Vector3.up), Space.World);
        }

        /// <summary>Fallback: the side with the most geometry close to it (windows, trims, canopies) is the front.</summary>
        static Vector3 DetailSide(GameObject inst, Bounds all)
        {
            var dirs = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            var count = new int[4];
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (p.z > all.max.z - 2f) count[0]++;
                    if (p.z < all.min.z + 2f) count[1]++;
                    if (p.x > all.max.x - 2f) count[2]++;
                    if (p.x < all.min.x + 2f) count[3]++;
                }
            }
            int best = 0; for (int i = 1; i < 4; i++) if (count[i] > count[best]) best = i;
            return dirs[best];
        }
    }
}
