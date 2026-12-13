using UnityEditor;
using UnityEngine;

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Procedural sandbag: a flattened, boxy-rounded pillow (superellipsoid) about 0.60 x 0.16 x 0.38 m,
    /// slightly bulging on top and tapered at the ends. Saved once as Assets/Materials/SandbagMesh.asset.
    /// The big bag (city scene, Task 5) is about 0.80 x 0.55 x 0.50 m (0.55 m tall from the ground to the top of the
    /// bulge), so a bag in a pharmacy doorway stays about 25 cm above the highest flood (0.30 m; chosen by the user; not
    /// a realistic size). Saved as SandbagMeshBig.asset; rebuilt when its size no longer matches these numbers.
    /// The mesh reaches 0.85 x Height/2 below its centre and 1.35 x Height/2 above it (flat bottom, bulging top).
    /// </summary>
    public static class SandbagMesh
    {
        const string Path = "Assets/Materials/SandbagMesh.asset", BigPath = "Assets/Materials/SandbagMeshBig.asset";
        public const float Length = 0.60f, Height = 0.16f, Width = 0.38f;
        public const float BigLength = 0.80f, BigHeight = 0.50f, BigWidth = 0.50f;

        /// <summary>Real height of the mesh from its bottom to the top of the bulge.</summary>
        public static float RealHeight(bool big) => (big ? BigHeight : Height) * 0.5f * 2.2f;
        /// <summary>Height of the bag's centre above the ground it lies on.</summary>
        public static float CentreAboveGround(bool big) => (big ? BigHeight : Height) * 0.5f * 0.85f;

        public static Mesh Get(bool big = false)
        {
            string path = big ? BigPath : Path;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            float wantH = RealHeight(big), wantL = big ? BigLength : Length;
            if (existing != null && Mathf.Abs(existing.bounds.size.y - wantH) < 0.01f && Mathf.Abs(existing.bounds.size.x - wantL) < 0.01f) return existing;
            if (existing != null) AssetDatabase.DeleteAsset(path);                 // the size changed: build it again
            var mesh = big ? Build(BigLength, BigHeight, BigWidth) : Build(Length, Height, Width);
            AssetDatabase.CreateAsset(mesh, path);
            AssetDatabase.SaveAssets();
            return mesh;
        }

        static float SPow(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);

        static Mesh Build(float length, float height, float width)
        {
            const int U = 48, V = 24;                 // around, top-to-bottom
            const float eVert = 0.45f, ePlan = 0.30f; // smaller = boxier
            float hx = length / 2f, hy = height / 2f, hz = width / 2f;
            var verts = new Vector3[(U + 1) * (V + 1)];
            var uvs = new Vector2[verts.Length];
            for (int j = 0; j <= V; j++)
            {
                float v = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, j / (float)V);
                for (int i = 0; i <= U; i++)
                {
                    float u = Mathf.Lerp(0f, Mathf.PI * 2f, i / (float)U);
                    float cv = SPow(Mathf.Cos(v), eVert), sv = SPow(Mathf.Sin(v), eVert);
                    float x = cv * SPow(Mathf.Cos(u), ePlan);
                    float y = sv;
                    float z = cv * SPow(Mathf.Sin(u), ePlan);
                    // tapered, tied-looking ends
                    float taper = 1f - 0.28f * Mathf.Pow(Mathf.Abs(x), 4f);
                    z *= taper; y *= taper;
                    // soft bulge on top, flatter bottom resting on the ground
                    if (y > 0f) y *= 1f + 0.35f * (1f - x * x) * (1f - z * z);
                    else y *= 0.85f;
                    verts[j * (U + 1) + i] = new Vector3(x * hx, y * hy, z * hz);
                    uvs[j * (U + 1) + i] = new Vector2(i / (float)U * 3f, j / (float)V * 1.5f);
                }
            }
            var tris = new int[U * V * 6];
            int k = 0;
            for (int j = 0; j < V; j++)
                for (int i = 0; i < U; i++)
                {
                    int a = j * (U + 1) + i, b = a + 1, c = a + U + 1, d = c + 1;
                    tris[k++] = a; tris[k++] = c; tris[k++] = b;
                    tris[k++] = b; tris[k++] = c; tris[k++] = d;
                }
            var mesh = new Mesh { name = "Sandbag" };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>Creates a sandbag GameObject (mesh, renderer, box collider). Origin at the bag's centre.</summary>
        public static GameObject Create(string name, Transform parent, Vector3 localPos, Material mat, float heightScale = 1f, bool big = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(1f, heightScale, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = Get(big);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var col = go.AddComponent<BoxCollider>();
            float l = big ? BigLength : Length, h = big ? BigHeight : Height, w = big ? BigWidth : Width;
            col.size = new Vector3(l, h * 1.1f, w * 0.95f);
            col.center = new Vector3(0f, h * 0.125f, 0f);                                // the mesh bulges up: from -0.85 to +1.35 x h/2
            return go;
        }
    }
}
