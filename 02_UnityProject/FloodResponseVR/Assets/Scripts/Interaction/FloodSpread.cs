using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// The empty lots and alleys beside the street (the staging lot west of the pharmacy among them) are flooded from the
    /// start, but shallow: they lie slightly higher than the street, so they hold only ankle-deep water (about 6 cm at the
    /// start, rising slowly to about 15 cm), always shallower than the street, where the deep water and the current are.
    /// Each area is one water surface: a short ramp at the lot's mouth, from the street water down to the lot water (so the
    /// two never meet in a step), then flat to the back of the lot, with a foam line where the ramp ends.
    /// The meshes are made at run time (6 vertices each); Preview shows a given moment in the editor (review shots).
    /// Stage 10h: the lots are DRY at the start (Reem: they flood later in the game): no water until spreadFrom of the time
    /// limit and until the street water is over the kerb (kerbY), then it rises from startDepth to endDepth.
    /// </summary>
    public class FloodSpread : MonoBehaviour
    {
        [System.Serializable]
        public class Area
        {
            public string name;
            [Tooltip("World x range of the area, the z where the flood enters it (the street side) and how far back it goes.")]
            public float x0, x1, startZ, depth = 6f;
            [Tooltip("+1: the area lies towards +z from startZ (north side of the street), -1: towards -z (south side).")]
            public int dir = 1;
            [Tooltip("World height of the lot's ground.")]
            public float groundY;
            public MeshFilter surface;
            public MeshFilter edge;
            [System.NonSerialized] public Mesh surfaceMesh, edgeMesh;
        }

        public Area[] areas = new Area[0];
        [Tooltip("The street flood surface (its height is the street water level).")]
        public Transform water;
        [Tooltip("Water depth in the lots at the start and at the end of the time limit (metres above the lot ground).")]
        public float startDepth = 0.06f, endDepth = 0.15f;
        [Tooltip("The lot water always stays at least this much below the street water.")]
        public float belowStreet = 0.02f;
        public float rampLength = 2f, edgeWidth = 0.4f, lift = 0.003f;
        [Tooltip("Metres per texture repeat, like the street water plane (120 x 26 m). Used only when uvMap is not set.")]
        public Vector2 uvMetres = new Vector2(120f, 26f);
        [Tooltip("Stage 10h: the street water plane's own UV mapping, u = x * uvMap.x + uvMap.y, v = z * uvMap.z + uvMap.w " +
                 "(world metres), so the ripples line up with the street water and run the same way.")]
        public Vector4 uvMap = Vector4.zero;
        [Header("Dry at the start (Stage 10h)")]
        [Tooltip("World height of the raised pavements: the lots stay dry while the street water is below it.")]
        public float kerbY = float.NaN;
        [Tooltip("Share of the time limit before which the lots stay dry (0.5 of 20 min = minute 10).")]
        [Range(0f, 0.95f)] public float spreadFrom = 0.5f;

        float _builtLot = float.NaN, _builtStreet = float.NaN;

        /// <summary>The lot water depth now (metres above the lot ground).</summary>
        public float LotDepth { get; private set; }

        void Start()
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);       // the meshes are in world coordinates
            Apply(0f);
        }

        void Update()
        {
            var mm = MissionManager.Instance;
            float t = 0f;
            if (mm != null && mm.timeLimitSeconds > 0f)
            {
                t = Mathf.Clamp01(mm.State.ElapsedSeconds / mm.timeLimitSeconds);
                if (mm.State.Phase == MissionPhase.Complete) t = Mathf.Min(t, 0.6f);          // same as the street water
            }
            Apply(t);
        }

        /// <summary>Editor / review shots: the lots at time fraction t (0..1) with the street water at world height waterY.</summary>
        public void Preview(float t, float waterY)
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _builtLot = float.NaN;
            Build(Mathf.Clamp01(t), waterY);
        }

        /// <summary>Lot water depth at time fraction t; below 0 = still dry (before spreadFrom).</summary>
        float Wanted(float t) => t < spreadFrom ? -1f : Mathf.Lerp(startDepth, endDepth, Mathf.InverseLerp(spreadFrom, 1f, t));

        bool Dry(float t, float streetY) => Wanted(t) < 0f || (!float.IsNaN(kerbY) && streetY < kerbY);

        void Apply(float t)
        {
            float streetY = water != null ? water.position.y : 0f;
            float lot = Dry(t, streetY) ? -1f : Wanted(t);
            if (!float.IsNaN(_builtLot) && Mathf.Abs(lot - _builtLot) < 0.002f && Mathf.Abs(streetY - _builtStreet) < 0.002f) return;
            Build(t, streetY);
        }

        void Build(float t, float streetY)
        {
            _builtStreet = streetY;
            if (Dry(t, streetY))
            {
                // Stage 10h: the lots are dry until the street water comes over the kerb (about minute 10)
                _builtLot = -1f; LotDepth = 0f;
                if (areas != null)
                    foreach (var a in areas)
                    {
                        if (a == null) continue;
                        if (a.surface != null) { var r = a.surface.GetComponent<MeshRenderer>(); if (r != null) r.enabled = false; }
                        if (a.edge != null) { var r = a.edge.GetComponent<MeshRenderer>(); if (r != null) r.enabled = false; }
                    }
                return;
            }
            float wanted = Wanted(t);
            _builtLot = wanted;
            LotDepth = wanted;
            if (areas == null) return;
            foreach (var a in areas)
            {
                if (a == null) continue;
                // shallower than the street water, never below a thin film
                float lotY = Mathf.Max(a.groundY + 0.03f, Mathf.Min(a.groundY + wanted, streetY - belowStreet)) + lift;
                float mouthY = Mathf.Max(streetY, lotY) + lift;
                float zr = a.startZ + a.dir * Mathf.Min(rampLength, a.depth * 0.5f);
                float zEnd = a.startZ + a.dir * a.depth;
                if (a.surface != null) a.surfaceMesh = Surface(a.surface, a.surfaceMesh, a.x0, a.x1, a.startZ, zr, zEnd, mouthY, lotY);
                if (a.edge != null)
                    a.edgeMesh = Flat(a.edge, a.edgeMesh, a.x0, a.x1, zr - a.dir * edgeWidth * 0.5f, zr + a.dir * edgeWidth * 0.5f, lotY + 0.002f);
            }
        }

        /// <summary>Ramp (mouth at the street water height down to the lot water) and the flat lot surface: 6 vertices.</summary>
        Mesh Surface(MeshFilter mf, Mesh mesh, float x0, float x1, float z0, float zr, float z1, float y0, float y1)
        {
            mesh = Prepare(mf, mesh);
            var v = new[]
            {
                new Vector3(x0, y0, z0), new Vector3(x1, y0, z0),
                new Vector3(x0, y1, zr), new Vector3(x1, y1, zr),
                new Vector3(x0, y1, z1), new Vector3(x1, y1, z1),
            };
            var uv = new Vector2[v.Length];
            bool mapped = uvMap != Vector4.zero;
            for (int i = 0; i < v.Length; i++)
                uv[i] = mapped ? new Vector2(v[i].x * uvMap.x + uvMap.y, v[i].z * uvMap.z + uvMap.w) : new Vector2(v[i].x / uvMetres.x, v[i].z / uvMetres.y);
            var col = new Color[v.Length]; for (int i = 0; i < col.Length; i++) col[i] = Color.white;
            bool up = (z1 > z0) == (x1 > x0);
            int[] tris = up ? new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 } : new[] { 0, 1, 2, 1, 3, 2, 2, 3, 4, 3, 5, 4 };
            mesh.Clear(); mesh.vertices = v; mesh.uv = uv; mesh.colors = col; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        Mesh Flat(MeshFilter mf, Mesh mesh, float x0, float x1, float z0, float z1, float y)
        {
            mesh = Prepare(mf, mesh);
            var v = new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1) };
            var uv = new[] { new Vector2(x0 / 3f, 0f), new Vector2(x1 / 3f, 0f), new Vector2(x0 / 3f, 1f), new Vector2(x1 / 3f, 1f) };
            var col = new[] { new Color(1f, 1f, 1f, 0.85f), new Color(1f, 1f, 1f, 0.85f), new Color(1f, 1f, 1f, 0.85f), new Color(1f, 1f, 1f, 0.85f) };
            bool up = (z1 > z0) == (x1 > x0);
            int[] tris = up ? new[] { 0, 2, 1, 1, 2, 3 } : new[] { 0, 1, 2, 1, 3, 2 };
            mesh.Clear(); mesh.vertices = v; mesh.uv = uv; mesh.colors = col; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Prepare(MeshFilter mf, Mesh mesh)
        {
            if (mesh == null) { mesh = new Mesh { name = mf.name, hideFlags = HideFlags.DontSave }; mesh.MarkDynamic(); mf.sharedMesh = mesh; }
            var r = mf.GetComponent<MeshRenderer>(); if (r != null && !r.enabled) r.enabled = true;
            return mesh;
        }
    }
}
