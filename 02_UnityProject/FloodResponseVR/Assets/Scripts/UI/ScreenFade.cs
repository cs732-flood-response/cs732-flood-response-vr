using System.Collections;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.UI
{
    /// <summary>
    /// Task 7: fades the view to black (with a line of text) and back. A black quad and a text panel are fixed in front of
    /// the camera of whichever rig is active (desktop or XR), both drawn on top of everything (no depth test), so the same
    /// fade works on the monitor and in the headset. The materials are assets made by the scene builder, so their shaders
    /// are included in the build.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        public static ScreenFade Instance { get; private set; }

        [Tooltip("FloodResponse/ScreenFade (queue 3999, no depth test).")]
        public Material fadeMaterial;
        [Tooltip("TextMeshPro/Distance Field Overlay (queue 4001): the text is drawn over the black.")]
        public Material textMaterial;

        Transform _head;
        Renderer _quad;
        WorldTextPanel _text;
        Material _fadeInstance;

        public float Alpha { get; private set; }

        void Awake() { Instance = this; }

        /// <summary>Fades to the given opacity (0 = clear, 1 = black) over the given time.</summary>
        public IEnumerator FadeTo(float alpha, float seconds, string text = null)
        {
            Attach();
            if (_quad == null) yield break;
            if (text != null) SetText(text);
            float from = Alpha;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Apply(Mathf.Lerp(from, alpha, t / seconds));
                yield return null;
            }
            Apply(alpha);
        }

        public void SetText(string text)
        {
            Attach();
            if (_text == null) return;
            _text.gameObject.SetActive(!string.IsNullOrEmpty(text) && Alpha > 0.01f);
            _text.SetText(text ?? "");
        }

        /// <summary>Clears the fade at once (mission restart).</summary>
        public void Clear() { Apply(0f); if (_text != null) _text.SetText(""); }

        void Apply(float a)
        {
            Alpha = Mathf.Clamp01(a);
            if (_quad == null) return;
            _quad.gameObject.SetActive(Alpha > 0.001f);
            _fadeInstance.color = new Color(0f, 0f, 0f, Alpha);
            if (_text != null)
            {
                bool show = Alpha > 0.5f && _text.text != null && !string.IsNullOrEmpty(_text.text.text);
                _text.gameObject.SetActive(show);
                if (show) _text.text.alpha = Mathf.InverseLerp(0.5f, 1f, Alpha);
            }
        }

        /// <summary>(Re)builds the quad and the text on the current player camera (the rig may change at start).</summary>
        void Attach()
        {
            var head = PlayerReference.Head;
            if (head == null || head == _head) return;
            _head = head;
            if (_quad != null) Destroy(_quad.gameObject);
            if (_text != null) Destroy(_text.gameObject);

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Screen Fade (black)";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(head, false);
            q.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            q.transform.localRotation = Quaternion.identity;
            q.transform.localScale = new Vector3(3f, 3f, 1f);                       // covers a wide VR field of view
            _quad = q.GetComponent<Renderer>();
            _quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _quad.receiveShadows = false;
            _fadeInstance = fadeMaterial != null ? new Material(fadeMaterial) : new Material(Shader.Find("FloodResponse/ScreenFade"));
            _fadeInstance.renderQueue = 3999;
            _quad.sharedMaterial = _fadeInstance;

            // the text: 1.6 m ahead (comfortable to read in the headset), no background
            _text = WorldTextPanel.Create("Screen Fade (text)", head, new Vector3(0f, 0f, 1.6f), Quaternion.identity, 1.6f, 0.3f, 34, new Color(0f, 0f, 0f, 0f));
            _text.text.alignment = TMPro.TextAlignmentOptions.Center;
            if (textMaterial != null) _text.text.fontSharedMaterial = textMaterial;
            _text.background.raycastTarget = false;
            Apply(Alpha);
        }
    }
}
