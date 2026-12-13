using System.Collections.Generic;
using FloodResponse.Core;
using UnityEngine;
using UnityEngine.XR;

namespace FloodResponse.UI
{
    /// <summary>
    /// The HUD (Reem, Stage 10; Stage 10d/10f): a small bar at the top from the start of the game, with the current task on
    /// the left and the score and the time left on the right. Desktop: a screen overlay fixed at the top of the screen.
    /// VR: a world-space bar fixed at the top of the view.
    /// Nothing else appears on its own. The task details (full task text, a tip) and the recent feedback messages are shown
    /// only when the player asks for them:
    ///   desktop: H opens / closes the details panel;
    ///   VR: X on the left controller opens / closes it.
    /// When new feedback has arrived since the details were last opened, the bar shows a small "(H: new)" / "(X: new)"
    /// note, so the player knows there is something to read. The details panel is placed in front of the player when it
    /// opens and stays there (it does not chase the head).
    /// </summary>
    public class MissionHUD : MonoBehaviour
    {
        [Header("Top bar")]
        public float barDistance = 1.2f;
        [Tooltip("Degrees above the centre of the view.")]
        public float barAngle = 13f;
        public float barWidth = 0.84f, barHeight = 0.075f;
        [Tooltip("Share of the bar's width for the right part (new-message note, score and time).")]
        public float rightShare = 0.4f;
        [Header("Details panel")]
        public float detailsDistance = 1.15f;
        public float detailsDrop = 0.12f;
        public int maxMessages = 4;
        public bool showFps;

        WorldTextPanel _bar, _details, _notice;
        TMPro.TMP_Text _right;
        Transform _noticeRoot;
        float _noticeLeft;

        static MissionHUD _instance;
        void Awake() { _instance = this; }

        /// <summary>Stage 12c: the whole HUD (task bar, notices, details) is hidden while true (the intro).</summary>
        public static bool Hidden;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Hidden = false; }

        /// <summary>
        /// Shows a short notice just under the top bar for a few seconds (warning: orange text, otherwise light blue),
        /// without opening the details panel.
        /// </summary>
        public static void ShowNotice(string text, bool warning, float seconds = 6f)
        {
            var h = _instance;
            if (h == null || h._notice == null || string.IsNullOrEmpty(text)) return;
            string t = (warning ? "<color=#FFB74D>" : "<color=#BFE3FF>") + text + "</color>";
            h._notice.SetText(t);
            if (h._ovNotice != null) h._ovNotice.text = t;
            h._noticeLeft = seconds;                                                   // LateUpdate shows it (VR or desktop)
        }

        // ---- Stage 10f: on desktop the bar (and the notice) is a screen overlay fixed at the top of the screen; in VR it
        // stays the world-space bar above the view
        Canvas _overlay;
        TMPro.TMP_Text _ovLeft, _ovRight, _ovNotice;
        GameObject _ovNoticeGo;

        void BuildOverlay()
        {
            var go = new GameObject("HUD overlay (desktop)", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            go.transform.SetParent(transform, false);
            _overlay = go.GetComponent<Canvas>();
            _overlay.renderMode = RenderMode.ScreenSpaceOverlay; _overlay.sortingOrder = 50;
            var scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;

            // the bar: top centre, 60% of the screen wide
            var bar = Panel(go.transform, "Bar", new Vector2(0.2f, 1f), new Vector2(0.8f, 1f), new Vector2(0f, -10f), 58f, new Color(0.02f, 0.05f, 0.09f, 0.85f));
            float split = rightShare > 0f ? 1f - rightShare : 0.6f;
            _ovLeft = Label(bar, "Task", new Vector2(0f, 0f), new Vector2(split, 1f), TMPro.TextAlignmentOptions.MidlineLeft, 30f);
            _ovLeft.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            _ovRight = Label(bar, "Score and time", new Vector2(split, 0f), new Vector2(1f, 1f), TMPro.TextAlignmentOptions.MidlineRight, 30f);
            // the notice: under the bar, a little narrower
            var notice = Panel(go.transform, "Notice", new Vector2(0.25f, 1f), new Vector2(0.75f, 1f), new Vector2(0f, -76f), 76f, new Color(0.02f, 0.05f, 0.09f, 0.9f));
            _ovNotice = Label(notice, "Text", Vector2.zero, Vector2.one, TMPro.TextAlignmentOptions.Center, 26f);
            _ovNotice.enableWordWrapping = true;
            _ovNoticeGo = notice.gameObject; _ovNoticeGo.SetActive(false);
            _overlay.enabled = false;
        }

        static RectTransform Panel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, float height, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(0f, height);
            go.GetComponent<UnityEngine.UI.Image>().color = bg;
            return rt;
        }

