using FloodResponse.AI;
using FloodResponse.Core;
using UnityEngine;
using UnityEngine.XR;

namespace FloodResponse.UI
{
    /// <summary>
    /// SANAD on the radio: ask the assistant from anywhere, not only at the staging console.
    /// Desktop: R opens / closes the radio (lower right of the view); keys 1-4 ask the preset questions, T types your own
    /// question (Enter to send, Esc to cancel); the buttons can also be clicked.
    /// VR: Y on the left controller opens / closes it on the left wrist; point at a button and pull the trigger
    /// (TYPE opens the headset keyboard).
    /// The radio root (panel + buttons) is built by the scene builder; this script moves it to the hand or the view.
    /// Stage 13i (desktop playtest): wider and shorter, farther away and lower in the view; one row of five buttons; a
    /// key hint always on the panel. While the typing line is open every key goes into the text (R too); only Enter sends
    /// and Esc cancels (back to the menu) - the old keys from walking are no longer read (see DesktopTextInput).
    /// </summary>
    public class SanadRadio : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        /// <summary>True while the desktop free-text line is open (movement keys are ignored).</summary>
        public static bool IsTyping { get; private set; }

        public Transform radioRoot;
        public WorldTextPanel display;
        [Tooltip("Stage 13i: the key hint line under the display (set for desktop or VR at run time).")]
        public WorldTextPanel hint;
        public Interaction.ConsoleButton[] presetButtons;
        public Interaction.ConsoleButton typeButton;
        public string[] presetQuestions =
        {
            "What should I do next?",
            "Which sandbag should I use?",
            "Which breaker goes first?",
            "How do I rescue the driver?"
        };

        [Header("Placement")]
        [Tooltip("Desktop: only the distance (z) is used; Stage 13j fits the radio into the lower-right corner of the game window from the camera's view.")]
        public Vector3 desktopOffset = new Vector3(0.2f, -0.3f, 1.2f);
        [Tooltip("Desktop size; smaller in a narrow window so it never covers more than about half its width.")]
        public float desktopScale = 0.6f;
        [Tooltip("Stage 13j: the radio's size before scaling (the case built by the scene builder).")]
        public Vector2 panelSize = new Vector2(1.08f, 0.78f);
        [Tooltip("Gap to the window's right edge, as a share of the window (Stage 13k: measured on screen).")]
        public float cornerMargin = 0.03f;
        [Tooltip("Stage 13k: gap to the window's bottom edge, as a share of the window height.")]
        public float bottomMargin = 0.06f;
        Renderer[] _parts;
        public Vector3 wristOffset = new Vector3(0f, 0.13f, 0.02f);
        [Tooltip("Stage 13j: the radio (1.08 m wide before scaling) shown on the wrist about as wide as before (0.38 m).")]
        public float wristScale = 0.36f;

        const string DesktopHint = "T: type a question, Enter: send, Esc: cancel, R: close";
        const string VRHint = "Point at a button and pull the trigger.  Y: close";

        const string Title = "SANAD RADIO";
        string _typed = "";
        bool _lastY;
        TouchScreenKeyboard _keyboard;
        Transform _leftHand;
        bool _waiting;

        void Start()
        {
            if (radioRoot == null) radioRoot = transform;
            for (int i = 0; i < presetButtons.Length && i < presetQuestions.Length; i++)
            {
                int idx = i;
                if (presetButtons[i] != null) presetButtons[i].onInteracted.AddListener(() => Ask(presetQuestions[idx]));
            }
            if (typeButton != null) typeButton.onInteracted.AddListener(BeginFreeText);
            if (AIAssistant.Instance != null)
                AIAssistant.Instance.AnswerReady += a => { if (_waiting) { _waiting = false; Show("SANAD: " + a); } };
            SetOpen(false);
        }

        void SetOpen(bool open)
        {
            IsOpen = open;
            if (!open) { IsTyping = false; _keyboard = null; }
            if (radioRoot != null) radioRoot.gameObject.SetActive(open);
            if (open)
            {
                Audio.AudioManager.Play(Audio.AudioCue.UiClick, PlayerReference.HeadPosition, 0.5f);
                ShowMenu();
                Place();
            }
        }

