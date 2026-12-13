using System.Text;
using UnityEngine;

namespace FloodResponse.Player
{
    /// <summary>
    /// Collects typed characters for the desktop typing lines (SANAD radio, SANAD console, Abu Fahad) when the new Input
    /// System is active.
    /// Stage 13i (playtest: the radio's typing line fell back to the menu): the keys were collected ALL the time, also
    /// while walking, and nothing emptied the buffer - so a typing line first read every old key (WASD, and an old Esc
    /// that cancelled it at once, or an old Enter that sent the walking keys). Now the buffer is emptied when a line
    /// opens (Begin) and keys are collected only while one is open. Active tells the game's shortcuts to stay quiet.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class DesktopTextInput : MonoBehaviour
    {
        static readonly StringBuilder Buffer = new StringBuilder();
        static int _lastTypingFrame = -10;

        /// <summary>A desktop typing line is open right now (any of the three).</summary>
        static bool AnyLineOpen => UI.SanadRadio.IsTyping || UI.AIQuestionPanel.IsTyping || UI.ConversationPanel.IsTyping;

        /// <summary>
        /// True while a typing line is open, and also in the frame where Enter or Esc closed it (and the next one), so
        /// that key does nothing else (no cursor change, no results-screen restart...). Game shortcuts check this.
        /// </summary>
        public static bool Active
        {
            get
            {
                if (AnyLineOpen) { _lastTypingFrame = Time.frameCount; return true; }
                return Time.frameCount - _lastTypingFrame <= 1;
            }
        }

        /// <summary>A typing line opens: forget every key pressed before (including the T that opened it).</summary>
        public static void Begin()
        {
            lock (Buffer) Buffer.Clear();
            _lastTypingFrame = Time.frameCount;
        }

        /// <summary>A typing line closed (sent or cancelled) this frame: that Enter / Esc must not reach the game.</summary>
        public static void End()
        {
            lock (Buffer) Buffer.Clear();
            _lastTypingFrame = Time.frameCount;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { lock (Buffer) Buffer.Clear(); _lastTypingFrame = -10; }

#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
        void OnEnable()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null) kb.onTextInput += OnText;
        }
        void OnDisable()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null) kb.onTextInput -= OnText;
        }
        void OnText(char c)
        {
            if (c < 32 || !AnyLineOpen) return;                                   // only while a typing line is open
            lock (Buffer) Buffer.Append(c);
        }

        void Update()
        {
            if (!AnyLineOpen) return;
            _lastTypingFrame = Time.frameCount;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.backspaceKey.wasPressedThisFrame) lock (Buffer) Buffer.Append('\b');
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) lock (Buffer) Buffer.Append('\n');
            if (kb.escapeKey.wasPressedThisFrame) lock (Buffer) Buffer.Append((char)27);
        }
#endif

        public static string ConsumeFrameText()
        {
            lock (Buffer)
            {
                string s = Buffer.ToString().Replace("\r", "");
                Buffer.Clear();
                return s;
            }
        }
    }
}
