using System.IO;
using UnityEditor;
using UnityEngine;

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Import rules for everything under Assets/ArtPacks:
    ///  * textures whose name contains "_nor" become normal maps; all textures capped at 1024 px (Quest budget);
    ///  * model materials are rebuilt as Standard materials that reference the diffuse/normal textures found next to
    ///    the model (Poly Haven "textures/<model>_diff_1k.jpg", Kenney "colormap.png"), so no model imports white.
    /// </summary>
    public class ArtPackPostprocessor : AssetPostprocessor
    {
        bool InArtPacks => assetPath.StartsWith("Assets/ArtPacks");
        bool InRocketbox => assetPath.StartsWith("Assets/ArtPacks/Rocketbox");
        bool IsRocketboxAnimation => assetPath.StartsWith("Assets/ArtPacks/Rocketbox/Animations");

        void OnPreprocessTexture()
        {
            if (!InArtPacks) return;
            var imp = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            imp.maxTextureSize = 1024;
            imp.anisoLevel = 4;
            if (n.Contains("_nor") || n.Contains("normal")) imp.textureType = TextureImporterType.NormalMap;
            if (n.Contains("opacity")) imp.alphaIsTransparency = true;
            if (n.Contains("colormap")) { imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false; }
        }

        // bump to force a reimport of the art packs when these rules change
        public override uint GetVersion() => 4;

        /// <summary>Character clips (idle / walk / run) must loop, otherwise the legs freeze after one cycle and people glide.</summary>
        void OnPreprocessAnimation()
        {
            if (!InArtPacks) return;
            var imp = (ModelImporter)assetImporter;
            var clips = imp.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (var c in clips)
            {
                string n = (c.name + " " + Path.GetFileNameWithoutExtension(assetPath)).ToLowerInvariant();
                bool loop = n.Contains("idle") || n.Contains("walk") || n.Contains("run");
                c.loopTime = loop;
                c.loopPose = loop;
                c.lockRootHeightY = true;          // no vertical drift from the clip
                c.lockRootRotation = true;
                c.keepOriginalPositionY = true;
                if (IsRocketboxAnimation)
                {
                    // Rocketbox walk clips move the root forward; bake it into the pose so the walk plays in place
                    c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionXZ = true;
                }
            }
            imp.clipAnimations = clips;
        }

        void OnPreprocessModel()
        {
            if (!InArtPacks) return;
            var imp = (ModelImporter)assetImporter;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.isReadable = false;
            if (InRocketbox)
            {
                // realistic Microsoft Rocketbox people (3ds Max biped rig): Humanoid so the shared idle/walk clips retarget
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = IsRocketboxAnimation;
                imp.optimizeGameObjects = false;
                imp.isReadable = true;            // the family's seat fitting reads the posed (baked) mesh
            }
        }

        Material OnAssignMaterialModel(Material material, Renderer renderer)
        {
            if (!InArtPacks) return null;
            string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string model = Path.GetFileNameWithoutExtension(assetPath);
            string matDir = "Assets/ArtPacks/_GeneratedMaterials";
            if (!AssetDatabase.IsValidFolder(matDir)) { AssetDatabase.CreateFolder("Assets/ArtPacks", "_GeneratedMaterials"); }
            string matPath = matDir + "/" + model + "_" + Sanitise(material.name) + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null) return existing;

            if (InRocketbox) return RocketboxMaterial(material.name, matPath);

            var m = new Material(Shader.Find("Standard"));
            m.name = model + "_" + material.name;
            m.color = material.HasProperty("_Color") ? material.color : Color.white;
            if (material.mainTexture != null) m.mainTexture = material.mainTexture;

            Texture2D diff = FindTexture(dir, model, "_diff_") ?? FindTexture(dir, model, "colormap") ?? FindTexture(dir, "", "colormap") ?? FindTexture(dir, model, "_diffuse") ?? FindTexture(dir, model, "_basecolor");
            Texture2D nor = FindTexture(dir, model, "_nor");
            if (diff != null) m.mainTexture = diff;
            if (nor != null) { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 1f); }
            m.SetFloat("_Glossiness", 0.25f);
            m.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(m, matPath);
            return m;
        }

        /// <summary>Rocketbox materials are named like "f017_body"; textures are Textures/f017_body_color.jpg and _normal.png.</summary>
        static Material RocketboxMaterial(string matName, string matPath)
        {
            const string tex = "Assets/ArtPacks/Rocketbox/Textures/";
            string baseName = matName.Split(' ')[0];
            var m = new Material(Shader.Find("Standard")) { name = matName };
            var col = RocketboxTexture(baseName, "_color");
            var nor = RocketboxTexture(baseName, "_normal");
            if (col != null) m.mainTexture = col;
            if (nor != null) { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 1f); }
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Glossiness", baseName.EndsWith("head") ? 0.3f : 0.15f);
            if (baseName.Contains("opacity"))
            {
                // eyelashes and loose hair strands: alpha cut-out
                m.SetFloat("_Mode", 1f); m.SetFloat("_Cutoff", 0.35f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero); m.SetInt("_ZWrite", 1);
                m.EnableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                m.SetFloat("_Glossiness", 0.2f);
            }
            AssetDatabase.CreateAsset(m, matPath);
            return m;
        }

        /// <summary>Rocketbox texture in any of the formats the avatars ship with (jpg/png, or tga for newer avatars).</summary>
        public static Texture2D RocketboxTexture(string baseName, string kind)
        {
            const string tex = "Assets/ArtPacks/Rocketbox/Textures/";
            foreach (var ext in new[] { ".jpg", ".png", ".tga" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + baseName + kind + ext);
                if (t != null) return t;
            }
            return null;
        }

        static Texture2D FindTexture(string dir, string model, string token)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                if ((string.IsNullOrEmpty(model) || n.StartsWith(model.ToLowerInvariant()) || token == "colormap") && n.Contains(token))
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        static string Sanitise(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }
}
