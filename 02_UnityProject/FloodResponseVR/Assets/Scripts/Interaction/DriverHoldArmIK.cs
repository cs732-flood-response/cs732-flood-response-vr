using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Hand IK for the driver, on his model next to its Animator (whose layer has the IK pass on). Set by DriverNPC.
    /// Stage 12a-2 (playtest: his hands went through the lifebuoy): while 'buoy' is set (he wears it under his armpits),
    /// both hands rest on top of the ring at the front, elbows out to the sides above it, so his arms lie over the ring
    /// and nothing passes through it. Eases in and out over 0.5 s.
    /// Stage 12c (playtest: the arm-holding pose at the wall was broken): the arm-holding pose is removed; at the wall he
    /// stands in his normal idle pose.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class DriverHoldArmIK : MonoBehaviour
    {
        [Tooltip("The lifebuoy he wears (set by DriverNPC while he holds it); null = not wearing it.")]
        public Transform buoy;
        float _wBuoy;
        Animator _anim;
        float _ringR = 0.38f, _ringTop = 0.06f; Transform _measured;

        void Awake() { _anim = GetComponent<Animator>(); }

        void Update() { _wBuoy = Mathf.MoveTowards(_wBuoy, buoy != null ? 1f : 0f, Time.deltaTime * 2f); }

        void OnAnimatorIK(int layer)
        {
            if (_anim == null || !_anim.isHuman) return;
            _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f); _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            _anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f); _anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            if (_wBuoy > 0.001f && buoy != null) BuoyPose();
        }

        void Set(AvatarIKGoal g, Vector3 p, float w) { _anim.SetIKPositionWeight(g, w); _anim.SetIKPosition(g, p); }
        void Hint(AvatarIKHint h, Vector3 p, float w) { _anim.SetIKHintPositionWeight(h, w); _anim.SetIKHintPosition(h, p); }

        /// <summary>Hands on top of the ring at the front, a shoulder width apart; elbows out and above the ring.</summary>
        void BuoyPose()
        {
            if (_measured != buoy)
            {
                _measured = buoy;
                var rs = buoy.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    _ringR = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 0.25f, 0.6f);
                    _ringTop = Mathf.Clamp(b.extents.y, 0.03f, 0.12f);
                }
            }
            Vector3 c = buoy.position, f = transform.forward, rt = transform.right;
            f.y = 0f; f.Normalize(); rt.y = 0f; rt.Normalize();
            float tube = _ringR * 0.22f;                                         // the ring's tube: about a fifth of its radius
            float midR = _ringR - tube;                                          // the middle of the tube
            Vector3 up = Vector3.up * (_ringTop + 0.03f);                       // resting on top (hand thickness)
            Set(AvatarIKGoal.LeftHand, c + f * midR * 0.85f - rt * midR * 0.5f + up, _wBuoy);
            Set(AvatarIKGoal.RightHand, c + f * midR * 0.85f + rt * midR * 0.5f + up, _wBuoy);
            Hint(AvatarIKHint.LeftElbow, c - rt * (_ringR + 0.05f) + f * 0.05f + Vector3.up * (_ringTop + 0.14f), _wBuoy);
            Hint(AvatarIKHint.RightElbow, c + rt * (_ringR + 0.05f) + f * 0.05f + Vector3.up * (_ringTop + 0.14f), _wBuoy);
        }
    }
}
