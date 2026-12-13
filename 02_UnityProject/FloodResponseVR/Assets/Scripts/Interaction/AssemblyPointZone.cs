using System.Collections;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 7 (the end). After the sandbags the volunteer goes back to the driver, who sits holding the lifebuoy on the
    /// pharmacy pavement. When the volunteer reaches him (within driverNear metres, or inside the entrance zone), he gets
    /// up, the view fades to black ("Going up to the terrace..."), the volunteer and the driver are placed on the terrace
    /// (Terrace Spot markers, facing the flooded street), the response completes and the view fades back in. Abu Fahad
    /// stays with the ambulance crew (abuFahad is left empty in the market street). There is no stair down: RESTART (on
    /// the results in front of the player) puts the volunteer back at the start spot, from the terrace or anywhere else.
    /// </summary>
    public class AssemblyPointZone : MonoBehaviour
    {
        public Vector3 halfExtents = new Vector3(3.5f, 2f, 3.5f);

        [Header("Task 7 (market street)")]
        public Transform playerSpot;
        public Transform driverSpot;
        public Transform abuFahadSpot;
        public DriverNPC driver;
        public AbuFahadNPC abuFahad;
        public UI.ScreenFade fade;
        public string fadeText = "Going up to the terrace...";
        [Tooltip("Abu Fahad counts as 'here' inside the zone or this close to the volunteer (only when abuFahad is set).")]
        public float abuFahadNear = 3f;
        [Tooltip("Task 7: the move up starts when the volunteer is this close to the waiting driver.")]
        public float driverNear = 2.5f;

        [Header("RESTART (Stage 13)")]
        [Tooltip("The start point in front of the table (the spawn; forward = facing the table). RESTART puts the player here from anywhere.")]
        public Transform startSpot;

        bool _running, _onTerrace, _haveStart;
        Vector3 _startPos; Quaternion _startRot;
        float _waitMsgTimer;

        void Start()
        {
            var mm = MissionManager.Instance;
            if (mm == null) return;
            mm.PhaseChanged += p =>
            {
                // remember where the volunteer pressed START (used only if the scene has no start spot)
                if (p == MissionPhase.Assess && PlayerReference.Root != null)
                { _startPos = PlayerReference.Root.position; _startRot = PlayerReference.Root.rotation; _haveStart = true; }
            };
            mm.MissionRestarted += () =>
            {
                StopAllCoroutines();
                // Stage 13 (Reem): RESTART takes the player back to the start point from wherever they are
                if (PlayerReference.Root != null)
                {
                    if (startSpot != null) PlacePlayer(startSpot);
                    else if (_haveStart) SetRootPose(PlayerReference.Root, _startPos, _startRot);
                }
                if (fade != null && !UI.ResultsScreen.Restarting) fade.Clear();     // RESTART fades back in by itself
                _running = false; _onTerrace = false; _waitMsgTimer = 0f;
            };
        }

        void Update()
        {
            var mm = MissionManager.Instance;
            if (mm == null || mm.State.Phase != MissionPhase.MoveUp || _running) return;
            if (_waitMsgTimer > 0f) _waitMsgTimer -= Time.deltaTime;
            bool atDriver = driver != null && driver.IsWaitingForPlayer && Flat(driver.transform.position - PlayerReference.FeetPosition) <= driverNear;
            if (!atDriver && !Inside(PlayerReference.FeetPosition)) return;

            // the old family scene (FloodResponse.unity) still uses the family followers
            var fam = Residents.FamilyNPC.Instance;
            if (fam != null)
            {
                if (fam.IsFollowing && !Inside(fam.transform.position)) return;
                fam.MarkSafe();
                Audio.AudioManager.Play(Audio.AudioCue.MissionComplete, transform.position);
                mm.CompleteObjective(ObjectiveId.ReachSafeFloor);
                return;
            }

            if (abuFahad != null && !Inside(abuFahad.transform.position) &&
                Flat(abuFahad.transform.position - PlayerReference.FeetPosition) > abuFahadNear)
            {
                if (_waitMsgTimer <= 0f) { mm.RaiseFeedback("SANAD: Wait for Abu Fahad - he is coming.", false); _waitMsgTimer = 8f; }
                return;
            }
            StartCoroutine(MoveUp(mm));
        }

        IEnumerator MoveUp(MissionManager mm)
        {
            _running = true;
            if (driver != null) driver.StandUp("Is it time? Let's go up together.");
            if (abuFahad != null) abuFahad.Arrive("Up we go, my son.");
            yield return new WaitForSeconds(1.2f);

            if (fade != null) yield return fade.FadeTo(1f, 0.8f, fadeText);
            if (mm.State.Phase != MissionPhase.MoveUp)                              // the time ran out meanwhile
            {
                if (fade != null) yield return fade.FadeTo(0f, 0.6f);
                _running = false; yield break;
            }

            // in the dark: everyone onto the terrace, looking down at the flooded street
            if (playerSpot != null) PlacePlayer(playerSpot);
            if (driver != null) driver.PlaceAt(driverSpot, "We're safe up here. Thank you for coming back for me.");
            if (abuFahad != null) abuFahad.PlaceAt(abuFahadSpot, "From here, my shop is in God's hands. Thank you, my son.");
            _onTerrace = playerSpot != null;
            yield return new WaitForSeconds(1.6f);

            Audio.AudioManager.Play(Audio.AudioCue.MissionComplete, playerSpot != null ? playerSpot.position : transform.position);
            mm.CompleteObjective(ObjectiveId.ReachSafeFloor);                         // the results appear in front of the volunteer
            if (fade != null) { fade.SetText(""); yield return fade.FadeTo(0f, 0.9f); }
        }

        /// <summary>Moves the rig so the head is over the spot and looks along the spot's forward (desktop and XR).</summary>
        static void PlacePlayer(Transform spot)
        {
            var root = PlayerReference.Root; var head = PlayerReference.Head;
            if (root == null) return;
            var cc = root.GetComponent<CharacterController>();
            bool ccOn = cc != null && cc.enabled;
            if (ccOn) cc.enabled = false;

            Vector3 pivot = head != null ? head.position : root.position;
            Vector3 look = head != null ? head.forward : root.forward; look.y = 0f;
            Vector3 want = spot.forward; want.y = 0f;
            if (look.sqrMagnitude > 0.001f && want.sqrMagnitude > 0.001f)
                root.RotateAround(pivot, Vector3.up, Vector3.SignedAngle(look, want, Vector3.up));
            Vector3 h = head != null ? head.position : root.position;
            root.position += new Vector3(spot.position.x - h.x, 0f, spot.position.z - h.z);
            root.position = new Vector3(root.position.x, spot.position.y + (PlayerReference.IsVR ? 0f : 0.05f), root.position.z);

            if (ccOn) cc.enabled = true;
            Physics.SyncTransforms();
        }

        static void SetRootPose(Transform root, Vector3 pos, Quaternion rot)
        {
            var cc = root.GetComponent<CharacterController>();
            bool ccOn = cc != null && cc.enabled;
            if (ccOn) cc.enabled = false;
            root.SetPositionAndRotation(pos, rot);
            if (ccOn) cc.enabled = true;
            Physics.SyncTransforms();
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        bool Inside(Vector3 p)
        {
            Vector3 d = p - transform.position;
            return Mathf.Abs(d.x) <= halfExtents.x && Mathf.Abs(d.z) <= halfExtents.z;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0f, 1f, 0.4f, 0.3f);
            Gizmos.DrawCube(transform.position, halfExtents * 2f);
        }
    }
}