        static TMPro.TMP_Text Label(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, TMPro.TextAlignmentOptions align, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = new Vector2(18f, 4f); rt.offsetMax = new Vector2(-18f, -4f);
            var t = go.GetComponent<TMPro.TextMeshProUGUI>();
            t.font = WorldTextPanel.DefaultFont();
            t.enableAutoSizing = true; t.fontSizeMin = 16f; t.fontSizeMax = size;
            t.alignment = align; t.enableWordWrapping = false; t.richText = true;
            t.color = new Color(0.92f, 0.96f, 1f);
            t.raycastTarget = false;
            return t;
        }
        bool _open, _unread, _lastX;
        readonly List<string> _messages = new List<string>();
        Transform _barRoot, _detailsRoot;

        public static bool DetailsOpen { get; private set; }

        void Start()
        {
            _barRoot = new GameObject("Top bar").transform; _barRoot.SetParent(transform, false);
            _bar = WorldTextPanel.Create("HUD bar", _barRoot, Vector3.zero, Quaternion.identity, barWidth, barHeight, 18,
                                         new Color(0.02f, 0.05f, 0.09f, 0.82f));
            // Stage 10d: two texts side by side, so a long task title can never run into the time: the task on the left
            // (cut with "..." if too long), the "(H: new)" note, the score and the time on the right, right-aligned
            var left = _bar.text;
            left.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            left.enableWordWrapping = false;
            left.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            var lrt = left.rectTransform; lrt.anchorMax = new Vector2(rightShare > 0f ? 1f - rightShare : 0.6f, 1f);
            var rgo = Instantiate(left.gameObject, left.transform.parent, false); rgo.name = "Text (score and time)";
            _right = rgo.GetComponent<TMPro.TMP_Text>();
            var rrt = _right.rectTransform;
            rrt.anchorMin = new Vector2(lrt.anchorMax.x, 0f); rrt.anchorMax = Vector2.one;
            _right.alignment = TMPro.TextAlignmentOptions.MidlineRight;
            _right.overflowMode = TMPro.TextOverflowModes.Overflow;
            _right.fontSizeMin = Mathf.Min(_right.fontSizeMin, 10f);

            // Stage 10e: a short notice just under the bar, shown on its own for a few seconds (only for events the player
            // must act on, e.g. Abu Fahad letting go of the hand)
            _noticeRoot = new GameObject("Notice").transform; _noticeRoot.SetParent(transform, false);
            _notice = WorldTextPanel.Create("HUD notice", _noticeRoot, Vector3.zero, Quaternion.identity, barWidth, 0.1f, 16,
                                            new Color(0.02f, 0.05f, 0.09f, 0.9f));
            _notice.text.alignment = TMPro.TextAlignmentOptions.Center;
            _noticeRoot.gameObject.SetActive(false);
            BuildOverlay();

            _detailsRoot = new GameObject("Task details").transform; _detailsRoot.SetParent(transform, false);
            _details = WorldTextPanel.Create("HUD details", _detailsRoot, Vector3.zero, Quaternion.identity, 0.78f, 0.5f, 20,
                                             new Color(0.02f, 0.05f, 0.09f, 0.93f));
            _detailsRoot.gameObject.SetActive(false);

            var mm = MissionManager.Instance;
            if (mm != null)
            {
                // feedback is kept for the details panel; it is never shown on its own (plain [OK] / [!] markers: the font
                // has no check / cross marks)
                mm.FeedbackRaised += (msg, positive) =>
                {
                    _messages.Insert(0, (positive ? "<color=#7CFC8A>[OK]</color> " : "<color=#FF7A6E>[!]</color> ") + msg);
                    while (_messages.Count > maxMessages) _messages.RemoveAt(_messages.Count - 1);
                    if (!_open) _unread = true;
                    else RefreshDetails();
                };
                mm.MissionRestarted += () => { _messages.Clear(); _unread = false; SetOpen(false); _noticeLeft = 0f; };
                mm.PhaseChanged += p => { if (_open) RefreshDetails(); };
            }
        }

