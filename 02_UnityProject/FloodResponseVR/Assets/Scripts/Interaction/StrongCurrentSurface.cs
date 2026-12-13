using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Stage 10i. The deep fast water around the stalled car: knows its shape (how far it stands above the street flood
    /// at any point, the same formula the scene builder used for the mesh) and makes it move: waves running downstream
    /// (west), biggest where the water is deepest, on the water mesh and on the dark water and foam layers above it, so
    /// all layers move together. Used by the driver to know when he is out of the deep water.
    /// </summary>
    public class StrongCurrentSurface : MonoBehaviour
    {
        public static StrongCurrentSurface Instance { get; private set; }

        [Header("Shape (written by the scene builder)")]
        public float centreX;
        public float centreZ;
        public float lengthX = 15f;                   // along the street
        public float widthZ = 8f;                     // across the street
        public float peak = 0.92f;                    // highest point above the street flood, metres

        [Header("Waves")]
        [Tooltip("Other meshes that lie on this water (dark water, foam) and must move with it.")]
        public MeshFilter[] layers = new MeshFilter[0];
        public float waveHeight = 0.02f;              // metres, over the current (Stage 11: small ripples on a flat surface)
        public float waveSpeed = 2.2f;                // metres per second, downstream (west)

        class Layer { public Mesh mesh; public Vector3[] baseVerts, verts; public Vector2[] worldXZ; public float[] weight; public float yScale; }
        Layer[] _layers;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        /// <summary>0..1 over the current area: a wide flat top, smooth down to the edges (as in the scene builder).</summary>
        public static float Deep(float u, float v)
        {
            float su = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI), sv = Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(su * 1.7f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sv * 1.8f));
        }

        /// <summary>How far the fast water stands above the street flood surface at a world point (0 outside it).</summary>
        public float HeightAt(Vector3 p)
        {
            float u = (p.x - centreX) / lengthX + 0.5f, v = (p.z - centreZ) / widthZ + 0.5f;
            if (u <= 0f || u >= 1f || v <= 0f || v >= 1f) return 0f;
            return peak * Deep(u, v) * 0.9f;
        }

        void Start()
        {
            var all = new System.Collections.Generic.List<MeshFilter> { GetComponent<MeshFilter>() };
            if (layers != null) all.AddRange(layers);
            var list = new System.Collections.Generic.List<Layer>();
            foreach (var mf in all)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var l = new Layer { mesh = mf.mesh };                                 // an instance: the asset stays as built
                l.mesh.MarkDynamic();
                l.baseVerts = l.mesh.vertices; l.verts = (Vector3[])l.baseVerts.Clone();
                l.worldXZ = new Vector2[l.baseVerts.Length]; l.weight = new float[l.baseVerts.Length];
                l.yScale = Mathf.Max(0.0001f, mf.transform.lossyScale.y);
                for (int i = 0; i < l.baseVerts.Length; i++)
                {
                    Vector3 w = mf.transform.TransformPoint(l.baseVerts[i]);
                    l.worldXZ[i] = new Vector2(w.x, w.z);
                    float u = (w.x - centreX) / lengthX + 0.5f, v = (w.z - centreZ) / widthZ + 0.5f;
                    l.weight[i] = u <= 0f || u >= 1f || v <= 0f || v >= 1f ? 0f : Deep(u, v);   // fading out at the edges
                }
                list.Add(l);
            }
            _layers = list.ToArray();
        }

        /// <summary>Wave offset (metres) at a point: two trains running west at different lengths, plus a cross chop.</summary>
        float Wave(Vector2 xz, float t)
        {
            float a = Mathf.Sin((xz.x + waveSpeed * t) * 2.1f + xz.y * 0.6f);
            float b = Mathf.Sin((xz.x + waveSpeed * 1.4f * t) * 4.3f - xz.y * 1.7f) * 0.45f;
            float c = Mathf.Sin(xz.y * 5.1f + t * 3.3f) * 0.25f;
            return (a + b + c) * 0.6f * waveHeight;
        }

        void Update()
        {
            if (_layers == null) return;
            float t = Time.time;
            for (int k = 0; k < _layers.Length; k++)
            {
                var l = _layers[k];
                for (int i = 0; i < l.verts.Length; i++)
                {
                    Vector3 v = l.baseVerts[i];
                    v.y += l.weight[i] * Wave(l.worldXZ[i], t) / l.yScale;
                    l.verts[i] = v;
                }
                l.mesh.vertices = l.verts;
                if (k == 0) l.mesh.RecalculateNormals();                             // the lit water surface only
            }
        }
    }
}
