using System.Collections.Generic;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Residents
{
    /// <summary>
    /// Task 5. The family (a mother and her son) wait behind their gate. After the house is
    /// secured, talking to them starts breadcrumb following along the volunteer's recent path.
    /// </summary>
    public class FamilyNPC : Interaction.InteractableBase
    {
        public static FamilyNPC Instance { get; private set; }

        public float followSpeed = 2.6f;      // normal walking pace
        public float catchUpSpeed = 4.5f;     // used when the volunteer is far ahead
        public float followDistance = 1.8f;
        public float breadcrumbSpacing = 0.75f;
        public UI.WorldTextPanel speechBubble;
        [Tooltip("Optional animated character models; their Animator gets a 'Walking' bool.")]
        public Animator[] animators = new Animator[0];
        static readonly int WalkingHash = Animator.StringToHash("Walking");
        static readonly int SittingHash = Animator.StringToHash("Sitting");
        [Tooltip("Where the family goes once safe (a bench under the assembly-point shelter). Its forward = facing direction.")]
        public Transform restPoint;
        [Tooltip("World height of the bench seat; once seated each person is lifted so the hips rest on it.")]
        public float seatTopY = float.NaN;
        [Tooltip("Chair positions (bottom centre, forward = facing). Each seated person is moved so the hips are over the nearest one.")]
        public Transform[] seats = new Transform[0];
        bool _seated, _seatFitted;
        float _seatTimer;
        readonly Dictionary<Transform, Vector3> _modelLocal = new Dictionary<Transform, Vector3>();

        public bool IsFollowing { get; private set; }
        public bool IsSafe { get; private set; }

        readonly List<Vector3> _trail = new List<Vector3>();
        Vector3 _spawnPos;
        Quaternion _spawnRot;
        float _bubbleTimer;

        const string WaitingLine = "We're here! We can't get through the water alone.";

        protected override void Awake()
        {
            base.Awake();
            Instance = this;
            prompt = "Talk to the family";
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
            Say(WaitingLine, 0f);
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += ResetFamily;
        }

        void ResetFamily()
        {
            IsFollowing = false; IsSafe = false; _trail.Clear(); _seated = false; _seatFitted = false; SetSitting(false);
            foreach (var kv in _modelLocal) if (kv.Key != null) kv.Key.localPosition = kv.Value;
            transform.SetPositionAndRotation(_spawnPos, _spawnRot);
            Say(WaitingLine, 0f);
        }

        protected override void OnInteract(Interaction.InteractionContext context)
        {
            var mm = MissionManager.Instance;
            if (mm == null) return;
            if (mm.State.Phase != MissionPhase.MoveUp)
            {
                Say("Please make the street safe first.", 5f);
                mm.RaiseFeedback("Make the street safe first.", false);
                return;
            }
            if (IsFollowing) { Say("We're right behind you.", 3f); return; }
            IsFollowing = true;
            _trail.Clear();
            Say("Thank you. Lead the way - we'll stay close behind you.", 6f);
            Audio.AudioManager.Play(Audio.AudioCue.Success, transform.position, 0.8f);
        }

        public void MarkSafe()
        {
            if (IsSafe) return;
            IsSafe = true; IsFollowing = false;
            Say(restPoint != null ? "We're safe. We'll wait on the bench under the shelter - thank you, volunteer." : "We're safe. Thank you, volunteer.", 10f);
        }

        void Update()
        {
            if (_bubbleTimer > 0f) { _bubbleTimer -= Time.deltaTime; if (_bubbleTimer <= 0f && speechBubble != null) speechBubble.SetText(IsSafe ? "" : "family"); }
            if (speechBubble != null && PlayerReference.Head != null)
            {
                Vector3 look = speechBubble.transform.position - PlayerReference.HeadPosition; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) speechBubble.transform.rotation = Quaternion.LookRotation(look);
            }
            if (IsSafe && restPoint != null) { GoToRest(); return; }
            if (!IsFollowing || PlayerReference.Head == null) { SetWalking(false); return; }

            Vector3 playerFeet = PlayerReference.FeetPosition; playerFeet.y = transform.position.y;
            if (_trail.Count == 0 || Vector3.Distance(_trail[_trail.Count - 1], playerFeet) > breadcrumbSpacing)
                _trail.Add(playerFeet);

            bool walking = _trail.Count > 0 && Vector3.Distance(transform.position, playerFeet) > followDistance;
            SetWalking(walking);
            if (walking)
            {
                Vector3 target = _trail[0];
                float gap = Vector3.Distance(transform.position, playerFeet);
                float speed = Mathf.Lerp(followSpeed, catchUpSpeed, Mathf.InverseLerp(3f, 8f, gap));
                transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                Vector3 dir = target - transform.position; dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 6f * Time.deltaTime);
                if (Vector3.Distance(transform.position, target) < 0.1f) _trail.RemoveAt(0);
            }
            SnapToGround();
        }

        /// <summary>After reaching the assembly point: walk under the shelter, turn round and sit on the bench.</summary>
        void GoToRest()
        {
            if (_seated) { FitToSeat(); return; }
            Vector3 target = restPoint.position;
            Vector3 flat = target - transform.position; flat.y = 0f;
            if (flat.magnitude > 0.08f)
            {
                SetWalking(true);
                transform.position = Vector3.MoveTowards(transform.position, new Vector3(target.x, transform.position.y, target.z), followSpeed * 0.8f * Time.deltaTime);
                if (flat.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 6f * Time.deltaTime);
                SnapToGround();
                return;
            }
            SetWalking(false);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, restPoint.rotation, 180f * Time.deltaTime);
            if (Quaternion.Angle(transform.rotation, restPoint.rotation) < 2f)
            {
                transform.SetPositionAndRotation(target, restPoint.rotation);
                _seated = true; _seatTimer = 0f;
                SetSitting(true);
            }
        }

        /// <summary>
        /// The sitting clip was recorded on a chair of a different height; after the pose has settled, lift (or lower)
        /// each person so the hips sit just above the seat.
        /// </summary>
        void FitToSeat()
        {
            if (_seatFitted || float.IsNaN(seatTopY)) return;
            _seatTimer += Time.deltaTime;
            if (_seatTimer < 0.9f) return;
            foreach (var a in animators)
            {
                if (a == null || !a.isHuman) continue;
                var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                if (hips == null) continue;
                if (!_modelLocal.ContainsKey(a.transform)) _modelLocal[a.transform] = a.transform.localPosition;
                Vector3 move = Vector3.up * Mathf.Clamp(seatTopY + 0.09f - hips.position.y, -0.4f, 0.6f);
                // horizontally: hips over the middle of the nearest chair seat, a little toward the backrest
                Transform best = null; float bestD = float.MaxValue;
                foreach (var seat in seats)
                {
                    if (seat == null) continue;
                    float d = Vector2.Distance(new Vector2(seat.position.x, seat.position.z), new Vector2(hips.position.x, hips.position.z));
                    if (d < bestD) { bestD = d; best = seat; }
                }
                if (best != null && bestD < 1.2f)
                {
                    Vector3 target = best.position - best.forward * 0.04f;
                    a.transform.position += new Vector3(target.x - hips.position.x, 0f, target.z - hips.position.z);
                    // vertically: put the lowest point of the body above the seat (thighs / bottom) right on the seat surface.
                    // Measured on the real skinned mesh, so it works for the adult and the child alike.
                    float low = LowestPointOverSeat(a, best);
                    if (!float.IsNaN(low)) move.y = Mathf.Clamp(seatTopY + 0.01f - low, -0.4f, 0.6f);
                }
                move.x = 0f; move.z = 0f;
                a.transform.position += move;
            }
            _seatFitted = true;
        }

        static float LowestPointOverSeat(Animator a, Transform seat)
        {
            float low = float.PositiveInfinity;
            var baked = new Mesh();
            foreach (var smr in a.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null) continue;
                smr.BakeMesh(baked);
                var m = smr.transform.localToWorldMatrix;
                var verts = baked.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(verts[i]);
                    Vector3 d = p - seat.position;
                    if (Mathf.Abs(Vector3.Dot(d, seat.right)) > 0.17f || Mathf.Abs(Vector3.Dot(d, seat.forward)) > 0.17f) continue;
                    if (p.y < low) low = p.y;
                }
            }
            Destroy(baked);
            return float.IsPositiveInfinity(low) ? float.NaN : low;
        }

        void SetSitting(bool sitting)
        {
            foreach (var a in animators)
                if (a != null && a.runtimeAnimatorController != null)
                    foreach (var p in a.parameters) if (p.nameHash == SittingHash) { a.SetBool(SittingHash, sitting); break; }
        }

        /// <summary>Keeps the family's feet on the street/sidewalk/platform so they never float or sink.</summary>
        void SnapToGround()
        {
            Vector3 origin = transform.position + Vector3.up * 1.2f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;                 // ignore our own colliders
                if (h.collider.GetComponentInParent<Interaction.GrabbableItem>() != null) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (!float.IsNegativeInfinity(best))
            {
                var p = transform.position;
                p.y = Mathf.Lerp(p.y, best, 0.5f);
                transform.position = p;
            }
        }

        void SetWalking(bool walking)
        {
            foreach (var a in animators) if (a != null && a.runtimeAnimatorController != null) a.SetBool(WalkingHash, walking);
        }

        void Say(string text, float seconds)
        {
            if (speechBubble == null) return;
            speechBubble.SetText("The family\n\n\"" + text + "\"");
            _bubbleTimer = seconds;
        }
    }
}
