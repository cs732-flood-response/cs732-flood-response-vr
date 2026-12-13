using System.Collections.Generic;
using FloodResponse.Core;
using UnityEngine;
using UnityEngine.Events;

namespace FloodResponse.Interaction
{
    /// <summary>Task 3. Listens to the three breakers and validates the isolation order.</summary>
    public class PowerIsolationPanel : MonoBehaviour
    {
        public BreakerSwitch[] breakers;
        public UI.WorldTextPanel display;
        public UnityEvent onPowerIsolated = new UnityEvent();
        public UnityEvent onWrongBreaker = new UnityEvent();

        readonly List<char> _switched = new List<char>();
        public bool PowerIsolated { get; private set; }
        /// <summary>Breakers switched off in the correct order so far (0-3); back to 0 after a wrong breaker.</summary>
        public int CorrectSteps => PowerIsolated ? DecisionValidator.BreakerSequence.Length : _switched.Count;

        const string Locked = "DISTRIBUTION BOARD\n\nDANGER - LIVE\nComplete the hazard assessment before touching.";
        const string Manual =
            "DISTRIBUTION BOARD - LIVE\n\nIsolation procedure 4.2:\n" +
            "1. Main supply OFF\n2. Generator transfer OFF\n3. Shop circuits OFF\n\n" +
            "Breaker A = shop circuits\nBreaker B = generator transfer\nBreaker C = main supply";

        void Start()
        {
            foreach (var b in breakers) { if (b == null) continue; b.onSwitchedOff.AddListener(OnBreakerOff); b.SetInteractable(false); }
            display?.SetText(Locked);
            var mm = MissionManager.Instance;
            if (mm != null) { mm.PhaseChanged += OnPhaseChanged; mm.MissionRestarted += ResetPanel; }
        }

        void OnPhaseChanged(MissionPhase phase)
        {
            if (phase == MissionPhase.IsolatePower)
            {
                foreach (var b in breakers) if (b != null) b.SetInteractable(true);
                display?.SetText(Manual + "\n\n> Begin procedure.");
                PointToNextBreaker();
            }
        }

        /// <summary>Moves the objective marker onto the breaker that must be switched next.</summary>
        void PointToNextBreaker()
        {
            if (_switched.Count >= DecisionValidator.BreakerSequence.Length) { ObjectiveGuide.Override = null; return; }
            char next = DecisionValidator.BreakerSequence[_switched.Count];
            foreach (var b in breakers) if (b != null && char.ToUpperInvariant(b.breakerId) == next) { ObjectiveGuide.Override = b.transform; return; }
        }

        void ResetPanel()
        {
            ObjectiveGuide.Override = null;
            _switched.Clear(); PowerIsolated = false;
            foreach (var b in breakers) if (b != null) { b.ResetSwitch(); b.SetInteractable(false); }
            display?.SetText(Locked);
        }

        void OnBreakerOff(char id)
        {
            var mm = MissionManager.Instance;
            if (mm == null || PowerIsolated) return;
            _switched.Add(id);
            var result = DecisionValidator.ValidateBreakerSequence(_switched);
            mm.RecordDecision("Breaker " + id + " (step " + _switched.Count + ")", result.Correct);
            mm.RaiseFeedback(result.Feedback, result.Correct);
            display?.SetText(Manual + "\n\n> " + result.Feedback);

            if (!result.Correct)
            {
                Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position);
                onWrongBreaker?.Invoke();
                _switched.Clear();
                foreach (var b in breakers) if (b != null) b.ResetSwitch();
                PointToNextBreaker();
                return;
            }
            PointToNextBreaker();
            if (_switched.Count == DecisionValidator.BreakerSequence.Length)
            {
                PowerIsolated = true;
                ObjectiveGuide.Override = null;
                display?.SetText("DISTRIBUTION BOARD - ISOLATED\n\nAll breakers OFF. The sparking has stopped: the water at the shop is safe.");
                Audio.AudioManager.Play(Audio.AudioCue.Success, transform.position);
                onPowerIsolated?.Invoke();
                mm.CompleteObjective(ObjectiveId.IsolatePower);
            }
        }
    }
}
