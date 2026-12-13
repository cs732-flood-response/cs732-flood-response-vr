using FloodResponse.AI;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.UI
{
    /// <summary>
    /// SANAD console. Four preset questions (large physical buttons) plus a free-text question:
    /// on Quest the system keyboard opens; in desktop mode press T and type, Enter to send.
    /// </summary>
    public class AIQuestionPanel : MonoBehaviour
    {
        public WorldTextPanel display;
        public Interaction.ConsoleButton[] presetButtons;
        public Interaction.ConsoleButton freeTextButton;

        public string[] presetQuestions =
        {
            "What should I do next?",
            "Which sandbag should I use?",
            "Which breaker goes first?",
            "How do I rescue the driver?"
        };

        const string Idle = "SANAD - CIVIL DEFENSE ASSISTANT\n\nAsk me about the response.\nPress a question button, or ASK (keyboard) for your own question.";
        string _typed = "";
        bool _typing;
        /// <summary>True while the desktop free-text box is open (movement keys are ignored).</summary>
        public static bool IsTyping { get; private set; }
        TouchScreenKeyboard _keyboard;

        void Start()
        {
            display?.SetText(Idle);
            for (int i = 0; i < presetButtons.Length && i < presetQuestions.Length; i++)
            {
                int idx = i;
                if (presetButtons[i] != null) presetButtons[i].onInteracted.AddListener(() => Ask(presetQuestions[idx]));
            }
            if (freeTextButton != null) freeTextButton.onInteracted.AddListener(BeginFreeText);
            if (AIAssistant.Instance != null)
            {
                AIAssistant.Instance.AnswerReady += a => display?.SetText("SANAD\n\n" + a + "\n\n(source: " + AIAssistant.Instance.LastSource + ")");
                AIAssistant.Instance.BusyChanged += b => { if (b) display?.SetText("SANAD\n\nThinking..."); };
            }
            if (MissionManager.Instance != null) MissionManager.Instance.MissionRestarted += () => display?.SetText(Idle);
        }

        public void Ask(string q)
        {
            if (AIAssistant.Instance == null) { display?.SetText("SANAD\n\n" + FallbackKnowledgeBase.Answer(q, MissionPhase.NotStarted)); return; }
            display?.SetText("SANAD\n\nQ: " + q + "\n\nThinking...");
            AIAssistant.Instance.Ask(q);
        }

        public void BeginFreeText()
        {
            if (TouchScreenKeyboard.isSupported)
            {
                _keyboard = TouchScreenKeyboard.Open("", TouchScreenKeyboardType.Default, false, false, false, false, "Ask SANAD a question");
                display?.SetText("SANAD\n\nType your question on the keyboard and press Done.");
            }
            else
            {
                _typing = true; IsTyping = true; _typed = "";
                Player.DesktopTextInput.Begin();                                       // Stage 13i: forget every key pressed before
                display?.SetText("SANAD\n\nType your question, Enter to send, Esc to cancel:\n\n> _");
            }
        }

        void Update()
        {
            IsTyping = _typing;
            if (_keyboard != null)
            {
                if (_keyboard.status == TouchScreenKeyboard.Status.Done) { string q = _keyboard.text; _keyboard = null; if (!string.IsNullOrWhiteSpace(q)) Ask(q); else display?.SetText(Idle); }
                else if (_keyboard.status != TouchScreenKeyboard.Status.Visible) { _keyboard = null; display?.SetText(Idle); }
                return;
            }
            // with the radio open, T types into the radio; next to Abu Fahad, T types to him
            if (!_typing) { if (DesktopKeyT() && !SanadRadio.IsOpen && !ConversationPanel.IsOpen) BeginFreeText(); return; }

            foreach (char c in DesktopInputString())
            {
                if (c == '\b') { if (_typed.Length > 0) _typed = _typed.Substring(0, _typed.Length - 1); }
                else if (c == '\n' || c == '\r') { _typing = false; IsTyping = false; Player.DesktopTextInput.End(); if (!string.IsNullOrWhiteSpace(_typed)) Ask(_typed); else display?.SetText(Idle); return; }
                else if (c == 27) { _typing = false; IsTyping = false; Player.DesktopTextInput.End(); display?.SetText(Idle); return; }
                else if (_typed.Length < 140) _typed += c;
            }
            display?.SetText("SANAD\n\nType your question, Enter to send, Esc to cancel:\n\n> " + _typed + "_");
        }

        static bool DesktopKeyT()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.tKey.wasPressedThisFrame && !PlayerReference.IsVR;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.T) && !PlayerReference.IsVR;
#else
            return false;
#endif
        }

        static string DesktopInputString()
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
