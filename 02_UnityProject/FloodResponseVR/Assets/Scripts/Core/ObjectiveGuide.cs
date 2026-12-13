using System.Collections.Generic;
using UnityEngine;

namespace FloodResponse.Core
{
    /// <summary>
    /// Always shows where to go next: a soft ring with a ripple on the ground around the current target, and a floating
    /// compass arrow in front of the player that points toward it. Works in VR and on desktop.
    /// Targets register through ObjectiveTarget; a few phases are dynamic (next breaker, family then school).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ObjectiveGuide : MonoBehaviour
    {
        public static ObjectiveGuide Instance { get; private set; }

        /// <summary>Stage 12c: no marker ring and no compass chevron while true (the intro).</summary>
        public static bool Hidden;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Hidden = false; }

        public float compassDistance = 0.9f;
        public float compassHeight = -0.38f;
        public float hideCompassWithin = 2.5f;
        public Color markerColor = new Color(1f, 0.8f, 0.2f);

        /// <summary>Set by scripts that know the next sub-target (e.g. the next breaker to pull). Null = use ObjectiveTarget list.</summary>
        public static Transform Override;

        public float CurrentDistance { get; private set; } = -1f;
        public Transform CurrentTarget { get; private set; }

        readonly List<ObjectiveTarget> _targets = new List<ObjectiveTarget>();
        Transform _marker, _compass;

        void Awake()
        {
            Instance = this;
                        _marker = BuildMarker();
            _compass = BuildCompass();
        }

        void Start()
        {
            _targets.Clear();
            _targets.AddRange(FindObjectsOfType<ObjectiveTarget>(true));
        }

        Transform _ripple;
        Material _ringMat, _rippleMat;

        /// <summary>Soft ring on the ground around the current target, with a slow ripple spreading out of it.</summary>
        Transform BuildMarker()
        {
            var root = new GameObject("[Objective Ring]").transform;
            _ringMat = new Material(Shader.Find("Sprites/Default"));
            _ringMat.color = new Color(markerColor.r, markerColor.g, markerColor.b, 0.55f);
            _rippleMat = new Material(Shader.Find("Sprites/Default"));
            _rippleMat.color = new Color(markerColor.r, markerColor.g, markerColor.b, 0.4f);
            var ring = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(root, false);
            ring.GetComponent<MeshFilter>().sharedMesh = RingMesh(0.62f, 0.7f);
            var r1 = ring.GetComponent<MeshRenderer>(); r1.sharedMaterial = _ringMat; r1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r1.receiveShadows = false;
            var rip = new GameObject("Ripple", typeof(MeshFilter), typeof(MeshRenderer));
            rip.transform.SetParent(root, false);
            rip.GetComponent<MeshFilter>().sharedMesh = RingMesh(0.66f, 0.7f);
            var r2 = rip.GetComponent<MeshRenderer>(); r2.sharedMaterial = _rippleMat; r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r2.receiveShadows = false;
            _ripple = rip.transform;
            root.gameObject.SetActive(false);
            return root;
        }

