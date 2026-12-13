using FloodResponse.Core;
using UnityEngine;
using UnityEngine.Events;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 5. One open bag slot in a pharmacy doorway (a "gap"). Accepts a Sandbag and validates it.
    /// The "beyond pointing" interaction: the volunteer must choose, carry and place a physical bag.
    /// When it belongs to a SandbagBarrier (several slots), the barrier shows the status and completes the objective
    /// after the last slot; on its own it behaves as a single-gap barrier.
    /// </summary>
    public class BarrierGap : MonoBehaviour
    {
        /// <summary>All slots in the scene (for the desktop "place" prompt, without searching the scene every frame).</summary>
        public static readonly System.Collections.Generic.List<BarrierGap> All = new System.Collections.Generic.List<BarrierGap>();

        public Transform attachPoint;
        public float desktopSnapRadius = 1.4f;
        [Tooltip("Which doorway this slot belongs to (shown on the status panel), e.g. 'West door'.")]
        public string doorway = "";
        [Tooltip("Optional: the faint outline on the ground showing where the bag goes; hidden while a bag is in the slot.")]
        public GameObject marker;
        public UI.WorldTextPanel display;
        [Tooltip("Optional: water running in through this gap; stops when the gap is closed.")]
        public ParticleSystem inflow;
        [Tooltip("Optional: muddy water jetting through when a torn bag is tried here (about 2 s).")]
        public ParticleSystem leakJet;
        public float leakSeconds = 2f;
        [HideInInspector] public SandbagBarrier barrier;
        public UnityEvent onBarrierClosed = new UnityEvent();

        public bool Closed { get; private set; }
        public Sandbag PlacedBag { get; private set; }

        const string Title = "PHARMACY SANDBAG BARRIER";
        const string Idle = Title + "\n\nDOORWAY OPEN - water entering\nPlace a FILLED sandbag on the marked spot.";

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Start()
        {
            if (attachPoint == null) attachPoint = transform;
            if (marker != null) marker.SetActive(!Closed);
            if (barrier == null)
            {
                display?.SetText(Idle);
                if (MissionManager.Instance != null)
                    MissionManager.Instance.MissionRestarted += () => { ResetGap(); display?.SetText(Idle); };
            }
        }

        public void ResetGap()
        {
            Closed = false; PlacedBag = null;
            if (inflow != null) inflow.Play();
            if (marker != null) marker.SetActive(true);
        }

        void Say(string feedback)
        {
            if (barrier != null) { barrier.Show(feedback); return; }
            display?.SetText((Closed ? Title + "\n\nDOORWAY BLOCKED - holding" : Idle) + (string.IsNullOrEmpty(feedback) ? "" : "\n\n> " + feedback));
        }

        /// <summary>
        /// Returns true when the bag was accepted and stays in a gap. snap = put the bag into the gap now (desktop drop,
        /// VR release near the gap); the XR socket positions socketed bags itself. A bag offered to a gap that is already
        /// closed goes to the nearest open gap of the same barrier instead.
        /// </summary>
        public bool TryPlace(GrabbableItem item, bool snap = false)
        {
            var bag = item as Sandbag;
            var mm = MissionManager.Instance;
            if (bag == null || mm == null) return false;
            if (PlacedBag == bag) return true;                      // already in this gap (e.g. the XR socket picks up a snapped bag)
            if (bag.IsSocketed) return false;                       // already in another gap: counted once only

            if (mm.State.Phase != MissionPhase.BuildBarrier && !Closed)
            {
                Say("STOP. Make the street safe first - the water here may be live.");
                mm.RaiseFeedback("Not yet: " + mm.CurrentInstruction(), false);
                Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position);
                return false;
            }
            if (Closed)
            {
                var other = barrier != null ? barrier.NearestOpen(item.transform.position, 3.5f) : null;
                if (other != null) return other.TryPlace(item, snap);
                Say("This spot already has a bag. Use an open marked spot.");
                return false;
            }

            var result = DecisionValidator.ValidateSandbag(bag.state);
            mm.RecordDecision("Sandbag: " + bag.state, result.Correct);
            mm.RaiseFeedback(result.Feedback, result.Correct);
            Audio.AudioManager.Play(result.Correct ? Audio.AudioCue.SandbagThud : Audio.AudioCue.Error, transform.position);

            if (!result.Correct)
            {
                Say(result.Feedback);
                if (bag.state == SandbagState.Torn) { bag.SpillSand(leakSeconds); if (leakJet != null && isActiveAndEnabled) StartCoroutine(Leak()); }
                return false;
            }

            Closed = true;
            PlacedBag = bag;
            bag.IsSocketed = true;
            if (snap) SnapDesktop(bag);
            if (inflow != null) inflow.Stop();
            if (marker != null) marker.SetActive(false);
            onBarrierClosed?.Invoke();
            if (barrier != null) barrier.OnGapClosed(this, result.Feedback);
            else { Say(result.Feedback); mm.CompleteObjective(ObjectiveId.BuildBarrier); }
            return true;
        }

        /// <summary>A torn bag in the gap does not hold: water jets straight through it for a moment.</summary>
        System.Collections.IEnumerator Leak()
        {
            leakJet.Play();
            yield return new WaitForSeconds(leakSeconds);
            if (leakJet != null) leakJet.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>Puts a bag exactly into the gap: fixed position and rotation, lined up with the barrier, no physics.</summary>
        public void SnapDesktop(GrabbableItem item)
        {
            // a bag carried on the desktop is already kinematic: setting its velocity would log
            // "Setting linear velocity of a kinematic body is not supported", so only a moving body is stopped
            if (item.Body != null)
            {
                if (!item.Body.isKinematic)
                {
#if UNITY_6000_0_OR_NEWER
                    item.Body.linearVelocity = Vector3.zero;
#else
                    item.Body.velocity = Vector3.zero;
#endif
                    item.Body.angularVelocity = Vector3.zero;
                }
                item.Body.isKinematic = true;
            }
            item.transform.SetParent(attachPoint != null ? attachPoint : transform, true);
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Same snap distance for every gap: horizontal distance from the bag to the gap, and height difference.</summary>
        public float SnapDistance(Vector3 p)
        {
            Vector3 a = attachPoint != null ? attachPoint.position : transform.position;
            Vector3 d = p - a;
            if (Mathf.Abs(d.y) > 2.0f) return float.PositiveInfinity;          // the slots lie on the ground: allow eye height
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>
        /// A bag let go near the barrier (desktop drop or VR release outside the socket) goes into the nearest open gap
        /// within desktopSnapRadius, during the barrier task. Wrong bags are rejected there with feedback.
        /// </summary>
        public static bool TrySnapNearest(GrabbableItem item)
        {
            var mm = MissionManager.Instance;
            if (item == null || item.IsSocketed || mm == null || mm.State.Phase != MissionPhase.BuildBarrier) return false;
            BarrierGap best = null; float bestD = float.MaxValue;
#if UNITY_6000_0_OR_NEWER
            foreach (var g in FindObjectsByType<BarrierGap>(FindObjectsSortMode.None))
#else
            foreach (var g in FindObjectsOfType<BarrierGap>())
#endif
            {
                if (g.Closed) continue;
                float d = g.SnapDistance(item.transform.position);
                if (d <= g.desktopSnapRadius && d < bestD) { bestD = d; best = g; }
            }
            return best != null && best.TryPlace(item, true);
        }
    }
}
