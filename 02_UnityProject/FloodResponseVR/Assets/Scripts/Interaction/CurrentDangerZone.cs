using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// The fast water around the stalled car. A player who steps into it is warned by SANAD ("throw, don't go") and gently
    /// pushed back to where they came from (the last safe position). During the rescue task the first time counts as one
    /// mistake (-5 points); there is no time penalty.
    /// Stage 10d: while the player walks Abu Fahad by the hand, stepping in here makes him stop and let go (AbuFahadNPC
    /// records that as its own mistake, once).
    /// </summary>
    public class CurrentDangerZone : MonoBehaviour
    {
        public Vector3 halfExtents = new Vector3(7f, 2f, 3f);

        bool _mistakeRecorded;
        Vector3 _lastSafe;
        bool _haveSafe;
        float _cooldown;
        AbuFahadNPC _abu;

        void Start()
        {
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += () => { _mistakeRecorded = false; };
            _abu = FindObjectOfType<AbuFahadNPC>();
        }

        /// <summary>Is this point in the strong current (e.g. a dropped lifebuoy, Stage 10h)?</summary>
        public bool Contains(Vector3 p) => Inside(p);

        bool Inside(Vector3 p)
        {
            Vector3 d = transform.InverseTransformPoint(p);
            return Mathf.Abs(d.x) <= halfExtents.x && Mathf.Abs(d.z) <= halfExtents.z && Mathf.Abs(d.y) <= halfExtents.y;
        }

        void Update()
        {
            var mm = MissionManager.Instance;
            var root = PlayerReference.Root;
            if (mm == null || root == null || !mm.IsRunning) return;
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
            Vector3 feet = PlayerReference.FeetPosition;
            if (!Inside(feet)) { _lastSafe = feet; _haveSafe = true; return; }
            if (_cooldown > 0f) return;
            _cooldown = 1f;

            if (_abu != null && _abu.IsFollowing) _abu.LetGoStrongWater();                 // he gives the feedback
            else mm.RaiseFeedback("SANAD: Never wade in - fast water knocks you off your feet. Throw, don't go.", false);
            Audio.AudioManager.Play(Audio.AudioCue.Error, feet);
            if (mm.State.Phase == MissionPhase.RescueDriver && !_mistakeRecorded)
            {
                mm.RecordDecision("Waded into the fast water", false);
                _mistakeRecorded = true;
            }
            if (_haveSafe)
            {
                Vector3 outward = _lastSafe - transform.position; outward.y = 0f; outward.Normalize();
                Vector3 back = (_lastSafe - feet) + outward * 0.6f; back.y = 0f;          // a little past the edge, not back in at once
                MoveRoot(root, root.position + back);
            }
        }

        /// <summary>Puts the rig back on the last safe spot (a CharacterController has to be switched off to be moved).</summary>
        static void MoveRoot(Transform root, Vector3 pos)
        {
            var cc = root.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            root.position = pos;
            if (cc != null) cc.enabled = true;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.3f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, halfExtents * 2f);
        }
    }
}