        /// <summary>Flat annulus in the XZ plane, visible from above and below.</summary>
        static Mesh RingMesh(float inner, float outer)
        {
            const int n = 64;
            var v = new Vector3[(n + 1) * 2]; var tri = new int[n * 12];
            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * inner; v[i * 2 + 1] = d * outer;
            }
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                int a0 = i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                tri[k++] = a0; tri[k++] = b0; tri[k++] = a1; tri[k++] = a1; tri[k++] = b0; tri[k++] = b1;
                tri[k++] = a0; tri[k++] = a1; tri[k++] = b0; tri[k++] = a1; tri[k++] = b1; tri[k++] = b0;
            }
            var m = new Mesh { name = "Ring", vertices = v, triangles = tri }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        Transform _sizedFor;

        /// <summary>Ring just wider than the target's footprint (small for a breaker, wide for a console or the family).</summary>
        static float RingRadius(Transform target)
        {
            var rs = target.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return 0.7f;
            Bounds b = rs[0].bounds; foreach (var r in rs) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
            return Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) + 0.3f, 0.6f, 1.6f);
        }

        /// <summary>Height of the floor (or water surface) under the target.</summary>
        static float GroundY(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 0.1f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return p.y;
        }

        /// <summary>Small flat chevron low in the view that points toward the target; hidden when the target is in view.</summary>
        Transform BuildCompass()
        {
            var root = new GameObject("[Compass Chevron]").transform;
            var go = new GameObject("Chevron", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = ChevronMesh();
            _chevronMat = new Material(Shader.Find("Sprites/Default"));
            _chevronMat.color = new Color(markerColor.r, markerColor.g, markerColor.b, 0.75f);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = _chevronMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = Vector3.one * 0.07f;
            root.gameObject.SetActive(false);
            return root;
        }

        Material _chevronMat;

        /// <summary>Flat "V" chevron in the XZ plane pointing toward +Z (double sided).</summary>
        static Mesh ChevronMesh()
        {
            var v = new[]
            {
                new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, -0.2f), new Vector3(0.6f, 0f, -0.2f),
                new Vector3(0f, 0f, 0.45f), new Vector3(-0.6f, 0f, -0.2f), new Vector3(-1f, 0f, -0.2f)
            };
            int[] top = { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5 };
            var tris = new int[top.Length * 2];
            for (int i = 0; i < top.Length; i += 3)
            {
                tris[i] = top[i]; tris[i + 1] = top[i + 1]; tris[i + 2] = top[i + 2];
                tris[top.Length + i] = top[i]; tris[top.Length + i + 1] = top[i + 2]; tris[top.Length + i + 2] = top[i + 1];
            }
            var m = new Mesh { name = "Chevron", vertices = v, triangles = tris }; m.RecalculateNormals(); return m;
        }

        Transform ResolveTarget()
        {
            var mm = MissionManager.Instance;
            if (mm == null || !mm.IsRunning) return null;
            Transform t;
            if (Override != null) t = Override;
            else
            {
                var phase = mm.State.Phase;
                var fam = Residents.FamilyNPC.Instance;
                if (phase == MissionPhase.MoveUp && fam != null)                  // the old family scene
                    t = !fam.IsFollowing && !fam.IsSafe ? fam.transform : Pick(phase, 1) ?? Pick(phase, 0);
                else t = Pick(phase, 0) ?? PickAny(phase);
            }
            return t;
        }

        Transform Pick(MissionPhase phase, int order)
        {
            foreach (var t in _targets) if (t != null && t.phase == phase && t.order == order) return t.Anchor;
            return null;
        }
        Transform PickAny(MissionPhase phase)
        {
            foreach (var t in _targets) if (t != null && t.phase == phase) return t.Anchor;
            return null;
        }

        float MarkerHeightFor(Transform target)
        {
            foreach (var t in _targets) if (t != null && t.Anchor == target) return t.markerHeight;
            return 2.0f;
        }

        void LateUpdate()
        {
            var head = PlayerReference.Head;
            CurrentTarget = ResolveTarget();
            if (CurrentTarget == null || head == null || Hidden)
            {
                CurrentDistance = -1f;
                if (_marker.gameObject.activeSelf) _marker.gameObject.SetActive(false);
                if (_compass.gameObject.activeSelf) _compass.gameObject.SetActive(false);
                return;
            }

            Vector3 tp = CurrentTarget.position;
            Vector3 flatHead = new Vector3(head.position.x, 0, head.position.z);
            Vector3 flatTarget = new Vector3(tp.x, 0, tp.z);
            CurrentDistance = Vector3.Distance(flatHead, flatTarget);

            // soft ring on the ground around the target with a slow outward ripple
            if (!_marker.gameObject.activeSelf) _marker.gameObject.SetActive(true);
            if (CurrentTarget != _sizedFor) { _sizedFor = CurrentTarget; _marker.localScale = Vector3.one * (RingRadius(CurrentTarget) / 0.7f); }
            _marker.position = new Vector3(tp.x, GroundY(tp) + 0.04f, tp.z);
            float t = Mathf.Repeat(Time.time / 1.8f, 1f);
            _ripple.localScale = Vector3.one * Mathf.Lerp(1f, 1.9f, t);
            var rc = _rippleMat.color; rc.a = 0.45f * (1f - t); _rippleMat.color = rc;
            var mc = _ringMat.color; mc.a = 0.45f + 0.15f * Mathf.Sin(Time.time * 2.5f); _ringMat.color = mc;

            // compass arrow in front of the player, pointing at the target, hidden when close
            Vector3 toTarget = flatTarget - flatHead; Vector3 look = head.forward; look.y = 0f;
            bool inView = toTarget.sqrMagnitude > 0.01f && look.sqrMagnitude > 0.01f && Vector3.Angle(look, toTarget) < 25f;
            bool showCompass = CurrentDistance > hideCompassWithin && !inView;
            if (_compass.gameObject.activeSelf != showCompass) _compass.gameObject.SetActive(showCompass);
            if (showCompass)
            {
                Vector3 fwd = head.forward; fwd.y = 0f; fwd.Normalize();
                Vector3 pos = head.position + fwd * compassDistance + Vector3.up * compassHeight;
                _compass.position = Vector3.Lerp(_compass.position, pos, 10f * Time.deltaTime);
                Vector3 dir = flatTarget - new Vector3(pos.x, 0, pos.z);
                if (dir.sqrMagnitude > 0.001f) _compass.rotation = Quaternion.Slerp(_compass.rotation, Quaternion.LookRotation(dir), 8f * Time.deltaTime);
            }
        }
    }
}
