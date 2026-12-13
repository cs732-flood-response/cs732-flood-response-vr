using System.IO;
using UnityEditor;
using UnityEngine;

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Generates tileable PNG textures (asphalt, plaster, pavement, burlap, metal, concrete, window glass) with
    /// Perlin noise so the project needs no downloaded art. Textures are written to Assets/Textures once.
    /// </summary>
    public static class TextureFactory
    {
        const string Dir = "Assets/Textures";

        public static Texture2D Get(string name)
        {
            string path = Dir + "/" + name + ".png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            Directory.CreateDirectory(Dir);
            Texture2D t = Generate(name);
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp != null)
            {
                imp.wrapMode = name.StartsWith("sky") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; imp.anisoLevel = 4; imp.mipmapEnabled = true;
                if (name.EndsWith("_height")) { imp.textureType = TextureImporterType.NormalMap; imp.convertToNormalmap = true; imp.heightmapScale = 0.08f; }
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D Generate(string name)
        {
            const int S = 512;
            var t = new Texture2D(S, S, TextureFormat.RGB24, false);
            var px = new Color[S * S];
            var rnd = new System.Random(name.GetHashCode());
            float ox = (float)rnd.NextDouble() * 100f, oy = (float)rnd.NextDouble() * 100f;

            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (float)x / S, v = (float)y / S;
                // tileable noise: sample on a torus by blending 4 offset samples
                float n1 = Tile(u, v, 6f, ox, oy), n2 = Tile(u, v, 24f, ox + 7, oy + 3), n3 = Tile(u, v, 90f, ox + 13, oy + 11);
                Color c;
                switch (name)
                {
                    case "asphalt":
                        c = Color.Lerp(new Color(0.13f, 0.14f, 0.15f), new Color(0.2f, 0.21f, 0.22f), n1 * 0.6f + n3 * 0.4f);
                        if (n3 > 0.86f) c += new Color(0.08f, 0.08f, 0.08f);
                        break;
                    case "plaster":
                        c = Color.Lerp(new Color(0.78f, 0.72f, 0.62f), new Color(0.9f, 0.86f, 0.78f), n1 * 0.7f + n2 * 0.3f);
                        if (n3 > 0.9f) c *= 0.9f;
                        break;
                    case "concrete":
                        c = Color.Lerp(new Color(0.55f, 0.55f, 0.53f), new Color(0.7f, 0.69f, 0.66f), n1 * 0.5f + n2 * 0.3f + n3 * 0.2f);
                        break;
                    case "pavement":
                    {
                        c = Color.Lerp(new Color(0.62f, 0.58f, 0.52f), new Color(0.74f, 0.7f, 0.64f), n2 * 0.6f + n3 * 0.4f);
                        bool line = (x % 128) < 4 || (y % 128) < 4;
                        if (line) c *= 0.7f;
                        break;
                    }
                    case "burlap":
                    {
                        float weave = 0.5f + 0.5f * Mathf.Sin(u * S * 0.6f) * Mathf.Sin(v * S * 0.6f);
                        c = Color.Lerp(new Color(0.6f, 0.5f, 0.34f), new Color(0.78f, 0.68f, 0.48f), weave * 0.6f + n3 * 0.4f);
                        break;
                    }
                    case "metal":
                    {
                        float streak = Tile(u * 0.05f, v, 40f, ox, oy);
                        c = Color.Lerp(new Color(0.42f, 0.44f, 0.47f), new Color(0.56f, 0.58f, 0.61f), streak * 0.7f + n3 * 0.3f);
                        break;
                    }
                    case "glass":
                    {
                        c = Color.Lerp(new Color(0.12f, 0.17f, 0.22f), new Color(0.22f, 0.28f, 0.34f), n1);
                        break;
                    }
                    case "courtyard":
                    {
                        c = Color.Lerp(new Color(0.55f, 0.52f, 0.48f), new Color(0.7f, 0.67f, 0.62f), n2 * 0.6f + n3 * 0.4f);
                        bool line = (x % 64) < 3 || (y % 64) < 3;
                        if (line) c *= 0.75f;
                        break;
                    }
                    case "sack":
                    {
                        // coarse woven polypropylene sack: crossing threads + stitched seam bands
                        float wx = Mathf.Abs(Mathf.Sin(u * S * 0.35f)), wy = Mathf.Abs(Mathf.Sin(v * S * 0.35f));
                        bool overU = ((int)(u * S * 0.35f / Mathf.PI) + (int)(v * S * 0.35f / Mathf.PI)) % 2 == 0;
                        float thread = overU ? wx : wy;
                        c = Color.Lerp(new Color(0.70f, 0.62f, 0.45f), new Color(0.90f, 0.83f, 0.64f), thread * 0.7f + n3 * 0.3f);
                        if ((y % 128) < 3) c *= 0.8f;                     // seam lines
                        c *= 0.92f + 0.08f * n1;                          // dirt
                        break;
                    }
                    case "water_height":
                    {
                        // overlapping ripples, tileable; converted to a normal map on import
                        float r1 = Mathf.Sin((u + n1 * 0.15f) * Mathf.PI * 2f * 8f) * 0.5f + 0.5f;
                        float r2 = Mathf.Sin((v + n2 * 0.12f) * Mathf.PI * 2f * 6f) * 0.5f + 0.5f;
                        float h = r1 * 0.35f + r2 * 0.35f + n3 * 0.3f;
                        c = new Color(h, h, h);
                        break;
                    }
                    case "sky_side":
                    {
                        // vertical gradient: light grey horizon (bottom) to darker blue-grey zenith (top) with soft clouds
                        float cloud = n1 * 0.6f + n2 * 0.3f + n3 * 0.1f;
                        Color horizon = new Color(0.74f, 0.76f, 0.79f), zenith = new Color(0.42f, 0.47f, 0.55f);
                        c = Color.Lerp(horizon, zenith, Mathf.SmoothStep(0f, 1f, v)) + new Color(1, 1, 1) * (cloud - 0.5f) * 0.12f;
                        break;
                    }
                    case "sky_top":
                    {
                        float cloud = n1 * 0.6f + n2 * 0.3f + n3 * 0.1f;
                        c = new Color(0.44f, 0.49f, 0.57f) + new Color(1, 1, 1) * (cloud - 0.5f) * 0.12f;
                        break;
                    }
                    case "roof":
                        c = Color.Lerp(new Color(0.3f, 0.3f, 0.3f), new Color(0.42f, 0.41f, 0.4f), n2 * 0.5f + n3 * 0.5f);
                        break;
                    default:
                        c = Color.gray * (0.8f + 0.2f * n2);
                        break;
                }
                px[y * S + x] = c;
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Perlin noise that tiles across [0,1] by blending wrapped samples.</summary>
        static float Tile(float u, float v, float freq, float ox, float oy)
        {
            float a = Mathf.PerlinNoise(ox + u * freq, oy + v * freq);
            float b = Mathf.PerlinNoise(ox + (u - 1f) * freq, oy + v * freq);
            float c = Mathf.PerlinNoise(ox + u * freq, oy + (v - 1f) * freq);
            float d = Mathf.PerlinNoise(ox + (u - 1f) * freq, oy + (v - 1f) * freq);
            float x = Mathf.SmoothStep(0, 1, u), y = Mathf.SmoothStep(0, 1, v);
            return Mathf.Lerp(Mathf.Lerp(a, b, x), Mathf.Lerp(c, d, x), y);
        }
    }
}
