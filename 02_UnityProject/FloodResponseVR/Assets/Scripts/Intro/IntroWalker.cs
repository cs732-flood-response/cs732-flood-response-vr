using UnityEngine;

namespace FloodResponse.Intro
{
    /// <summary>
    /// Stage 12b: a person in the calm-day intro walking along a few points (built by the scene builder) at an easy pace,
    /// after an optional delay; at the end he stops and turns to 'endYaw'. Uses the Rocketbox "Walking" animator bool.
    /// </summary>
    public class IntroWalker : MonoBehaviour
    {
        public Vector3[] path = new Vector3[0];
        public float speed = 1.15f;
        [Tooltip("Seconds after the intro starts before he sets off.")]
        public float delay;
        public float endYaw;
        public Animator animator;

        float _t, _along;
        static readonly int WalkingHash = Animator.StringToHash("Walking");

        void OnEnable()
        {
            _t = 0f; _along = 0f;
            if (path != null && path.Length > 0)
            {
                transform.position = path[0];
                if (path.Length > 1) Face(path[1] - path[0], 1f);
            }
            Walk(false);
        }

        void Update()
        {
            _t += Time.deltaTime;
            if (_t < delay || path == null || path.Length < 2) { Walk(false); return; }
            float len = 0f; for (int i = 1; i < path.Length; i++) len += Vector3.Distance(path[i - 1], path[i]);
            if (_along >= len)
            {
                Walk(false);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, endYaw, 0f), 3f * Time.deltaTime);
                return;
            }
            _along = Mathf.Min(len, _along + speed * Time.deltaTime);
            float s = _along;
            for (int i = 1; i < path.Length; i++)
            {
                float seg = Vector3.Distance(path[i - 1], path[i]);
                if (s <= seg || i == path.Length - 1)
                {
                    transform.position = Vector3.Lerp(path[i - 1], path[i], seg > 0f ? Mathf.Clamp01(s / seg) : 1f);
                    Face(path[i] - path[i - 1], 6f * Time.deltaTime);
                    break;
                }
                s -= seg;
            }
            Walk(true);
        }

        void Face(Vector3 dir, float k)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), k);
        }

        void Walk(bool on) { if (animator != null) animator.SetBool(WalkingHash, on); }
    }
}
