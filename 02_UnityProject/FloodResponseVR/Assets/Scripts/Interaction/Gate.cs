using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Proximity gate / barrier. A locked gate explains why it stays shut. The underpass barrier is a
    /// permanently closed decision point: trying it records one mistake and gives flood-safety feedback.
    /// </summary>
    public class Gate : InteractableBase
    {
        public Transform panel;
        public float openDistance = 3.5f;
        public float slideHeight = 2.4f;
        public float speed = 3f;
        public bool locked;
        public bool permanentlyClosed;
        [TextArea] public string lockedMessage = "Gate closed. Secure the house first.";
        public UI.WorldTextPanel display;
        public string gateName = "Gate";

        Vector3 _closedPos;
        bool _open;
        bool _mistakeRecorded;

        protected override void Awake()
        {
            base.Awake();
            if (panel == null) panel = transform;
            _closedPos = panel.localPosition;
            prompt = permanentlyClosed ? "Pass the barrier (" + gateName + ")" : "Open " + gateName;
            RefreshDisplay();
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += () => { _mistakeRecorded = false; RefreshDisplay(); };
        }

        public void Unlock()
        {
            locked = false;
            RefreshDisplay();
            Audio.AudioManager.Play(Audio.AudioCue.Success, transform.position, 0.6f);
        }

        void RefreshDisplay()
        {
            if (display == null) return;
            if (permanentlyClosed) display.SetText(gateName + "\n\nFLOODED\nDO NOT ENTER");
            else display.SetText(gateName + "\n\n" + (locked ? "CLOSED\n" + lockedMessage : "OPEN"));
        }

        protected override void OnInteract(InteractionContext context)
        {
            var mm = MissionManager.Instance;
            if (permanentlyClosed)
            {
                if (mm != null)
                {
                    if (!_mistakeRecorded) { mm.RecordDecision("Tried a flooded route: " + gateName, false); _mistakeRecorded = true; }
                    mm.RaiseFeedback("This way is flooded. Thirty centimetres of moving water can sweep an adult away. Never enter moving water.", false);
                }
                Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position);
                return;
            }
            if (locked)
            {
                mm?.RaiseFeedback(lockedMessage, false);
                Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position);
            }
        }

        void Update()
        {
            bool shouldOpen = false;
            if (!locked && !permanentlyClosed && PlayerReference.Head != null)
            {
                Vector3 p = PlayerReference.HeadPosition; p.y = transform.position.y;
                shouldOpen = Vector3.Distance(p, transform.position) < openDistance;
                var fam = Residents.FamilyNPC.Instance;
                if (!shouldOpen && fam != null && fam.IsFollowing)
                {
                    Vector3 c = fam.transform.position; c.y = transform.position.y;
                    shouldOpen = Vector3.Distance(c, transform.position) < openDistance;
                }
            }
            if (shouldOpen != _open)
            {
                _open = shouldOpen;
                Audio.AudioManager.Play(Audio.AudioCue.GateSlide, transform.position, 0.7f);
            }
            Vector3 target = _open ? _closedPos + Vector3.up * slideHeight : _closedPos;
            panel.localPosition = Vector3.MoveTowards(panel.localPosition, target, speed * Time.deltaTime);
        }
    }
}
