using System;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.UI
{
    /// <summary>
    /// The conversation with Abu Fahad: a panel that appears beside him (turned to the player) with his last line, the
    /// player's last line, the 3 preset replies (always shown: typing in VR is slow) and TYPE for the player's own words.
    /// Desktop: aim and click a button, or keys 1-3, T to type (Enter sends, Esc cancels). VR: point and pull the trigger;
    /// TYPE opens the headset keyboard (Arabic or English). AbuFahadNPC decides what happens.
    /// </summary>
    public class ConversationPanel : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        /// <summary>True while the desktop free-text line is open (movement keys are ignored).</summary>
        public static bool IsTyping { get; private set; }
        /// <summary>Where the open panel stands (the task HUD moves out of its way).</summary>
        public static Vector3 OpenPosition { get; private set; }

        public Transform panelRoot;
        public WorldTextPanel display;          // his line and the options (English)
        public WorldTextPanel youLine;          // the player's last line (may be Arabic: its own panel, so it is shaped right to left)
        public Interaction.ConsoleButton[] optionButtons = new Interaction.ConsoleButton[3];
        public Interaction.ConsoleButton typeButton;

        public event Action<int> OptionChosen;  // button index 0..2 (AbuFahadNPC maps it to a preset)
        public event Action<string> TextSent;

        string[] _options = new string[0];
        string _his = "", _status = "";
        bool _busy, _typingAllowed = true;
        string _typed = "";
        TouchScreenKeyboard _keyboard;

        void Start()
        {
            for (int i = 0; i < optionButtons.Length; i++)
            {
                int idx = i;
                if (optionButtons[i] != null) optionButtons[i].onInteracted.AddListener(() => Choose(idx));
            }
            if (typeButton != null) typeButton.onInteracted.AddListener(BeginTyping);
            Close();
        }

        public void Open(Vector3 position, string[] options)
        {
            _options = options ?? new string[0];
            if (panelRoot != null)
            {
                panelRoot.gameObject.SetActive(true);
                panelRoot.position = position;
                Vector3 look = position - PlayerReference.HeadPosition; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) panelRoot.rotation = Quaternion.LookRotation(look);
            }
            IsOpen = true;
            OpenPosition = position;
            Redraw();
        }

        public void Close()
        {
            IsOpen = false; IsTyping = false; _keyboard = null;
            if (panelRoot != null) panelRoot.gameObject.SetActive(false);
        }

        /// <summary>His line, and a short status under it (e.g. "Abu Fahad is thinking...").</summary>
        public void ShowHis(string line, string status = "") { _his = line ?? ""; _status = status ?? ""; Redraw(); }
        public void ShowYou(string line) { youLine?.SetText(string.IsNullOrEmpty(line) ? "" : "YOU:  " + line); }
        public void SetBusy(bool busy) { _busy = busy; Redraw(); }
        /// <summary>After the turn limit only the preset replies remain.</summary>
        public void SetTypingAllowed(bool allowed) { _typingAllowed = allowed; if (typeButton != null) typeButton.gameObject.SetActive(allowed); Redraw(); }
        public void SetOptionsVisible(bool visible)
        {
            foreach (var b in optionButtons) if (b != null) b.gameObject.SetActive(visible);
            if (typeButton != null) typeButton.gameObject.SetActive(visible && _typingAllowed);
            if (!visible) _options = new string[0];
            Redraw();
        }

        void Redraw()
        {
            if (display == null) return;
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>ABU FAHAD:</b>\n\"").Append(_his).Append("\"\n");
            if (!string.IsNullOrEmpty(_status)) sb.Append("<i>").Append(_status).Append("</i>\n");
            if (_options.Length > 0 && !_busy)
            {
                sb.Append("\n<b>YOUR REPLY</b> - choose one").Append(_typingAllowed ? ", or TYPE your own words" : "").Append(":\n");
                for (int i = 0; i < _options.Length; i++) sb.Append("<b>").Append(i + 1).Append("</b>  ").Append(_options[i]).Append('\n');
            }
            if (IsTyping) sb.Append("\n<b>Type, Enter to send, Esc to cancel:</b>\n> ").Append(_typed).Append('_');
            display.SetText(sb.ToString());
        }

        void Choose(int idx)
        {
            if (!IsOpen || _busy || idx < 0 || idx >= _options.Length) return;
            IsTyping = false; _keyboard = null;
            OptionChosen?.Invoke(idx);
        }

        public void BeginTyping()
        {
            if (!IsOpen || _busy || !_typingAllowed) return;
            if (TouchScreenKeyboard.isSupported)
            {
                _keyboard = TouchScreenKeyboard.Open("", TouchScreenKeyboardType.Default, false, false, false, false, "Talk to Abu Fahad");
                _status = "Type on the keyboard and press Done."; Redraw();
            }
            else { IsTyping = true; _typed = ""; Player.DesktopTextInput.Begin(); Redraw(); }   // Stage 13i: forget every key pressed before
        }

        void Send(string text)
        {
            IsTyping = false; _keyboard = null;
            if (string.IsNullOrWhiteSpace(text)) { Redraw(); return; }
            TextSent?.Invoke(text.Trim());
        }

        void Update()
        {
            if (!IsOpen) return;
            if (_keyboard != null)
            {
                if (_keyboard.status == TouchScreenKeyboard.Status.Done) Send(_keyboard.text);
                else if (_keyboard.status != TouchScreenKeyboard.Status.Visible) { _keyboard = null; _status = ""; Redraw(); }
                return;
            }
            if (PlayerReference.IsVR || SanadRadio.IsOpen || SanadRadio.IsTyping || AIQuestionPanel.IsTyping) return;
            if (IsTyping) { UpdateTyping(); return; }
            int n = NumberKey();
            if (n >= 1 && n <= _options.Length) Choose(n - 1);
            else if (KeyT()) BeginTyping();
        }

        void UpdateTyping()
        {
            foreach (char c in DesktopText())
            {
                if (c == '\b') { if (_typed.Length > 0) _typed = _typed.Substring(0, _typed.Length - 1); }
                else if (c == '\n' || c == '\r') { Player.DesktopTextInput.End(); Send(_typed); return; }
                else if (c == 27) { IsTyping = false; Player.DesktopTextInput.End(); Redraw(); return; }
                else if (_typed.Length < 200 && !char.IsControl(c)) _typed += c;
            }
            Redraw();
        }

        // ------------------------------------------------------------------ desktop input
        static int NumberKey()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return 0;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 3;
            return 0;
#elif ENABLE_LEGACY_INPUT_MANAGER
            for (int i = 1; i <= 3; i++) if (Input.GetKeyDown(KeyCode.Alpha0 + i)) return i;
            return 0;
#else
            return 0;
#endif
        }

        static bool KeyT()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.tKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.T);
#else
            return false;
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