        /// <summary>Stage 13j: the body only (answers start "SANAD: ..."), no title line, so a full answer has room.</summary>
        void Show(string body)
        {
            display?.SetText(body);
            hint?.SetText(PlayerReference.IsVR ? VRHint : DesktopHint);
        }

        void ShowMenu() => Show(Title + "\n" + (PlayerReference.IsVR ? "Point at a question button and pull the trigger."
                                                                      : "Press 1-4 for a question, or T to type your own."));

        public void Ask(string q)
        {
            if (string.IsNullOrWhiteSpace(q)) return;
            if (AIAssistant.Instance == null)
            {
                var mm = MissionManager.Instance;
                Show("SANAD: " + FallbackKnowledgeBase.Answer(q, mm != null ? mm.State.Phase : MissionPhase.NotStarted));
                return;
            }
            _waiting = true;
            Show("You: " + q + "\nSANAD is answering...");
            AIAssistant.Instance.Ask(q);
        }

        public void BeginFreeText()
        {
            if (TouchScreenKeyboard.isSupported)
            {
                _keyboard = TouchScreenKeyboard.Open("", TouchScreenKeyboardType.Default, false, false, false, false, "Ask SANAD on the radio");
                Show("Type your question on the keyboard and press Done.");
            }
            else
            {
                IsTyping = true; _typed = "";
                Player.DesktopTextInput.Begin();                                       // forget every key pressed before
                Show("Type your question:\n> _");
            }
        }

        void Update()
        {
            if (ToggleRequested()) SetOpen(!IsOpen);
            if (!IsOpen) return;

            if (_keyboard != null)
            {
                if (_keyboard.status == TouchScreenKeyboard.Status.Done) { string q = _keyboard.text; _keyboard = null; Ask(q); }
                else if (_keyboard.status != TouchScreenKeyboard.Status.Visible) _keyboard = null;
                return;
            }
            if (IsTyping) { UpdateTyping(); return; }
            if (!PlayerReference.IsVR)
            {
                int n = DesktopNumberKey();
                if (n >= 1 && n <= presetQuestions.Length) Ask(presetQuestions[n - 1]);
                else if (DesktopKey('t')) BeginFreeText();
            }
        }

        void LateUpdate() { if (IsOpen) Place(); }