        void LateUpdate()
        {
            var head = PlayerReference.Head;
            if (head == null) return;

            if (!Hidden && TogglePressed()) SetOpen(!_open);

            var mm = MissionManager.Instance;
            // Stage 12c: hidden (the intro) works like the end of the mission: no bar, no notice, no details
            bool ended = Hidden || (mm != null && (mm.State.Phase == MissionPhase.Complete || mm.State.Phase == MissionPhase.Failed));
            bool vr = PlayerReference.IsVR;
            if (_noticeLeft > 0f) _noticeLeft -= Time.deltaTime;
            bool noticeOn = _noticeLeft > 0f && !ended;

            // VR: the world-space bar, fixed at the top of the view (follows the head exactly, no lag)
            bool worldBar = vr && !ended;                                                   // the results panel takes over at the end
            if (_barRoot.gameObject.activeSelf != worldBar) _barRoot.gameObject.SetActive(worldBar);
            if (worldBar)
            {
                Vector3 dir = Quaternion.AngleAxis(-barAngle, head.right) * head.forward;
                _barRoot.SetPositionAndRotation(head.position + dir * barDistance, Quaternion.LookRotation(dir, head.up));
            }
            // VR notice: just under the bar (the bar is about 3.6 degrees tall at 1.2 m; the notice about 4.8)
            bool worldNotice = vr && noticeOn;
            if (_noticeRoot.gameObject.activeSelf != worldNotice) _noticeRoot.gameObject.SetActive(worldNotice);
            if (worldNotice)
            {
                Vector3 nd = Quaternion.AngleAxis(-(barAngle - 4.6f), head.right) * head.forward;
                _noticeRoot.SetPositionAndRotation(head.position + nd * barDistance, Quaternion.LookRotation(nd, head.up));
            }
            // desktop: the screen overlay (does not move when the player turns)
            if (_overlay != null)
            {
                bool ov = !vr && !ended;
                if (_overlay.enabled != ov) _overlay.enabled = ov;
                bool ovNotice = !vr && noticeOn;
                if (_ovNoticeGo.activeSelf != ovNotice) _ovNoticeGo.SetActive(ovNotice);
            }

            if (ended && _open) SetOpen(false);
            if (!ended) RefreshBar(mm);
        }

        void RefreshBar(MissionManager mm)
        {
            if (mm == null || _bar == null) return;
            int n = mm.CurrentTaskNumber;
            string task = (n > 0 ? n + "/" + MissionState.ObjectiveCount + "  " : "") + mm.CurrentTitle();
            // shown from the start of the game: before START the full time and a score of 0
            bool started = mm.State.Phase != MissionPhase.NotStarted;
            float left = started ? mm.TimeRemaining : mm.timeLimitSeconds;
            string time = left > 0f && !float.IsInfinity(left) ? MissionScorer.FormatTime(left) : "";
            string score = "Score " + (started ? mm.CurrentScore : 0);
            string note = _unread ? "<color=#FFD54F><size=85%>(" + KeyName + ": new)</size></color>   " : "";
            string fps = showFps ? "   " + Perf.PerformanceMonitor.CurrentFps.ToString("0") + " fps" : "";
            string rightText = note + score + "   " + time + fps;
            if (PlayerReference.IsVR)
            {
                _bar.SetText(task);
                if (_right != null) _right.text = rightText;
            }
            else if (_ovLeft != null)
            {
                if (_ovLeft.text != task) _ovLeft.text = task;
                if (_ovRight.text != rightText) _ovRight.text = rightText;
            }
        }

        void SetOpen(bool open)
        {
            _open = open; DetailsOpen = open;
            if (_detailsRoot == null) return;
            _detailsRoot.gameObject.SetActive(open);
            if (!open) return;
            _unread = false;
            var head = PlayerReference.Head;
            if (head != null)
            {
                // in front of the player, a little below eye height, upright; it stays there while open
                Vector3 f = head.forward; f.y = 0f; if (f.sqrMagnitude < 0.001f) f = Vector3.forward; f.Normalize();
                _detailsRoot.SetPositionAndRotation(head.position + f * detailsDistance - Vector3.up * detailsDrop, Quaternion.LookRotation(f));
            }
            Audio.AudioManager.Play(Audio.AudioCue.UiClick, PlayerReference.HeadPosition, 0.4f);
            RefreshDetails();
        }

        void RefreshDetails()
        {
            var mm = MissionManager.Instance;
            if (mm == null || _details == null) return;
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>").Append(mm.CurrentInstruction()).Append("</b>");
            string tip = MissionManager.TipFor(mm.State.Phase);
            if (!string.IsNullOrEmpty(tip)) sb.Append("\n\n<color=#FFD54F>").Append(tip).Append("</color>");
            if (_messages.Count > 0)
            {
                sb.Append("\n\n<size=85%>Latest messages:");
                foreach (var m in _messages) sb.Append("\n").Append(m);
                sb.Append("</size>");
            }
            sb.Append("\n\n<size=75%><color=#9FB3C8>Score ").Append(mm.CurrentScore).Append("   -   ").Append(KeyName).Append(" closes this panel</color></size>");
            _details.SetText(sb.ToString());
        }

        static string KeyName => PlayerReference.IsVR ? "X" : "H";

        /// <summary>Desktop: H (not while typing). VR: X on the left controller (Y is the SANAD radio).</summary>
        bool TogglePressed()
        {
            if (PlayerReference.IsVR)
            {
                bool x = false;
                var dev = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                if (dev.isValid) dev.TryGetFeatureValue(CommonUsages.primaryButton, out x);   // X on the left Quest controller
                bool pressed = x && !_lastX; _lastX = x;
                return pressed;
            }
            if (SanadRadio.IsTyping || AIQuestionPanel.IsTyping || ConversationPanel.IsTyping) return false;
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.hKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.H);
#else
            return false;
#endif
        }
    }
}
