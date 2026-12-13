using FloodResponse.Core;
using UnityEngine;
using UnityEngine.XR;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 4. The lifebuoy from the Civil Defense vehicle, on a rope. Taken from its hooks, thrown towards the driver on
    /// the car roof (desktop: aim and click, it flies in an arc to the aim point; VR: a real physics throw). Landing
    /// within catchRadius of the driver = caught (the driver then holds it while being pulled in, see DriverNPC).
    /// Stage 13j (playtest: after a miss the lifebuoy was often lost and had to be fetched from the truck): a miss stays
    /// tied to the rope where it landed (the strong current carries it downstream, never farther than the rope); the
    /// player pulls it back by holding the mouse button or E (VR: the trigger) - on desktop it comes straight into the
    /// hand, in VR it stops in front of the player to grab. Lost from the rope only when the player walks more than
    /// ropeLength away from it.
    /// Stage 10h: dropped (VR: let go without a throw) it stays where it fell - on the water it floats there - and can be
    /// taken again. It goes back to its hooks on the truck only when it is really lost (taken by the strong current,
    /// drifted away, fallen under the ground) or after untouchedReturnSeconds without being touched.
    /// </summary>
    public class Lifebuoy : GrabbableItem
    {
        public enum State { Stowed, Held, Flying, Floating, Reeling, Loose, Caught, Carried, Done }

        public DriverNPC driver;
        [Tooltip("Where to stand for the throw: the pharmacy pavement beside the car. The guide points here until the player is on that pavement.")]
        public Transform throwSpot;
        public Transform water;                      // flood plane: its height is the water surface
        public LineRenderer rope;
        public float catchRadius = 2.5f;
        public float maxThrowDistance = 14f;

        [Header("On the rope after a miss (Stage 13j)")]
        [Tooltip("The rope's length: walk farther than this from the lifebuoy on the rope and it slips out of your hand (back to the truck).")]
        public float ropeLength = 18f;
        [Tooltip("How fast it comes back while the pull is held (m/s).")]
        public float pullSpeed = 3f;
        [Tooltip("Back in the hand when it is this close to the player's feet.")]
        public float arriveDistance = 1.2f;

        /// <summary>The lifebuoy lies on the rope after a miss: holding the pull brings it back (the desktop prompt shows it).</summary>
        public static bool OnRopeNow { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { OnRopeNow = false; }

        [Header("Dropped or lost (Stage 10h)")]
        [Tooltip("A dropped lifebuoy nobody touches goes back to the truck after this many seconds.")]
        public float untouchedReturnSeconds = 30f;
        [Tooltip("Lost when it has drifted this far from where it was dropped.")]
        public float driftLostDistance = 6f;
        [Tooltip("Lost when it has been in the strong current around the car this long (the player must not go in there).")]
        public float currentLostSeconds = 2f;
        [Tooltip("Lost when it is this far below the water surface (fallen through the ground).")]
        public float underGroundDepth = 0.6f;

        public State Current { get; private set; } = State.Stowed;

        float _stateTime;
        Vector3 _ropeAnchor;
        Transform _holder;
        Transform _homeParent; Vector3 _homePos; Quaternion _homeRot;
        // dropped
        float _untouched, _inCurrent;
        bool _floatingLoose;
        Vector3 _dropPoint;
        Vector3 _heldVel, _lastHeldPos;
        CurrentDangerZone _current;
        Bounds _waterArea; bool _haveWaterArea;

        protected override void Awake()
        {
            base.Awake();
            displayName = "Lifebuoy";
            _homeParent = transform.parent; _homePos = transform.localPosition; _homeRot = transform.localRotation;
            if (Body != null) Body.isKinematic = true;                       // hangs on its hooks
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += () =>
            {
                // back on its hooks on the vehicle
                transform.SetParent(_homeParent, false); transform.localPosition = _homePos; transform.localRotation = _homeRot;
                if (Body != null) Body.isKinematic = true;
                SetState(State.Stowed); ObjectiveGuide.Override = null;
            };
            SetState(State.Stowed);
        }

        void Start()
        {
            _current = FindObjectOfType<CurrentDangerZone>();
            // where there is flood water: the street plane and the start lot piece (not the sloping shore band)
            if (water != null)
                foreach (var r in water.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.ToLowerInvariant().Contains("edge") || r.name.ToLowerInvariant().Contains("shore")) continue;
                    if (!_haveWaterArea) { _waterArea = r.bounds; _haveWaterArea = true; } else _waterArea.Encapsulate(r.bounds);
                }
        }

        /// <summary>Back on its hooks on the truck (lost, or not touched for a long time); a short notice says so.</summary>
        void ReturnToTruck(string why)
        {
            transform.SetParent(_homeParent, false); transform.localPosition = _homePos; transform.localRotation = _homeRot;
            if (Body != null) { SetVelocity(Body, Vector3.zero); Body.isKinematic = true; }
            SetState(State.Stowed);
            if ((driver != null && ObjectiveGuide.Override == driver.transform) || (throwSpot != null && ObjectiveGuide.Override == throwSpot))
                ObjectiveGuide.Override = null;
            UI.MissionHUD.ShowNotice("The lifebuoy " + why + ". It is back on the Civil Defense truck - take it from there.", true, 6f);
        }

        static bool InDriversHands(State s) => s == State.Caught || s == State.Carried;

        void SetState(State s)
        {
            var prev = Current;
            Current = s; _stateTime = 0f;
            OnRopeNow = s == State.Floating || s == State.Reeling;
            if (s == State.Loose) { _untouched = 0f; _inCurrent = 0f; _floatingLoose = false; _dropPoint = transform.position; }
            if (s == State.Held) { _heldVel = Vector3.zero; _lastHeldPos = transform.position; }
            if (rope != null) rope.enabled = s == State.Flying || s == State.Floating || s == State.Reeling || s == State.Caught;
            // while the driver holds it, it cannot be grabbed (the player aims at him to pull); only touched on entering
            // or leaving his hands, so the desktop carry (colliders off while held) is not disturbed
            if (InDriversHands(s) != InDriversHands(prev))
                foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = !InDriversHands(s);
        }

        /// <summary>The driver is on the pavement: the rope is let go, he keeps the lifebuoy at his chest while he walks.</summary>
        public void OnRescued()
        {
            SetState(State.Carried);
            if ((driver != null && ObjectiveGuide.Override == driver.transform) || (throwSpot != null && ObjectiveGuide.Override == throwSpot))
                ObjectiveGuide.Override = null;
        }

        /// <summary>He sits down: the lifebuoy is put down flat on the ground beside him.</summary>
        public void PutDown(Vector3 position)
        {
            transform.SetParent(null, true);
            // Stage 10i: put down in the water it floats there (and rises with the flood); on dry ground it lies flat
            _putDownFloor = position.y;
            position.y = Mathf.Max(position.y, WaterY + 0.06f);
            transform.SetPositionAndRotation(position, Quaternion.identity);       // the ring's axis is its local up: lying flat
            if (Body != null) { SetVelocity(Body, Vector3.zero); Body.isKinematic = true; }
            SetState(State.Done);
        }

        float _putDownFloor = float.NaN;

        float WaterY => water != null ? water.position.y : transform.position.y;

        /// <summary>Where the thrower holds the rope: just below and in front of the head.</summary>
        static Vector3 HandPoint()
        {
            var h = PlayerReference.Head;
            if (h == null) return Vector3.zero;
            Vector3 f = h.forward; f.y = 0f; f.Normalize();
            return h.position + Vector3.down * 0.55f + f * 0.3f + h.right * 0.2f;
        }

        public override void NotifyGrabbed(Transform by)
        {
            base.NotifyGrabbed(by);
            _holder = by;
            if (Current == State.Done) _putDownFloor = float.NaN;                // picked up: it no longer floats where he left it
            if (InDriversHands(Current) || Current == State.Done) return;
            SetState(State.Held);
            UpdateGuide();
        }

        /// <summary>
        /// While the player carries the lifebuoy: the guide points to the throw spot on the pharmacy pavement, and to the
        /// driver once the player stands on that pavement.
        /// </summary>
        void UpdateGuide()
        {
            var mm = MissionManager.Instance;
            if (driver == null || mm == null || mm.State.Phase != MissionPhase.RescueDriver || !driver.CanCatch) return;
            if (Current != State.Held && Current != State.Loose) return;
            bool there = driver.ThrowerOnPharmacySide(PlayerReference.FeetPosition);
            var want = there || throwSpot == null ? driver.transform : throwSpot;
            if (ObjectiveGuide.Override != want) ObjectiveGuide.Override = want;
        }

        public override void NotifyReleased(Transform by)
        {
            base.NotifyReleased(by);
            if (Current != State.Held) return;                               // a desktop throw already set Flying
            // VR: let go while moving fast = thrown, otherwise just dropped. It was kinematic on its hooks (or floating),
            // and the grab may give that back on release: make it a physics body again, and use the hand's own speed
            // (measured while held) when the grab did not pass a throw velocity on.
            if (Body != null && Body.isKinematic)
            {
                Body.isKinematic = false;
                if (PlayerReference.IsVR) SetVelocity(Body, _heldVel);
            }
            float speed = Body != null ? VelocityOf(Body).magnitude : 0f;
            if (PlayerReference.IsVR) speed = Mathf.Max(speed, _heldVel.magnitude);
            if (speed > 2f) { _ropeAnchor = HandPoint(); SetState(State.Flying); }
            else SetState(State.Loose);
        }

        /// <summary>
        /// Dropped: it stays where it fell and can be taken again. On the water it floats there (rising with the flood);
        /// only in the strong current around the car is it carried downstream. Lost (back to the truck): in the strong
        /// current for currentLostSeconds, drifted driftLostDistance from where it fell, fallen under the ground, or not
        /// touched for untouchedReturnSeconds.
        /// </summary>
        void UpdateLoose()
        {
            float dt = Time.deltaTime;
            _untouched += dt;
            Vector3 p = transform.position;
            bool overWater = water != null && (!_haveWaterArea || (p.x >= _waterArea.min.x && p.x <= _waterArea.max.x && p.z >= _waterArea.min.z && p.z <= _waterArea.max.z));
            if (!_floatingLoose && overWater && p.y <= WaterY + 0.05f && p.y > WaterY - underGroundDepth)
            {
                // reached the water surface: it floats, lying flat
                _floatingLoose = true;
                if (Body != null) { SetVelocity(Body, Vector3.zero); Body.isKinematic = true; }
                transform.rotation = Quaternion.identity;
            }
            bool inCurrent = _current != null && _current.Contains(p);
            if (_floatingLoose)
            {
                float x = p.x - (inCurrent ? 0.9f * dt : 0f);                       // the current runs west, downstream
                transform.position = new Vector3(x, WaterY + 0.06f, p.z);
            }
            _inCurrent = inCurrent ? _inCurrent + dt : 0f;

            Vector3 drift = transform.position - _dropPoint; drift.y = 0f;
            string why = null;
            if (!_floatingLoose && p.y < WaterY - underGroundDepth) why = "fell under the ground";
            else if (_inCurrent > currentLostSeconds) why = "was taken by the strong current";
            else if (drift.magnitude > driftLostDistance) why = "drifted away";
            else if (_untouched > untouchedReturnSeconds) why = "was left for " + Mathf.RoundToInt(untouchedReturnSeconds) + " seconds";
            if (why != null) ReturnToTruck(why);
        }

        /// <summary>Desktop throw: a ballistic arc that lands on the target point (distance limited).</summary>
        public void ThrowTowards(Vector3 target)
        {
            Vector3 p = transform.position;
            Vector3 flat = target - p; flat.y = 0f;
            if (flat.magnitude > maxThrowDistance) target = p + flat.normalized * maxThrowDistance + Vector3.up * (target.y - p.y);
            float t = Mathf.Clamp(flat.magnitude / 9f, 0.45f, 1.3f);
            Vector3 g = Physics.gravity;
            Vector3 v = (target - p) / t - 0.5f * g * t;
            transform.SetParent(null, true);
            if (Body != null) { Body.isKinematic = false; SetVelocity(Body, v); Body.angularVelocity = new Vector3(0f, 4f, 0f); }
            _ropeAnchor = HandPoint();
            SetState(State.Flying);
            Audio.AudioManager.Play(Audio.AudioCue.UiClick, p, 0.6f);
        }

        void Update()
        {
            _stateTime += Time.deltaTime;
            // Task 4 step 2 on the HUD as soon as the lifebuoy is off its hooks (also if it was taken before the task began)
            var m = MissionManager.Instance;
            if (m != null && !m.LifebuoyTaken && m.State.Phase == MissionPhase.RescueDriver && Current != State.Stowed && Current != State.Done)
                m.MarkLifebuoyTaken();
            UpdateGuide();
            switch (Current)
            {
                case State.Held:
                {
                    // the hand's speed (VR), for a release that the grab does not turn into a throw
                    float dt = Mathf.Max(Time.deltaTime, 0.0001f);
                    _heldVel = Vector3.Lerp(_heldVel, (transform.position - _lastHeldPos) / dt, 0.5f);
                    _lastHeldPos = transform.position;
                    break;
                }
                case State.Loose:
                    UpdateLoose();
                    break;
                case State.Done:
                    // put down by the driver: floats on the rising water where he left it
                    if (!float.IsNaN(_putDownFloor) && transform.parent == null)
                    {
                        var p = transform.position;
                        float y = Mathf.Max(_putDownFloor, WaterY + 0.06f);
                        if (Mathf.Abs(p.y - y) > 0.002f) transform.position = new Vector3(p.x, y, p.z);
                    }
                    break;
                case State.Flying:
                    if (_stateTime > 0.15f && (transform.position.y <= WaterY + 0.12f || _stateTime > 3f)) Land();
                    break;
                case State.Floating:                                                   // on the rope, waiting
                case State.Reeling:                                                    // on the rope, being pulled in
                    UpdateOnRope();
                    break;
            }
        }

        void OnCollisionEnter(Collision c)
        {
            if (Current == State.Flying && _stateTime > 0.15f) Land();
        }

        void Land()
        {
            var mm = MissionManager.Instance;
            bool inPhase = mm != null && mm.State.Phase == MissionPhase.RescueDriver;
            if (driver != null && driver.CanCatch)
            {
                Vector3 d = driver.CatchPoint - transform.position; d.y = 0f;
                if (d.magnitude <= catchRadius)
                {
                    if (inPhase && !driver.ThrowerOnPharmacySide(PlayerReference.FeetPosition))
                    {
                        // thrown from the shop side: he would be pulled away from the safe building, over the car
                        mm.RaiseFeedback("SANAD: Throw from the pharmacy pavement - he must be pulled to the safe side. Pull the rope back first (" + PullControls + ").", false);
                        Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position);
                    }
                    else if (inPhase)
                    {
                        if (Body != null) { SetVelocity(Body, Vector3.zero); Body.isKinematic = true; }
                        SetState(State.Caught);
                        driver.Catch(this);
                        mm.RaiseFeedback("Good throw! He has the lifebuoy. Now pull him in: hold E / the mouse button (VR: hold the trigger and pull your hand back).", true);
                        Audio.AudioManager.Play(Audio.AudioCue.Success, transform.position);
                        return;
                    }
                    else mm?.RaiseFeedback("SANAD: Not yet. The driver is safe on the roof for now - follow the current task first. Pull the rope back (" + PullControls + ").", false);
                }
                else mm?.RaiseFeedback("Missed - pull the rope back and throw again. (" + PullControls + ")", false);
            }
            else mm?.RaiseFeedback("The lifebuoy is on the rope - pull it back (" + PullControls + ").", false);
            if (Body != null) { SetVelocity(Body, Vector3.zero); Body.isKinematic = true; }
            transform.rotation = Quaternion.identity;
            _needRelease = true;                                                        // a button still held from the throw does not pull yet
            SetState(State.Floating);
        }

        // ---------------------------------------------------------------- on the rope after a miss (Stage 13j)
        bool _needRelease;

        static string PullControls => PlayerReference.IsVR ? "hold the trigger" : "hold the mouse button or E";

        /// <summary>
        /// Tied to the rope where it landed. While the pull is held it comes towards the player over the water and onto
        /// the pavement; let go and it stops there, still tied. Only the strong current moves it (downstream, never
        /// farther than the rope). Lost only when the player walks more than ropeLength away from it.
        /// </summary>
        void UpdateOnRope()
        {
            float dt = Time.deltaTime;
            bool held = PullHeld();
            if (!held) _needRelease = false;
            bool pulling = held && !_needRelease;
            if (pulling && Current != State.Reeling) SetState(State.Reeling);
            else if (!pulling && Current == State.Reeling) SetState(State.Floating);

            Vector3 p = transform.position, feet = PlayerReference.FeetPosition;
            Vector3 to = feet - p; to.y = 0f;
            float dist = to.magnitude;
            if (dist > ropeLength) { ReturnToTruck("slipped out of your hand when you walked too far from it (the rope is " + Mathf.RoundToInt(ropeLength) + " m)"); return; }

            Vector3 next = p;
            if (pulling)
            {
                if (dist <= arriveDistance) { BackInHand(); return; }
                next += to / dist * Mathf.Min(pullSpeed * dt, dist);
            }
            else if (_current != null && _current.Contains(p))
            {
                Vector3 drifted = p + Vector3.left * 0.9f * dt;                        // the current runs west, downstream
                Vector3 d2 = feet - drifted; d2.y = 0f;
                if (d2.magnitude < ropeLength - 0.5f) next = drifted;                  // the rope holds it
            }
            float y = SurfaceY(next) + 0.06f;
            next.y = Mathf.MoveTowards(p.y, y, 2f * dt);
            if (next.y < y - 0.3f) next.y = y;                                         // never sinks into a step
            transform.SetPositionAndRotation(next, Quaternion.identity);
        }

        /// <summary>Pulled all the way in: desktop - straight into the hand; VR - it stops in front of the player to grab.</summary>
        void BackInHand()
        {
            var mm = MissionManager.Instance;
            if (!PlayerReference.IsVR && PlayerReference.Root != null)
            {
                var rig = PlayerReference.Root.GetComponentInChildren<Player.DesktopRig>();
                if (rig != null && rig.TakeIntoHand(this)) { mm?.RaiseFeedback("The lifebuoy is back in your hand. Throw again.", true); return; }
            }
            Vector3 f = PlayerReference.Head != null ? PlayerReference.Head.forward : Vector3.forward; f.y = 0f; f.Normalize();
            transform.SetPositionAndRotation(HandPoint() + f * 0.25f, Quaternion.identity);
            if (Body != null) { SetVelocity(Body, Vector3.zero); Body.isKinematic = true; }    // hangs there, ready to grab
            SetState(State.Loose);
            mm?.RaiseFeedback(PlayerReference.IsVR ? "The lifebuoy is back in front of you. Grab it and throw again."
                                                   : "The lifebuoy is back in front of you. Pick it up and throw again.", true);
        }

        /// <summary>The highest of the water surface and the ground (or car, kerb...) right under a point.</summary>
        float SurfaceY(Vector3 at)
        {
            float best = WaterY;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.collider is CharacterController) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return best;
        }

        /// <summary>Desktop: the left mouse button or E held (E is a letter while typing). VR: a trigger held.</summary>
        static bool PullHeld()
        {
            if (PlayerReference.IsVR)
            {
                foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand })
                {
                    var dev = InputDevices.GetDeviceAtXRNode(node);
                    if (dev.isValid && dev.TryGetFeatureValue(CommonUsages.trigger, out float v) && v > 0.5f) return true;
                }
                return false;
            }
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var m = UnityEngine.InputSystem.Mouse.current; var k = UnityEngine.InputSystem.Keyboard.current;
            return (m != null && m.leftButton.isPressed) || (k != null && k.eKey.isPressed && !Player.DesktopTextInput.Active);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(0) || (Input.GetKey(KeyCode.E) && !Player.DesktopTextInput.Active);
#else
            return false;
#endif
        }

        /// <summary>Called by the driver once he reaches the pavement: the lifebuoy is dropped there.</summary>
        public void Release()
        {
            transform.SetParent(null, true);
            if (Body != null) { Body.isKinematic = false; SetVelocity(Body, Vector3.zero); }
            SetState(State.Done);
            if ((driver != null && ObjectiveGuide.Override == driver.transform) || (throwSpot != null && ObjectiveGuide.Override == throwSpot))
                ObjectiveGuide.Override = null;
        }

        void LateUpdate()
        {
            if (rope == null || !rope.enabled) return;
            Vector3 a = Current == State.Caught || Current == State.Reeling || Current == State.Floating ? HandPoint() : _ropeAnchor;
            Vector3 b = transform.position;
            const int n = 10;
            if (rope.positionCount != n) rope.positionCount = n;
            float sag = Mathf.Clamp(Vector3.Distance(a, b) * 0.06f, 0.05f, 0.6f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                rope.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t));
            }
        }

        static Vector3 VelocityOf(Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        static void SetVelocity(Rigidbody rb, Vector3 v)
        {
            if (rb.isKinematic) return;
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }
    }
}
