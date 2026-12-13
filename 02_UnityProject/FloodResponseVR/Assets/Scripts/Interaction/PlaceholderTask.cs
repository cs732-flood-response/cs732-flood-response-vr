using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Temporary stand-in for a task that is built in a later stage (Stage 4: driver rescue, Stage 6: convincing Abu
    /// Fahad). Pressing it during its phase completes the objective, so the whole mission can be played end to end now.
    /// Outside its phase it explains what has to happen first. Removed when the real interaction exists.
    /// </summary>
    public class PlaceholderTask : InteractableBase
    {
        public MissionPhase phase;
        public ObjectiveId objective;
        [TextArea] public string doneMessage = "Done.";
        public UI.WorldTextPanel label;
        public string labelText = "";

        protected override void Awake()
        {
            base.Awake();
            var mm = MissionManager.Instance;
            if (mm != null)
            {
                mm.PhaseChanged += _ => Refresh();
                mm.MissionRestarted += Refresh;
            }
            Refresh();
        }

        void Refresh()
        {
            var mm = MissionManager.Instance;
            bool done = mm != null && mm.State.IsComplete(objective);
            if (label != null) label.SetText(done ? labelText + "\n(done)" : labelText + "\n(test version)");
        }

        protected override void OnInteract(InteractionContext context)
        {
            var mm = MissionManager.Instance;
            if (mm == null) return;
            if (mm.State.IsComplete(objective)) { mm.RaiseFeedback("Already done.", true); return; }
            if (mm.State.Phase != phase)
            {
                mm.RaiseFeedback("Not yet: " + mm.CurrentInstruction(), false);
                Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position);
                return;
            }
            Audio.AudioManager.Play(Audio.AudioCue.Success, transform.position);
            mm.RaiseFeedback(doneMessage, true);
            mm.CompleteObjective(objective);
            Refresh();
        }
    }
}