        /// <summary>Desktop: the lower-right corner of the game window (Stage 13j: worked out from the camera's view each
        /// frame, so it stays fully on screen in any window shape). VR: just above the left wrist, turned to the eyes.</summary>
        void Place()
        {
            var head = PlayerReference.Head;
            if (radioRoot == null || head == null) return;
            if (PlayerReference.IsVR)
            {
                if (_leftHand == null) _leftHand = FindLeftHand();
                Vector3 pos = _leftHand != null ? _leftHand.TransformPoint(wristOffset)
                                                : head.position + head.forward * 0.5f - head.up * 0.25f;
                radioRoot.position = pos;
                Vector3 look = pos - head.position;
                if (look.sqrMagnitude > 0.0001f) radioRoot.rotation = Quaternion.LookRotation(look, Vector3.up);
                radioRoot.localScale = Vector3.one * wristScale;
            }
            else
            {
                var cam = head.GetComponent<Camera>(); if (cam == null) cam = Camera.main;
                float d = Mathf.Max(0.5f, desktopOffset.z);
                float halfH = d * Mathf.Tan((cam != null ? cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
                float halfW = halfH * (cam != null ? cam.aspect : 16f / 9f);
                // at most about half the window's width and 60% of its height
                float scale = Mathf.Min(desktopScale, 0.5f * 2f * halfW / Mathf.Max(0.1f, panelSize.x), 0.6f * 2f * halfH / Mathf.Max(0.1f, panelSize.y));
                float m = cornerMargin * 2f * halfH;
                float x = Mathf.Max(0f, halfW - m - panelSize.x * scale * 0.5f);
                float y = -Mathf.Max(0f, halfH - m - panelSize.y * scale * 0.5f);
                radioRoot.rotation = head.rotation;
                // Stage 13k (playtest: the buttons stuck out below the window): place, then measure where every part really
                // lands on screen (the buttons stand out towards the camera, so in perspective they reach lower and further
                // right than the flat panel) and move it up / left until all of it is inside; shown smaller if it cannot fit
                for (int pass = 0; pass < 8; pass++)
                {
                    radioRoot.position = head.TransformPoint(new Vector3(x, y, d));
                    radioRoot.localScale = Vector3.one * scale;
                    if (cam == null || !ScreenExtent(cam, out var lo, out var hi)) break;
                    float dx = 0f, dy = 0f;
                    if (hi.x > 1f - cornerMargin) dx = -(hi.x - (1f - cornerMargin)) * 2f * halfW;
                    if (lo.y < bottomMargin) dy = (bottomMargin - lo.y) * 2f * halfH;
                    bool tooBig = (hi.x - lo.x) > 1f - 2f * cornerMargin || (hi.y - lo.y) > 1f - bottomMargin - cornerMargin;
                    if (tooBig) { scale *= 0.9f; x = Mathf.Max(0f, halfW - m - panelSize.x * scale * 0.5f); y = -Mathf.Max(0f, halfH - m - panelSize.y * scale * 0.5f); continue; }
                    if (Mathf.Abs(dx) < 0.0005f && Mathf.Abs(dy) < 0.0005f) break;
                    x += dx * 1.05f; y += dy * 1.05f;
                }
            }
        }

        /// <summary>Stage 13k: the radio's extent on screen (viewport 0..1) from all its parts' bounds.</summary>
        bool ScreenExtent(Camera cam, out Vector2 lo, out Vector2 hi)
        {
            lo = new Vector2(float.MaxValue, float.MaxValue); hi = new Vector2(float.MinValue, float.MinValue);
            if (_parts == null || _parts.Length == 0) _parts = radioRoot.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            foreach (var r in _parts)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.localBounds;                                                 // the part's own box, turned with it
                for (int i = 0; i < 8; i++)
                {
                    var c = r.transform.TransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
                    var v = cam.WorldToViewportPoint(c);
                    if (v.z <= 0f) continue;
                    lo = Vector2.Min(lo, v); hi = Vector2.Max(hi, v); any = true;
                }
            }
            return any;
        }

        static Transform FindLeftHand()
        {
            foreach (var n in new[] { "Left Controller", "LeftHand Controller", "Left Hand", "LeftHand" })
            {
                var go = GameObject.Find(n);
                if (go != null) return go.transform;
            }
            return null;
        }

        void UpdateTyping()
        {
            foreach (char c in DesktopText())
            {
                if (c == '\b') { if (_typed.Length > 0) _typed = _typed.Substring(0, _typed.Length - 1); }
                else if (c == '\n' || c == '\r')
                {
                    IsTyping = false; Player.DesktopTextInput.End();
                    if (string.IsNullOrWhiteSpace(_typed)) ShowMenu(); else Ask(_typed);
                    return;
                }
                else if (c == 27) { IsTyping = false; Player.DesktopTextInput.End(); ShowMenu(); return; }
                else if (_typed.Length < 140) _typed += c;
            }
            Show("Type your question:\n> " + _typed + "_");
        }

        // ------------------------------------------------------------------ input
        bool ToggleRequested()
        {
            if (PlayerReference.IsVR)
            {
                bool y = false;
                var dev = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                if (dev.isValid) dev.TryGetFeatureValue(CommonUsages.secondaryButton, out y);   // Y on the left Quest controller
                bool pressed = y && !_lastY; _lastY = y;
                return pressed;
            }
            if (IsTyping || AIQuestionPanel.IsTyping || ConversationPanel.IsTyping) return false;
            return DesktopKey('r');
        }

        static bool DesktopKey(char k)
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;
            return k == 'r' ? kb.rKey.wasPressedThisFrame : k == 't' && kb.tKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(k == 'r' ? KeyCode.R : KeyCode.T);
#else
            return false;
#endif
        }

        static int DesktopNumberKey()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return 0;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 4;
            return 0;
#elif ENABLE_LEGACY_INPUT_MANAGER
            for (int i = 1; i <= 4; i++) if (Input.GetKeyDown(KeyCode.Alpha0 + i)) return i;
            return 0;
#else
            return 0;
#endif
        }

        static string DesktopText()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            return Player.DesktopTextInput.ConsumeFrameText();
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.inputString;
#else
            return "";
#endif
        }
    }
}
