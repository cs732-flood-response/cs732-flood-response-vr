using System.Collections;
using System.Text;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.UI
{
    /// <summary>
    /// Defined ending: objectives, time, decisions, mistakes, AI interactions, score and rank, shown right in front of the
    /// player wherever the response ends (on the terrace, or anywhere when the time runs out), with a RESTART button under
    /// it (VR: point and pull the trigger; desktop: click it or press Enter). Stage 13 (Reem): the player never walks back
    /// to the table to restart - RESTART fades to black, resets the mission and puts the player back at the start point
    /// (AssemblyPointZone), then fades back in. The table keeps only START.
    /// </summary>
    public class ResultsScreen : MonoBehaviour
    {
        [Tooltip("Optional results display on the table (the old scene); the city scene shows the results only in view.")]
        public WorldTextPanel display;
        [Tooltip("Optional RESTART button on the table (the old scene).")]
        public Interaction.ConsoleButton restartButton;

        [Header("Results in view (built by the scene builder; made at runtime without a button if missing)")]
        public WorldTextPanel popup;
        public Interaction.ConsoleButton popupRestart;

        /// <summary>True while RESTART fades out, resets and fades back in.</summary>
        public static bool Restarting { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Restarting = false; }

        const string Waiting = "RESPONSE RESULTS\n\n(available when the response ends)";

        void Start()
        {
            display?.SetText(Waiting);
            if (restartButton != null) restartButton.onInteracted.AddListener(RequestRestart);
            if (popupRestart != null) popupRestart.onInteracted.AddListener(RequestRestart);
            if (popup != null) popup.gameObject.SetActive(false);
            var mm = MissionManager.Instance;
            if (mm != null)
            {
                mm.PhaseChanged += p => { if (p == MissionPhase.Complete || p == MissionPhase.Failed) Show(mm); };
                mm.MissionRestarted += () => { display?.SetText(Waiting); if (popup != null) popup.gameObject.SetActive(false); };
            }
        }

        void Show(MissionManager mm)
        {
            var s = mm.State;
            var sb = new StringBuilder();
            sb.AppendLine(s.Phase == MissionPhase.Complete ? "<b>RESPONSE COMPLETE - EVERYONE ON THE SAFE FLOOR</b>" : "<b>MISSION FAILED - THE WATER ROSE TOO HIGH</b>");
            sb.AppendLine();
            sb.AppendLine("Objectives  " + s.Completed.Count + "/" + MissionState.ObjectiveCount);
            foreach (var id in MissionManager.AllObjectives())
                sb.AppendLine((s.IsComplete(id) ? " [x] " : " [ ] ") + MissionManager.Describe(id));
            sb.AppendLine();
            sb.AppendLine("Time             " + MissionScorer.FormatTime(s.ElapsedSeconds) +
                          (s.PenaltySeconds > 0f ? "  (incl. " + Mathf.RoundToInt(s.PenaltySeconds) + " s penalty)" : ""));
            sb.AppendLine("Correct decisions " + s.CorrectDecisions);
            sb.AppendLine("Mistakes          " + s.Mistakes);
            sb.AppendLine("AI interactions   " + s.AiInteractions + (s.AiFallbackCount > 0 ? " (" + s.AiFallbackCount + " offline)" : ""));
            int score = MissionScorer.Calculate(s);
            sb.AppendLine("<b>SCORE  " + score + "   RANK " + MissionScorer.Rank(score) + "</b>");
            string results = sb.ToString();
            display?.SetText(results);
            string how = PlayerReference.IsVR ? "To play again: point at RESTART below and pull the trigger."
                                              : "To play again: click RESTART below or press ENTER.";
            ShowInView(results + "\n" + how);
            PersistSummary(results);
        }

        // ------------------------------------------------------------------ RESTART from anywhere
        void Update()
        {
            if (Restarting || popup == null || !popup.gameObject.activeSelf) return;
            if (SanadRadio.IsTyping || ConversationPanel.IsTyping || AIQuestionPanel.IsTyping) return;   // Enter sends a typed question there
            if (EnterPressed()) RequestRestart();
        }

        static bool EnterPressed()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) return true;
#endif
            return false;
        }

        /// <summary>RESTART: fade to black, reset the mission (the player is put back at the start point), fade back in.</summary>
        public void RequestRestart()
        {
            var mm = MissionManager.Instance;
            if (Restarting || mm == null || mm.State.Phase == MissionPhase.NotStarted) return;
            StartCoroutine(RestartRoutine(mm));
        }

        IEnumerator RestartRoutine(MissionManager mm)
        {
            Restarting = true;
            var fade = ScreenFade.Instance;
            if (fade != null) yield return fade.FadeTo(1f, 0.6f, "Back to the start point...");
            mm.RestartMission();                                                    // AssemblyPointZone moves the player to the start
            yield return new WaitForSeconds(0.4f);
            if (fade != null) { fade.SetText(""); yield return fade.FadeTo(0f, 0.8f); }
            Restarting = false;
        }

        // ------------------------------------------------------------------ results right in front of the player
        const float PopupDistance = 3f, PopupHalfWidth = 0.6f;

        /// <summary>
        /// Shows the results on a panel about 3 m from the player, in the open direction nearest to where the player looks
        /// (never into a wall). It stays where it is and only moves back into view if the player walks away or turns far away.
        /// </summary>
        void ShowInView(string text)
        {
            if (popup == null)       // old scenes: a panel without a button (Enter still restarts)
                popup = WorldTextPanel.Create("Results (in view)", null, Vector3.zero, Quaternion.identity, 1.1f, 1.05f, 20,
                                              new Color(0.03f, 0.08f, 0.05f, 0.96f));
            popup.gameObject.SetActive(true);
            popup.SetText(text);
            PlaceInView(true);
        }

        void PlaceInView(bool force)
        {
            var head = PlayerReference.Head;
            if (popup == null || head == null) return;
            Vector3 fwd = head.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 to = popup.transform.position - head.position;
            Vector3 toFlat = new Vector3(to.x, 0f, to.z);
            if (!force && toFlat.magnitude < PopupDistance + 3f && Vector3.Angle(fwd, toFlat) < 70f) return;

            // the open direction nearest to the view: nothing within 3 m (+ margin) across the panel's width (the panel's own
            // RESTART button is left out of the test)
            var own = popup.GetComponentsInChildren<Collider>();
            foreach (var c in own) c.enabled = false;
            Vector3 dir = fwd; float dist = PopupDistance; float bestFree = -1f; Vector3 bestDir = fwd;
            for (int k = 0; k <= 9; k++)
            {
                bool found = false;
                foreach (int sign in new[] { 1, -1 })
                {
                    if (k == 0 && sign < 0) continue;
                    Vector3 d = Quaternion.Euler(0f, sign * k * 20f, 0f) * fwd;
                    float free = Physics.SphereCast(head.position, PopupHalfWidth, d, out var hit, PopupDistance + 0.6f, ~0, QueryTriggerInteraction.Ignore)
                                 ? hit.distance : PopupDistance + 0.6f;
                    if (free >= PopupDistance + 0.5f) { dir = d; found = true; break; }
                    if (free > bestFree) { bestFree = free; bestDir = d; }
                }
                if (found) { bestFree = -2f; break; }
            }
            foreach (var c in own) c.enabled = true;
            if (bestFree > -2f) { dir = bestDir; dist = Mathf.Clamp(bestFree - 0.5f, 1.4f, PopupDistance); }   // nowhere fully open: the most open way
            // a little higher than before (Stage 13): the RESTART button hangs under the panel at chest height
            popup.transform.position = head.position + dir * dist + Vector3.up * 0.1f;
            popup.transform.rotation = Quaternion.LookRotation(dir);
        }

        void LateUpdate()
        {
            if (popup != null && popup.gameObject.activeSelf && !Restarting) PlaceInView(false);
        }

        static void PersistSummary(string text)
        {
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(Application.persistentDataPath, "results_log.txt"),
                                               System.DateTime.Now + "\n" + text + "\n----\n"); }
            catch { }
        }
    }
}
