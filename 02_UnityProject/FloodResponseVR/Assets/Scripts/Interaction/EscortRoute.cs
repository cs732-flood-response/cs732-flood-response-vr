using FloodResponse.Core;
using UnityEngine;
#if XRI_PRESENT
using UnityEngine.XR.Interaction.Toolkit;
#endif

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Abu Fahad's walk (Task 4 since Stage 13; Stage 10d): from his shop door out to the pavement, straight along the pavement on the
    /// shop's side of the street (no street crossing, no cones), and into the start point to the ambulance's rear step.
    /// He walks along this line beside the player, holding the player's hand (AbuFahadNPC). If the player walks into the
    /// strong water around the stalled car he lets go (CurrentDangerZone tells him).
    /// While the player holds his hand the player's walking speed is capped to his pace (desktop: DesktopRig reads
    /// PlayerSpeedCap; VR: the continuous move speed is lowered and teleport is switched off).
    /// </summary>
    public class EscortRoute : MonoBehaviour
    {
        public static EscortRoute Instance { get; private set; }

        [Tooltip("World points: shop door ... pavement ... in front of the ambulance's rear step.")]
        public Vector3[] points = new Vector3[0];
        [Tooltip("Where Abu Fahad sits at the end (the ambulance's rear step); forward = the way he faces.")]
        public Transform seat;
        [Tooltip("Walking speed while holding his hand (metres per second). Stage 13 (Reem): 0.8 -> 1.1, a normal pace for an active older man.")]
        public float handSpeed = 1.1f;

        /// <summary>0 = no cap; otherwise the desktop walking speed limit (m/s).</summary>
        public static float PlayerSpeedCap { get; private set; }

        float _length = -1f;
#if XRI_PRESENT
        ContinuousMoveProviderBase _move; float _moveSpeed; TeleportationProvider _teleport; bool _teleportWas;
#endif

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) { Instance = null; PlayerSpeedCap = 0f; } }

        void Start()
        {
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += () => SetHandHeld(false);
        }

        public float Length
        {
            get
            {
                if (_length < 0f) { _length = 0f; for (int i = 1; i < points.Length; i++) _length += Flat(points[i] - points[i - 1]); }
                return _length;
            }
        }

        /// <summary>Distance along the route of the point nearest to p, and how far p is from the route line.</summary>
        public float Project(Vector3 p, out float lateral)
        {
            lateral = float.MaxValue; float best = 0f, run = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = points[i - 1], b = points[i];
                Vector2 ab = new Vector2(b.x - a.x, b.z - a.z), ap = new Vector2(p.x - a.x, p.z - a.z);
                float len = ab.magnitude;
                float t = len > 0.001f ? Mathf.Clamp(Vector2.Dot(ap, ab) / (len * len), 0f, 1f) : 0f;
                float d = (ap - ab * t).magnitude;
                if (d < lateral) { lateral = d; best = run + t * len; }
                run += len;
            }
            return best;
        }

        /// <summary>The route point s metres along it (ground height of the points), and the walking direction there.</summary>
        public Vector3 PointAt(float s, out Vector3 dir)
        {
            dir = Vector3.forward;
            if (points.Length == 0) return transform.position;
            for (int i = 1; i < points.Length; i++)
            {
                float seg = Flat(points[i] - points[i - 1]);
                dir = points[i] - points[i - 1]; dir.y = 0f;
                if (s <= seg || i == points.Length - 1) return Vector3.Lerp(points[i - 1], points[i], seg > 0f ? Mathf.Clamp01(s / seg) : 1f);
                s -= seg;
            }
            return points[points.Length - 1];
        }

        /// <summary>While the player holds Abu Fahad's hand: walking speed capped to his pace, no teleport.</summary>
        public void SetHandHeld(bool held)
        {
            PlayerSpeedCap = held ? handSpeed : 0f;
#if XRI_PRESENT
            if (held)
            {
                if (_move == null) { _move = FindObjectOfType<ContinuousMoveProviderBase>(); if (_move != null) _moveSpeed = _move.moveSpeed; }
                if (_move != null) _move.moveSpeed = Mathf.Min(_moveSpeed, handSpeed);
                if (_teleport == null) { _teleport = FindObjectOfType<TeleportationProvider>(); if (_teleport != null) _teleportWas = _teleport.enabled; }
                if (_teleport != null) _teleport.enabled = false;
            }
            else
            {
                if (_move != null) _move.moveSpeed = _moveSpeed;
                if (_teleport != null) _teleport.enabled = _teleportWas;
            }
#endif
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
            for (int i = 1; i < points.Length; i++) Gizmos.DrawLine(points[i - 1], points[i]);
        }
    }
}
