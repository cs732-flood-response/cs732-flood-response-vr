using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FloodResponse.UI
{
    /// <summary>
    /// World-space text display used by every console, gate, sign and the HUD. Uses TextMeshPro (signed-distance
    /// fonts) so text stays crisp at any distance in VR. Built in code so the scene needs no prefabs.
    /// </summary>
    public class WorldTextPanel : MonoBehaviour
    {
        public TMP_Text text;
        public Image background;

        /// <summary>All panel fonts are this much larger than the sizes given by the scene builder (readability in VR).</summary>
        public const float TextScale = 1.25f;
        /// <summary>Auto-size never goes below this (canvas pixels, 400 px/m: 14 px = 3.5 cm letters).</summary>
        public const float MinFontSize = 14f;

        void Awake()
        {
            // sharper, slightly bolder letters: one shared material for every panel (keeps batching)
            if (text != null && Application.isPlaying)
            {
                var m = SharpMaterial(text.font != null ? text.font : DefaultFont());
                if (m != null) text.fontSharedMaterial = m;
            }
        }

        static Material _sharp;
        static Material SharpMaterial(TMP_FontAsset font)
        {
            if (_sharp != null || font == null || font.material == null) return _sharp;
            _sharp = new Material(font.material) { name = font.material.name + " (sharp)" };
            if (_sharp.HasProperty("_Sharpness")) _sharp.SetFloat("_Sharpness", 0.6f);
            if (_sharp.HasProperty("_FaceDilate")) _sharp.SetFloat("_FaceDilate", 0.12f);
            return _sharp;
        }

        public void SetText(string value)
        {
            if (text == null) return;
            if (text.font == null) text.font = DefaultFont();
            bool rtl = ArabicText.ContainsArabic(value);
            if (rtl) EnsureArabicFallback();
            text.isRightToLeftText = rtl;
            text.text = rtl ? ArabicText.PrepareRtl(value) : value;
            text.ForceMeshUpdate();
        }

        static TMP_FontAsset _font;
        public static TMP_FontAsset DefaultFont()
        {
            if (_font != null) return _font;
            _font = TMP_Settings.defaultFontAsset;
            if (_font == null) _font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (_font == null) Debug.LogWarning("[WorldTextPanel] No TMP font asset found. Window > TextMeshPro > Import TMP Essential Resources.");
            return _font;
        }
        static TMP_FontAsset _arabic;

        /// <summary>
        /// Adds Noto Sans Arabic (Resources/Fonts, SIL OFL) as a dynamic fallback font the first time Arabic text is shown,
        /// so typed questions and Arabic SANAD answers are not drawn as empty boxes.
        /// </summary>
        public static void EnsureArabicFallback()
        {
            if (_arabic != null) return;
            // Stage 11d: the scene builder saves an Arabic font asset and puts it in TMP Settings' fallback list - use it
            var saved = Resources.Load<TMP_FontAsset>("Fonts/NotoSansArabic SDF");
            if (saved != null && TMP_Settings.fallbackFontAssets != null && TMP_Settings.fallbackFontAssets.Contains(saved)) { _arabic = saved; return; }
            var ttf = Resources.Load<Font>("Fonts/NotoSansArabic-Regular");
            if (ttf == null) { Debug.LogWarning("[WorldTextPanel] Arabic font missing (Resources/Fonts/NotoSansArabic-Regular.ttf)."); return; }
            _arabic = TMP_FontAsset.CreateFontAsset(ttf);
            if (_arabic == null) return;
            _arabic.name = "Noto Sans Arabic (runtime)";
            var main = DefaultFont();
            if (main == null) return;
            if (main.fallbackFontAssetTable == null) main.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
            if (!main.fallbackFontAssetTable.Contains(_arabic)) main.fallbackFontAssetTable.Add(_arabic);
            // do not leave a reference to this runtime-only font inside the font asset after Play mode
            Application.quitting += () => { if (main != null && main.fallbackFontAssetTable != null) main.fallbackFontAssetTable.Remove(_arabic); };
        }

        public void SetColor(Color bg) { if (background != null) background.color = bg; }

        /// <summary>Creates a canvas panel of the given size in metres. fontSize is the maximum auto-size in canvas pixels (400 px/m).</summary>
        public static WorldTextPanel Create(string name, Transform parent, Vector3 localPos, Quaternion localRot,
                                            float widthM, float heightM, int fontSize = 28, Color? bg = null)
        {
            const float ppm = 400f;
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.layer = parent != null ? parent.gameObject.layer : 0;

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(widthM * ppm, heightM * ppm);
            rt.localScale = Vector3.one / ppm;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(go.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var img = bgGo.GetComponent<Image>();
            img.color = bg ?? new Color(0.03f, 0.06f, 0.1f, 0.93f);

            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            float pad = Mathf.Min(20f, heightM * ppm * 0.12f);
            txtRt.offsetMin = new Vector2(pad, pad); txtRt.offsetMax = new Vector2(-pad, -pad);
            var txt = txtGo.GetComponent<TextMeshProUGUI>();
            txt.font = DefaultFont();
            txt.enableAutoSizing = true;                                       // long texts shrink to fit, but never below MinFontSize
            float size = fontSize * TextScale;
            txt.fontSizeMin = Mathf.Min(MinFontSize, size);
            txt.fontSizeMax = size;
            txt.fontSize = size;
            txt.extraPadding = true;                                           // no clipped edges on the sharper letters
            txt.color = new Color(0.92f, 0.96f, 1f);
            txt.alignment = TextAlignmentOptions.TopLeft;
            txt.enableWordWrapping = true;
            txt.overflowMode = TextOverflowModes.Overflow;
            txt.richText = true;

            var panel = go.AddComponent<WorldTextPanel>();
            panel.text = txt;
            panel.background = img;
            if (Application.isPlaying) { var m = SharpMaterial(txt.font); if (m != null) txt.fontSharedMaterial = m; }   // panels made at runtime (HUD, results)
            return panel;
        }
    }
}
