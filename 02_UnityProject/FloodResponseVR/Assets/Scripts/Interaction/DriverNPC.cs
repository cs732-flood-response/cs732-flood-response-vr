using FloodResponse.Core;
using UnityEngine;
using UnityEngine.XR;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 6. The driver trapped on the roof of the stalled car in the deep, fast water (above knee height). He calls for
    /// help until he catches the lifebuoy; then he drops off the roof into the water with a big splash, holding the ring,
    /// and the player pulls him in along the rope (desktop: hold E or the left mouse button while facing him; VR: hold a
    /// trigger and draw the hand back towards the body). He moves only while being pulled. On the pharmacy pavement (the
    /// safe point) the rope comes off and disappears and the rescue task completes; he takes a few steps to a crate
    /// against the pharmacy wall and sits there, waiting. Stage 11c: he is pulled all the way to the pharmacy pavement in
    /// front of the player (not released in the street any more); there he stops, takes the ring off and puts it down,
    /// then walks to the crate, which is fitted under his hips when he sits. He never follows the player. Task 8: the player
    /// comes back to him and they go up to the terrace together (AssemblyPointZone).
    /// </summary>
    public class DriverNPC : MonoBehaviour
    {
        public enum State { OnRoof, Dropping, Holding, Pulled, Walking, Sitting, Standing, OnTerrace }

        [Tooltip("Spray played where he lands in the water when he drops off the roof.")]
        public ParticleSystem dropSplash;

        public Animator animator;
        public UI.WorldTextPanel speech;
        public Transform chest;                       // where he holds the lifebuoy
        [Tooltip("Default pull path (roof, off the pharmacy side into the deep water, to the kerb, onto the pavement). In play the path is made when he catches the lifebuoy, ending in front of the thrower.")]
        public Vector3[] pullPath = new Vector3[0];
        [Tooltip("Walk to the seat at the pharmacy (in play it starts from where he lands).")]
        public Vector3[] walkPath = new Vector3[0];
        [Header("Pharmacy side of the car")]
        [Tooltip("Stage 11: +1 = the pharmacy is on the north side of the street, -1 = south.")]
        public int pharmacySide = 1;
        public float carNorthZ;                       // the car's side facing the pharmacy (z)
        public float kerbZ;                           // where the pharmacy pavement starts
        public float roadY;                           // street surface beside the car
        [Tooltip("Stage 11: the floor where he lands beside the car (the car stands in a sunk spot: deep water with a flat surface). NaN = the road.")]
        public float dropFloorY = float.NaN;
        public Transform seat;                        // where he sits (forward = facing)
        public float desktopPullSpeed = 0.9f;         // metres per second while E / mouse is held
        public float pullRange = 16f;                 // the player must be this close (the rope length)
        [Tooltip("Stage 10i (no longer used for the rescue since Stage 11c: he is pulled to the pavement): water shallower than this (m) counts as shallow.")]
        public float shallowDepth = 0.3f;

        public State Current { get; private set; } = State.OnRoof;
        public bool CanCatch => Current == State.OnRoof;
        /// <summary>He is pulled to the pharmacy pavement only: the thrower has to stand on that side of the street.</summary>
        public bool ThrowerOnPharmacySide(Vector3 feet) => kerbZ == 0f || (pharmacySide < 0 ? feet.z < kerbZ + 1f : feet.z > kerbZ - 1f);
        public Vector3 CatchPoint => chest != null ? chest.position : transform.position + Vector3.up * 1.2f;

        Lifebuoy _buoy;
        float _along, _pathLength, _walkAlong, _talkTimer;
        Vector3 _spawnPos; Quaternion _spawnRot;
        Vector3 _lastHandL, _lastHandR; bool _haveHands;
        Vector3[] _pull, _walk;                       // the paths chosen when he catches the lifebuoy
        static readonly int WalkingHash = Animator.StringToHash("Walking");
        static readonly int SittingHash = Animator.StringToHash("Sitting");

        void Awake()
        {
            _spawnPos = transform.position; _spawnRot = transform.rotation;
            _pull = pullPath; _walk = walkPath;
            _pathLength = PathLength(_pull);
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += ResetDriver;
        }

        void Start() { Say("HELP! The water is too strong!"); }

        void ResetDriver()
        {
            StopAllCoroutines();
            Current = State.OnRoof; _buoy = null; _along = 0f; _walkAlong = 0f; _landAlong = 0f; _takeOff = 0f; _fitIn = 0f;
            RestoreCrate();
            HandsOnBuoy(null);
            _pull = pullPath; _walk = walkPath; _pathLength = PathLength(_pull);
            transform.SetPositionAndRotation(_spawnPos, _spawnRot);
            SetAnim(false, false);
            Say("HELP! The water is too strong!");
        }

        public void Catch(Lifebuoy buoy)
        {
            if (Current != State.OnRoof) return;
            _buoy = buoy;
            buoy.transform.SetParent(chest != null ? chest : transform, true);
            buoy.transform.localPosition = Vector3.zero;
            HandsOnBuoy(buoy);                                                     // Stage 12a-2: arms over the ring, hands on top
            // he slides off the pharmacy side of the car, facing the thrower, and is pulled across the fast water to land
            // about 1 m in front of him on the pavement
            _pull = PullPathToThrower(PlayerReference.FeetPosition);
            _pathLength = PathLength(_pull);
            Vector3 toPlayer = PlayerReference.FeetPosition - transform.position; toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(toPlayer);
            Current = State.Dropping;
            Say("I've got it!");
            StartCoroutine(DropIntoWater());
        }

        /// <summary>
        /// Holding the ring he steps off the roof and drops into the deep water beside the car (a short fall), with a big
        /// splash where he lands; then he waits there, holding the lifebuoy, to be pulled in.
        /// </summary>
        System.Collections.IEnumerator DropIntoWater()
        {
            yield return new WaitForSeconds(0.45f);
            Vector3 from = transform.position;
            Vector3 to = _pull != null && _pull.Length > 1 ? _pull[1] : from + Vector3.down * 1.2f;
            const float fall = 0.55f;
            for (float t = 0f; t < fall; t += Time.deltaTime)
            {
                float u = t / fall;
                Vector3 p = Vector3.Lerp(from, to, u);
                p.y = Mathf.Lerp(from.y, to.y, u * u) + Mathf.Sin(u * Mathf.PI) * 0.25f;   // a little hop, then down fast
                transform.position = p;
                yield return null;
            }
            transform.position = to;
            _along = _pull != null && _pull.Length > 1 ? Vector3.Distance(_pull[0], _pull[1]) : 0f;   // the pull starts from here
            _landAlong = _along;
            Splash(to);
            Current = State.Holding;
            Say("Pull me in! Pull!");
            _talkTimer = 4f;
        }

        void Splash(Vector3 at)
        {
            float wy = at.y;
            var w = Object.FindObjectOfType<Audio.WeatherController>();
            if (w != null && w.waterPlane != null) wy = w.waterPlane.position.y;
            if (dropSplash != null)
            {
                dropSplash.transform.position = new Vector3(at.x, wy + 0.05f, at.z);
                dropSplash.Play(true);
            }
            if (_splashClip == null) _splashClip = MakeSplashClip();
            Audio.AudioManager.PlayClipAt(_splashClip, new Vector3(at.x, wy, at.z), 1f, 3f, 35f);    // Stage 10h: a set range
        }

        static AudioClip _splashClip;

        /// <summary>A generated splash: a burst of noise, bright at first and falling off quickly, with a low thump.</summary>
        static AudioClip MakeSplashClip()
        {
            const int rate = 22050; int n = (int)(rate * 1.1f);
            var data = new float[n]; var rnd = new System.Random(5); float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * Mathf.Lerp(0.9f, 0.15f, Mathf.Clamp01(t / 0.6f));   // the hiss gets darker as it fades
                float env = Mathf.Exp(-t * 4.2f) * Mathf.Clamp01(t / 0.01f);
                float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 14f);
                data[i] = Mathf.Clamp(lp * env * 0.9f + thump * 0.6f, -1f, 1f);
            }
            var clip = AudioClip.Create("Driver splash", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Roof -> off the pharmacy side into the deep water -> across to the kerb in front of the thrower -> 1 m in front of him.</summary>
        Vector3[] PullPathToThrower(Vector3 feet)
        {
            if (kerbZ == 0f || pullPath == null || pullPath.Length < 2) return pullPath;
            float s = pharmacySide < 0 ? -1f : 1f;                                   // Stage 11: the pharmacy can be on either side
            Vector3 roof = _spawnPos;
            float x = Mathf.Clamp(feet.x, roof.x - 4f, roof.x + 4f);               // not further along the street than the rope allows
            float floor = float.IsNaN(dropFloorY) ? roadY : dropFloorY;              // Stage 11: the car stands in a sunk spot
            Vector3 off = new Vector3(roof.x + (x - roof.x) * 0.2f, floor, carNorthZ + s * 0.6f);
            Vector3 kerb = new Vector3(x, roadY, kerbZ - s * 0.4f);
            Vector3 toCar = new Vector3(roof.x - feet.x, 0f, roof.z - feet.z);
            Vector3 land = feet + (toCar.sqrMagnitude > 0.01f ? toCar.normalized : new Vector3(0f, 0f, -s)) * 1.0f;
            land.z = s > 0f ? Mathf.Max(land.z, kerbZ + 0.6f) : Mathf.Min(land.z, kerbZ - 0.6f);
            land.y = feet.y;
            return new[] { roof, off, kerb, land };
        }

        void Update()
        {
            FaceSpeechToPlayer();
            if (_talkTimer > 0f) _talkTimer -= Time.deltaTime;
            switch (Current)
            {
                case State.OnRoof:
                    if (_talkTimer <= 0f) { Say(Random.value < 0.5f ? "HELP! The water is too strong!" : "Please, help me!"); _talkTimer = 6f; }
                    break;
                case State.Holding:
                case State.Pulled:
                    UpdatePull();
                    break;
                case State.Walking:
                    UpdateWalk();
                    break;
                case State.Sitting:
                    if (_fitIn > 0f) { _fitIn -= Time.deltaTime; if (_fitIn <= 0f) FitCrateToPose(); }   // (no crate since Stage 12a)
                    break;
            }
        }

        [Tooltip("Stage 11c: the upside-down crate he sits on (set by the scene builder); fitted under his hips when he sits.")]
        public Transform seatCrate;
        float _fitIn;

        // Stage 12c (playtest): no arm-holding pose any more - at the pharmacy wall he stands in his normal idle pose
        DriverHoldArmIK _holdArm; bool _holdSearched;
        DriverHoldArmIK HandsIK()
        {
            if (!_holdSearched) { _holdSearched = true; _holdArm = GetComponentInChildren<DriverHoldArmIK>(true); }
            return _holdArm;
        }
        /// <summary>Stage 12a-2: his hands rest on top of the lifebuoy while he wears it (null = not wearing it).</summary>
        void HandsOnBuoy(Lifebuoy b)
        {
            var ik = HandsIK();
            if (ik != null) ik.buoy = b != null ? b.transform : null;
        }
        bool _crateSaved; Vector3 _cratePos0, _crateScale0;

        /// <summary>The crate back as built (the review shots use this after posing him).</summary>
        public void RestoreCrate()
        {
            if (seatCrate != null && _crateSaved) { seatCrate.position = _cratePos0; seatCrate.localScale = _crateScale0; }
            _crateSaved = false;
        }

        /// <summary>
        /// Stage 11c (playtest: he knelt on top of the crate): once the sit animation has settled, the crate is moved under
        /// his hips (a little towards his knees) and its height set so its top is just under them; his feet stay on the
        /// ground where the animation puts them. Works from his real pose, whatever the clip does. Called by the review
        /// shots too (on a sampled pose). Moves the crate at most 0.6 m and scales its height 0.6..1.6 times.
        /// </summary>
        public void FitCrateToPose()
        {
            if (seatCrate == null || animator == null || !animator.isHuman) return;
            // always from the crate as built (a second sit, a restart)
            if (!_crateSaved) { _cratePos0 = seatCrate.position; _crateScale0 = seatCrate.localScale; _crateSaved = true; }
            else { seatCrate.position = _cratePos0; seatCrate.localScale = _crateScale0; }
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var kl = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg); var kr = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (hips == null) return;
            var rs = seatCrate.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float ground = b.min.y, height = Mathf.Max(0.05f, b.size.y);
            // the seat: under the hips, 8 cm towards the knees; its top 11 cm under the hip joint (the buttocks)
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            Vector3 target = hips.position + fwd * 0.08f;
            if (kl != null && kr != null)
            {
                Vector3 knees = (kl.position + kr.position) / 2f;
                target = Vector3.Lerp(hips.position, knees, 0.25f);                   // under the hips and the back of the thighs
            }
            float wantTop = hips.position.y - 0.11f;
            float scale = Mathf.Clamp((wantTop - ground) / height, 0.6f, 1.6f);
            var ls = seatCrate.localScale; seatCrate.localScale = new Vector3(ls.x, ls.y * scale, ls.z);
            // back on the ground after the height change, then under the hips (horizontally only)
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector3 move = new Vector3(target.x - b.center.x, ground - b.min.y, target.z - b.center.z);
            Vector3 flat = new Vector3(move.x, 0f, move.z);
            if (flat.magnitude > 0.6f) { flat = flat.normalized * 0.6f; move.x = flat.x; move.z = flat.z; }
            seatCrate.position += move;
        }

        void UpdatePull()
        {
            float step = PullInput();
            bool moving = step > 0.0001f;
            if (moving)
            {
                if (Current == State.Holding) Current = State.Pulled;
                _along = Mathf.Min(_pathLength, _along + step);
                transform.position = PointAt(_pull, _along, out _);
                // he faces the player (who holds the rope) while being pulled
                Vector3 toPlayer = PlayerReference.FeetPosition - transform.position; toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), 4f * Time.deltaTime);
            }
            SetAnim(moving, false);                                                // wading through the water towards the player
            // Stage 11c (playtest: the lifebuoy ended in the middle of the street): he is pulled all the way across to the
            // pharmacy pavement in front of the player; only there the rope comes off and he takes the ring off
            if (_along >= _pathLength - 0.01f) Rescued();
        }

        /// <summary>Water around him: the flood surface (plus the fast water's height near the car) minus his feet.</summary>
        public float WaterDepthHere()
        {
            var w = _weather != null ? _weather : (_weather = Object.FindObjectOfType<Audio.WeatherController>());
            if (w == null || w.waterPlane == null) return 0f;
            float surface = w.waterPlane.position.y;
            var cur = StrongCurrentSurface.Instance;
            if (cur != null) surface += cur.HeightAt(transform.position);
            return Mathf.Max(0f, surface - transform.position.y);
        }

        bool InShallowWater()
        {
            if (_zone == null) _zone = Object.FindObjectOfType<CurrentDangerZone>();
            if (_zone != null && _zone.Contains(transform.position)) return false;
            // Stage 11: the whole street is flooded (deeper than shallowDepth later on): "shallow" = out of the sunk deep
            // spot at the car, i.e. no deeper than the ordinary street water there
            float limit = shallowDepth;
            var w = _weather != null ? _weather : (_weather = Object.FindObjectOfType<Audio.WeatherController>());
            if (w != null && w.waterPlane != null && roadY != 0f) limit = Mathf.Max(limit, w.waterPlane.position.y - roadY + 0.08f);
            return WaterDepthHere() < limit;
        }

        Audio.WeatherController _weather;
        CurrentDangerZone _zone;
        float _landAlong, _takeOff;

        /// <summary>Metres to pull this frame: desktop hold E / mouse while near and facing him; VR trigger + hand drawn back.</summary>
        float PullInput()
        {
            var head = PlayerReference.Head;
            if (head == null) return 0f;
            Vector3 toMe = transform.position - head.position; toMe.y = 0f;
            if (toMe.magnitude > pullRange) return 0f;
            if (!PlayerReference.IsVR)
            {
                Vector3 f = head.forward; f.y = 0f;
                if (Vector3.Angle(f, toMe) > 50f) return 0f;                       // look at him while pulling
                return DesktopPullHeld() ? desktopPullSpeed * Time.deltaTime : 0f;
            }
            float best = 0f;
            best = Mathf.Max(best, HandPull(XRNode.LeftHand, ref _lastHandL, toMe));
            best = Mathf.Max(best, HandPull(XRNode.RightHand, ref _lastHandR, toMe));
            _haveHands = true;
            return best * 1.5f;                                                     // a hand-over-hand pull moves him a bit more than the hand
        }

        float HandPull(XRNode node, ref Vector3 last, Vector3 toDriver)
        {
            var dev = InputDevices.GetDeviceAtXRNode(node);
            if (!dev.isValid || !dev.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 local)) return 0f;
            Vector3 world = PlayerReference.Root != null ? PlayerReference.Root.TransformPoint(local) : local;
            bool trigger = dev.TryGetFeatureValue(CommonUsages.triggerButton, out bool t) && t;
            Vector3 delta = _haveHands ? world - last : Vector3.zero;
            last = world;
            if (!trigger) return 0f;
            float back = -Vector3.Dot(delta, toDriver.normalized);                // hand moving away from the driver
            return Mathf.Clamp(back, 0f, 0.15f);
        }

        /// <summary>
        /// While he holds or carries the lifebuoy it sits around his body: centred on his spine bone (which follows the
        /// walking animation), lying flat, turned with him. Done after the animation, every frame, so it never drifts
        /// through him when he walks or turns.
        /// </summary>
        void LateUpdate()
        {
            if (_buoy == null) return;
            Vector3 c = RingCentre();
            _buoy.transform.SetPositionAndRotation(c, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }

        Transform _spine; bool _spineSearched;
        Transform _armL, _armR; bool _armsSearched;
        Vector3 RingCentre()
        {
            if (!_spineSearched)
            {
                _spineSearched = true;
                if (animator != null && animator.isHuman) _spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (_spine == null)
                    foreach (var t in GetComponentsInChildren<Transform>(true))
                        if (t.name.EndsWith(" Spine") || t.name == "Spine") { _spine = t; break; }   // Rocketbox: "Bip01 Spine"
            }
            if (_spine == null) return transform.position + Vector3.up * 1.2f;
            Vector3 s = _spine.position;
            // Stage 12a-2: under his armpits (as a lifebuoy is worn), his arms over it: 16 cm under his shoulder joints
            if (!_armsSearched && animator != null && animator.isHuman)
            {
                _armsSearched = true;
                _armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); _armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }
            if (_armL != null && _armR != null)
            {
                float y = (_armL.position.y + _armR.position.y) / 2f - 0.16f;
                return new Vector3(s.x, Mathf.Max(y, transform.position.y + 0.85f), s.z);
            }
            // waist height, but never lower than 0.85 m above his feet (the ring must not slide down to his legs)
            return new Vector3(s.x, Mathf.Max(s.y, transform.position.y + 0.85f), s.z);
        }

        void Rescued()
        {
            Current = State.Walking; _walkAlong = 0f;
            // walk from where he is (Stage 10i: possibly still in the shallow street water) to his seat; still in the
            // street, he first walks straight across to the pharmacy kerb (never along the street towards the car)
            var pts = new System.Collections.Generic.List<Vector3> { transform.position };
            float s = pharmacySide < 0 ? -1f : 1f;
            if (kerbZ != 0f && (transform.position.z - kerbZ) * s < 0.3f)
                pts.Add(new Vector3(transform.position.x, walkPath != null && walkPath.Length > 0 ? walkPath[0].y : transform.position.y, kerbZ + s * 0.8f));
            if (walkPath != null) pts.AddRange(walkPath);
            _walk = pts.ToArray();
            if (_buoy != null) _buoy.OnRescued();                              // the rope comes off and disappears
            _takeOff = _buoy != null ? 1.2f : 0f;                              // Stage 10i: he stops and takes the ring off here
            Say("Thank you... thank you. I'll wait here for you.");
            _talkTimer = 6f;
            var mm = MissionManager.Instance;
            if (mm != null && mm.State.Phase == MissionPhase.RescueDriver)
            {
                Audio.AudioManager.Play(Audio.AudioCue.Success, transform.position);
                mm.CompleteObjective(ObjectiveId.RescueDriver);
            }
        }

        void UpdateWalk()
        {
            if (_takeOff > 0f)
            {
                SetAnim(false, false);
                _takeOff -= Time.deltaTime;
                if (_takeOff <= 0f) PutBuoyDownHere();
                return;
            }
            float len = PathLength(_walk);
            if (len <= 0.01f) { Sit(); return; }
            _walkAlong = Mathf.Min(len, _walkAlong + 1.1f * Time.deltaTime);
            transform.position = PointAt(_walk, _walkAlong, out Vector3 dir);
            dir.y = 0f; if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 6f * Time.deltaTime);
            SetAnim(true, false);
            if (_walkAlong >= len - 0.01f) Sit();
        }

        void Sit()
        {
            Current = State.Sitting;                                               // (the name stays: waiting at his spot)
            if (seat != null) transform.SetPositionAndRotation(seat.position, seat.rotation);
            // Stage 12a (playtest): no sitting - he stands with his back to the pharmacy wall (12c: in his idle pose)
            SetAnim(false, false);
            _fitIn = seatCrate != null ? 0.9f : 0f;
            // Stage 10g: as soon as he sits he takes the lifebuoy off and puts it on the ground beside him (his hands went
            // through it while sitting)
            PutBuoyDown();
            if (_talkTimer <= 0f) Say("");
        }

        /// <summary>Stage 10i: takes the ring off where he stands (out of the deep water) and puts it down beside him; on
        /// water it floats there.</summary>
        void PutBuoyDownHere()
        {
            if (_buoy == null) return;
            Vector3 side = transform.right; side.y = 0f; side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.right;
            var b = _buoy; _buoy = null;                                           // LateUpdate no longer keeps it round his body
            HandsOnBuoy(null);
            b.PutDown(transform.position + side * 0.7f + Vector3.up * 0.07f);
        }

        /// <summary>Puts the lifebuoy flat on the ground beside his seat, on the side away from the pharmacy door.</summary>
        void PutBuoyDown()
        {
            if (_buoy == null) return;
            Transform at = seat != null ? seat : transform;
            Vector3 side = -at.right; side.y = 0f; side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.right;
            Vector3 p = at.position + side * 0.75f + at.forward * 0.2f + Vector3.up * 0.07f;   // Stage 12a: clear of the wall behind him
            var b = _buoy; _buoy = null;                                           // LateUpdate no longer keeps it round his body
            HandsOnBuoy(null);
            b.PutDown(p);
        }

        /// <summary>Task 8: the player is back with him. Stands up (the ring stays on the ground) for the way up.</summary>
        public bool IsWaitingForPlayer => Current == State.Sitting || Current == State.Walking;

        /// <summary>Task 7: everyone is at the entrance - he gets up from his crate, a step forward, turned to the player.</summary>
        public void StandUp(string line)
        {
            if (Current != State.Sitting && Current != State.Walking) return;
            if (Current == State.Walking) Sit();                                    // still on his way: finish at the seat first
            Current = State.Standing;
            SetAnim(false, false);
            if (seat != null) transform.position = seat.position + seat.forward * 0.45f;
            Vector3 toPlayer = PlayerReference.FeetPosition - transform.position; toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(toPlayer);
            Say(line); _talkTimer = 5f;
        }

        /// <summary>Task 7, during the fade: placed on his terrace spot, standing, facing the street.</summary>
        public void PlaceAt(Transform spot, string line)
        {
            if (spot == null) return;
            PutBuoyDown();                                                         // never wears it on the terrace
            Current = State.OnTerrace;
            transform.SetPositionAndRotation(spot.position, spot.rotation);
            SetAnim(false, false);
            Say(line); _talkTimer = 8f;
        }

        void SetAnim(bool walking, bool sitting)
        {
            if (animator == null) return;
            animator.SetBool(WalkingHash, walking);
            foreach (var p in animator.parameters) if (p.nameHash == SittingHash) { animator.SetBool(SittingHash, sitting); break; }
        }

        void Say(string text)
        {
            if (speech == null) return;
            speech.gameObject.SetActive(!string.IsNullOrEmpty(text));
            speech.SetText(text);
        }

        void FaceSpeechToPlayer()
        {
            if (speech == null || PlayerReference.Head == null) return;
            Vector3 look = speech.transform.position - PlayerReference.HeadPosition; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) speech.transform.rotation = Quaternion.LookRotation(look);
        }

        static float PathLength(Vector3[] p)
        {
            float l = 0f; if (p == null) return 0f;
            for (int i = 1; i < p.Length; i++) l += Vector3.Distance(p[i - 1], p[i]);
            return l;
        }

        static Vector3 PointAt(Vector3[] p, float s, out Vector3 dir)
        {
            dir = Vector3.forward;
            if (p == null || p.Length == 0) return Vector3.zero;
            for (int i = 1; i < p.Length; i++)
            {
                float seg = Vector3.Distance(p[i - 1], p[i]);
                dir = p[i] - p[i - 1];
                if (s <= seg || i == p.Length - 1) return Vector3.Lerp(p[i - 1], p[i], seg > 0f ? Mathf.Clamp01(s / seg) : 1f);
                s -= seg;
            }
            return p[p.Length - 1];
        }

        static bool DesktopPullHeld()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var m = UnityEngine.InputSystem.Mouse.current; var k = UnityEngine.InputSystem.Keyboard.current;
            // Stage 13i: while typing, E is a letter (the mouse button still works)
            return (m != null && m.leftButton.isPressed) || (k != null && k.eKey.isPressed && !Player.DesktopTextInput.Active);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(0) || (Input.GetKey(KeyCode.E) && !Player.DesktopTextInput.Active);
#else
            return false;
#endif
        }
    }
}
