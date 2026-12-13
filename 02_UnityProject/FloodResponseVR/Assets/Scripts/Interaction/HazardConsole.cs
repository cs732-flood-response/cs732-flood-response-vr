using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 1. The three hazard buttons under the start table's screen; the volunteer picks the one to handle first.
    /// Wrong priorities are explained, cost time and can be retried (decision + feedback requirement). Stage 13: the
    /// screen is shared with the start screen (StartConsole) - it shows the alert before START and this report after.
    /// </summary>
    public class HazardConsole : MonoBehaviour
    {
        public UI.WorldTextPanel display;
        public ConsoleButton drainButton;
        public ConsoleButton electricalButton;
        public ConsoleButton carButton;

        const string Report =
            "<b>SITUATION - OLD MARKET STREET</b>\n\n" +
            "Storm drain at the shop .... BLOCKED, water rising\n" +
            "Shop power board ........... SPARKING, in the water\n" +
            "Stalled car in the current . DRIVER TRAPPED\n\n" +
            "Look at the street, then select the hazard to handle FIRST:\nDRAIN, ELECTRICAL or CAR (the buttons below).";

        void Start()
        {
            if (drainButton != null) drainButton.onInteracted.AddListener(() => Choose(HazardChoice.BlockedDrain));
            if (electricalButton != null) electricalButton.onInteracted.AddListener(() => Choose(HazardChoice.LiveElectricalPanel));
            if (carButton != null) carButton.onInteracted.AddListener(() => Choose(HazardChoice.ParkedCar));
            var mm = MissionManager.Instance;
            if (mm != null) mm.PhaseChanged += p => { if (p == MissionPhase.Assess) display?.SetText(Report); };
        }

        public void Choose(HazardChoice choice)
        {
            var mm = MissionManager.Instance;
            if (mm == null) return;

            if (mm.State.Phase == MissionPhase.NotStarted)
            {
                mm.RaiseFeedback("Read the alert, then press START RESPONSE first.", false);
                Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position);
                return;
            }
            if (mm.State.Phase != MissionPhase.Assess)
            {
                mm.RaiseFeedback("The hazard is chosen. Follow the task at the top of your view.", false);
                Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position);
                return;
            }

            var result = DecisionValidator.ValidateHazard(choice);
            mm.RecordDecision("Hazard priority: " + choice, result.Correct);
            Audio.AudioManager.Play(result.Correct ? Audio.AudioCue.Success : Audio.AudioCue.Error, transform.position);
            mm.RaiseFeedback("SANAD: " + result.Feedback, result.Correct);
            if (result.Correct)
            {
                display?.SetText(Report + "\n\n> " + result.Feedback + "\n\n<b>RESPONSE IN PROGRESS</b> - your task is at the top of your view (H / X for details).");
                mm.CompleteObjective(ObjectiveId.AssessHazards);
            }
            else
            {
                // a wrong priority costs time: the water keeps rising while the team is sent the wrong way
                int s = Mathf.RoundToInt(mm.wrongHazardPenaltySeconds);
                display?.SetText(Report + "\n\n> SANAD: " + result.Feedback + "\n> Time lost: " + s + " s. Choose again.");
                mm.AddTimePenalty(mm.wrongHazardPenaltySeconds, "wrong hazard priority");
            }
        }
    }
}
