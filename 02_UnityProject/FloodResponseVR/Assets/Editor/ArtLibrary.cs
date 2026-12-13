using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Finds 3D models under Assets/ArtPacks by name and places them scaled to a real-world size.
    /// Every call has a primitive fallback in SceneBuilder, so the scene always builds even when a pack is missing.
    /// Model files (OBJ/FBX/GLB) are matched by file name, case-insensitive, with "contains" semantics.
    /// </summary>
    public static class ArtLibrary
    {
        const string Root = "Assets/ArtPacks";
        static Dictionary<string, string> _index;

        /// <summary>Build a name -> asset path index of all model files under Assets/ArtPacks.</summary>
        static void EnsureIndex()
        {
            if (_index != null) return;
            _index = new Dictionary<string, string>();
            if (!AssetDatabase.IsValidFolder(Root)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string key = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (!_index.ContainsKey(key)) _index[key] = path;
            }
        }

        public static void ResetIndex() => _index = null;

        public static bool Has(params string[] candidates) => Find(candidates) != null;

        /// <summary>Returns the asset path of the first candidate found (exact name first, then contains).</summary>
        public static string Find(params string[] candidates)
        {
            EnsureIndex();
            foreach (var c in candidates)
            {
                string k = c.ToLowerInvariant();
                if (_index.TryGetValue(k, out var exact)) return exact;
            }
            foreach (var c in candidates)
            {
                string k = c.ToLowerInvariant();
                foreach (var kv in _index) if (kv.Key.Contains(k)) return kv.Value;
            }
            return null;
        }

        /// <summary>
        /// Instantiates the model, scales it uniformly so that its bounds match targetSize on the given axis
        /// (0 = x, 1 = y, 2 = z), places its bounds-bottom at position and optionally adds a box collider.
        /// Returns null when no candidate exists.
        /// </summary>
        /// <summary>Optional sink for warnings (the scene builder shows them in its build report).</summary>
        public static System.Action<string> OnWarning;

        public static GameObject Place(Transform parent, Vector3 position, float yRotation, float targetSize, int axis,
                                       bool collider, string nameInScene, params string[] candidates)
            => Place(parent, position, yRotation, targetSize, axis, collider, nameInScene, false, candidates);

        public static GameObject Place(Transform parent, Vector3 position, float yRotation, float targetSize, int axis,
                                       bool collider, string nameInScene, bool expectTall, params string[] candidates)
        {
            GameObject go = null;
            try { return PlaceInternal(parent, position, yRotation, targetSize, axis, collider, nameInScene, expectTall, out go, candidates); }
            catch (System.Exception e)
            {
                string w = "Could not place '" + nameInScene + "' (" + e.GetType().Name + ": " + e.Message + "). Using primitive fallback.";
                Debug.LogWarning("[ArtLibrary] " + w);
                OnWarning?.Invoke(w);
                if (go != null) Object.DestroyImmediate(go);
                return null;
            }
        }

        static GameObject PlaceInternal(Transform parent, Vector3 position, float yRotation, float targetSize, int axis,
                                        bool collider, string nameInScene, bool expectTall, out GameObject created, params string[] candidates)
        {
            created = null;
            string path = Find(candidates);
            if (path == null) return null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            created = go;
            go.name = nameInScene;
            go.transform.SetParent(parent);
            // keep the importer's root rotation (Blender/Z-up files carry a -90 X correction there)
            go.transform.position = Vector3.zero; go.transform.localScale = Vector3.one;

            Bounds b = RendererBounds(go);
            // Up-axis safety for tall objects (palms, lamps, people, signs): the tallest extent must be Y.
            if (expectTall)
            {
                if (b.size.z > b.size.y * 1.3f && b.size.z >= b.size.x) { go.transform.Rotate(Vector3.right, -90f, Space.World); b = RendererBounds(go); }
                else if (b.size.x > b.size.y * 1.3f && b.size.x > b.size.z) { go.transform.Rotate(Vector3.forward, 90f, Space.World); b = RendererBounds(go); }
            }
            float current = axis == 0 ? b.size.x : axis == 1 ? b.size.y : b.size.z;
            float scale = current > 0.0001f ? targetSize / current : 1f;
            go.transform.localScale = Vector3.one * scale;
            b = RendererBounds(go);
            // bottom-centre of the bounds at the requested position
            Vector3 bottomCentre = new Vector3(b.center.x, b.min.y, b.center.z);
            go.transform.position += position - bottomCentre;
            go.transform.RotateAround(position, Vector3.up, yRotation);

            foreach (var mc in go.GetComponentsInChildren<MeshCollider>()) Object.DestroyImmediate(mc);
            if (collider && expectTall)
            {
                // tall props (palms, lamps, signs): block the player at the trunk/pole only, never the crown or head,
                // otherwise the crown's box swallows nearby console buttons for the desktop and XR aim rays
                AddTrunkCollider(go);
            }
            else if (collider)
            {
                // size the box in the model's own local space: imported models often carry a -90 X root rotation, so
                // dividing world-axis bounds by lossyScale swapped height and depth (e.g. a 2 m tall cabinet got a 2 m deep box)
                var lb = LocalBounds(go);
                var col = go.AddComponent<BoxCollider>();
                col.center = lb.center;
                col.size = lb.size;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        public static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Bounds of all meshes under go, expressed in go's local space (for a BoxCollider on go).</summary>
        public static Bounds LocalBounds(GameObject go)
        {
            var root = go.transform;
            bool any = false; Bounds lb = new Bounds();
            void Add(Vector3 worldPoint)
            {
                Vector3 p = root.InverseTransformPoint(worldPoint);
                if (!any) { lb = new Bounds(p, Vector3.zero); any = true; } else lb.Encapsulate(p);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                Bounds mb; Transform t;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) { mb = mf.sharedMesh.bounds; t = r.transform; }
                else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) { mb = smr.sharedMesh.bounds; t = r.transform; }
                else { mb = r.bounds; t = null; }   // already world-space
                Vector3 c = mb.center, e = mb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    Add(t != null ? t.TransformPoint(corner) : corner);
                }
            }
            return any ? lb : new Bounds(Vector3.zero, Vector3.one);
        }

        const string TrunkColliderName = "Trunk collider";
        const float TrunkWidth = 0.4f;
        const float TrunkSampleHeight = 1.0f;

        /// <summary>
        /// Adds an upright 0.4 m box collider at the base of the trunk/pole, full height of the model, on a child with unit
        /// world scale (models are imported at odd scales and with a -90 X correction, so the root's axes are not usable).
        /// The trunk centre is the average of the mesh vertices in the lowest metre of the model.
        /// </summary>
        public static GameObject AddTrunkCollider(GameObject go)
        {
            Bounds b = RendererBounds(go);
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null) continue;
                var m = mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    Vector3 w = m.MultiplyPoint3x4(v);
                    if (w.y <= b.min.y + TrunkSampleHeight) { sum += w; n++; }
                }
            }
            Vector3 baseCentre = n > 0 ? sum / n : b.center;

            var child = new GameObject(TrunkColliderName);
            child.transform.SetParent(go.transform, false);
            child.transform.position = new Vector3(baseCentre.x, b.min.y + b.size.y / 2f, baseCentre.z);
            child.transform.rotation = Quaternion.identity;
            Vector3 ls = go.transform.lossyScale;
            child.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);   // uniform import scale -> unit world scale
            var col = child.AddComponent<BoxCollider>();
            col.size = new Vector3(TrunkWidth, b.size.y, TrunkWidth);
            GameObjectUtility.SetStaticEditorFlags(child, StaticEditorFlags.BatchingStatic);
            return child;
        }

        // names given by SceneBuilder to tall props placed with a collider (expectTall = true)
        static readonly string[] TallPropNames = { "Palm (model)", "Lamp (model)", "Stop sign", "No parking sign", "Traffic light" };

        /// <summary>
        /// One-off fix for scenes built before trunk colliders existed: replaces the whole-bounds box collider of every
        /// tall prop in the open scene with a trunk collider. Undoable; save the scene afterwards.
        /// </summary>
        [MenuItem("Flood Response/Fix Tall Prop Colliders (open scene)", priority = 61)]
        public static void FixTallPropCollidersInOpenScene()
        {
            int fixedCount = 0;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (System.Array.IndexOf(TallPropNames, t.name) < 0) continue;
                    var box = t.GetComponent<BoxCollider>();
                    if (box == null || t.Find(TrunkColliderName) != null) continue;
                    Undo.DestroyObjectImmediate(box);
                    var child = AddTrunkCollider(t.gameObject);
                    Undo.RegisterCreatedObjectUndo(child, "Fix tall prop colliders");
                    fixedCount++;
                }
            }
            if (fixedCount > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Flood Response] Replaced " + fixedCount + " tall-prop box collider(s) with trunk colliders. Save the scene to keep the change.");
        }

        /// <summary>Lists what the index contains (menu helper for the team).</summary>
        [MenuItem("Flood Response/Art Packs/List Available Models", priority = 50)]
        public static void ListModels()
        {
            ResetIndex(); EnsureIndex();
            var sb = new System.Text.StringBuilder("[ArtLibrary] " + _index.Count + " model(s) under " + Root + "\n");
            foreach (var kv in _index) sb.AppendLine(kv.Key + "  ->  " + kv.Value);
            Debug.Log(sb.ToString());
        }
    }
}
