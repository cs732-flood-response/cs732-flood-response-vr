using System.Collections;
using System.Collections.Generic;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 5, visible result. The water coming into the pharmacy:
    ///  - per open bag slot: a muddy stream of water running in through the doorway (surface), muddy drops
    ///    (BarrierGap.inflow), a splash inside the door and a pouring sound; it comes in surges, like waves slopping in;
    ///  - per doorway: a muddy sheet on the threshold, spreading towards the door while any slot of that doorway is open
    ///    (its strength follows the share of open slots: 2 open = full, 1 open = half);
    ///  - the bag-slot outlines (markers): kept just above the flood water;
    ///  - along the pharmacy front: a lapping foam line on the flood surface (rises with the water, bobs up and down).
    /// When a gap closes its water, drops and sound fade out over fadeSeconds; when a whole doorway is sealed its sheet stops
    /// and dries to a smaller dark damp stain. Restart brings all the water back. Uses MaterialPropertyBlocks (no material
    /// copies), so the review shots can show it in the editor (Preview).
    /// Stage 10h: the pavement is dry until about minute 10 (the flood is below it): until the water is over the pavement
    /// nothing runs in (no stream, drops, splash, sound, sheet or foam line) and SANAD says the water is rising towards the doors.
    /// </summary>
    public class EntranceInflow : MonoBehaviour
    {
        public static readonly Color WetColour = new Color(0.45f, 0.36f, 0.25f, 0.95f);
        public static readonly Color DampColour = new Color(0.13f, 0.11f, 0.09f, 0.45f);

        [System.Serializable]
        public class Flow
        {
            public string name;
            [Tooltip("This water runs while any of these gaps is open; its strength follows the share of open gaps.")]
            public BarrierGap[] gaps = new BarrierGap[0];
            public Renderer surface;
            public ParticleSystem splash;
            [Tooltip("Texture scroll along the flow, UV per second (the sign gives the direction).")]
            public float scroll = 0.5f;
            [Tooltip("When sealed: dry to a dark damp stain instead of disappearing.")]
            public bool leavesStain;
            [Tooltip("Comes in surges (waves slopping over the gap).")]
            public bool surges;
            [Tooltip("Spreads further from the bags towards the door the longer the gaps stay open.")]
            public bool spreads;
            [Tooltip("A pouring sound here while the water runs (generated in code).")]
            public bool pourSound;

            [System.NonSerialized] public float level = -1f, offset, splashRate, inflowRate, spread;
            [System.NonSerialized] public Vector3 baseScale;
            [System.NonSerialized] public AudioSource audio;
        }

        public Flow[] flows = new Flow[0];
        public float fadeSeconds = 1.5f;
        [Tooltip("Seconds for a doorway sheet to spread from the bags to the door.")]
        public float spreadSeconds = 20f;
        [Tooltip("Seconds between two surges over the gaps.")]
        public float surgePeriod = 2.8f;
        public float pourVolume = 0.35f;

        [Header("Waterline along the pharmacy front")]
        public Renderer waterline;
        public Transform water;
        public float waterlineOffset = 0.012f, bobHeight = 0.015f;
        [Tooltip("The bag-slot outlines on the ground: kept just above the flood water so they stay visible while it rises.")]
        public Transform[] markers = new Transform[0];
        public float markerLift = 0.01f;

        [TextArea] public string sanadWarning = "SANAD: Water is pouring into the pharmacy through both doors. Put 2 filled bags on the marked spots at each door.";
        [Tooltip("Stage 10h: said instead while the water has not reached the pavement yet.")]
        [TextArea] public string sanadWarningDry = "SANAD: The water is rising towards the pharmacy doors. Put 2 filled bags on the marked spots at each door before it comes in.";
        [Tooltip("Stage 10h: the inflow runs only once the flood water is this much over the pavement (the barrier root lies on it); it fades in over the same height.")]
        public float wetOver = 0.02f;

        /// <summary>0 while the pavement in front of the doors is dry (the water below it), 1 once the water is over it.</summary>
        public float Wetness
        {
            get
            {
                if (water == null) return 1f;
                return Mathf.Clamp01((water.position.y - transform.position.y) / Mathf.Max(0.005f, wetOver));
            }
        }

        MaterialPropertyBlock _mpb;
        HashSet<BarrierGap> _previewClosed;
        float _lineOffset;
        static AudioClip _pourClip;
        static readonly int TintId = Shader.PropertyToID("_TintColor");
        static readonly int StId = Shader.PropertyToID("_MainTex_ST");

        void Start()
        {
            foreach (var f in flows) Init(f);
            var mm = MissionManager.Instance;
            if (mm != null)
            {
                mm.MissionRestarted += () => { foreach (var f in flows) { f.level = 1f; f.spread = 0f; Apply(f, 1f); } };
                mm.PhaseChanged += p => { if (p == MissionPhase.BuildBarrier) StartCoroutine(WarnLater()); };
            }
            if (Application.isPlaying)
            {
                if (_pourClip == null) _pourClip = Audio.RushingWater.MakeClip(29, 1.2f, 1.1f, "Water pouring (generated)");
                foreach (var f in flows)
                {
                    if (!f.pourSound || f.surface == null) continue;
                    f.audio = f.surface.gameObject.AddComponent<AudioSource>();
                    f.audio.clip = _pourClip; f.audio.loop = true; f.audio.playOnAwake = false;
                    f.audio.spatialBlend = 1f; f.audio.rolloffMode = AudioRolloffMode.Linear; f.audio.minDistance = 1f; f.audio.maxDistance = 12f;
                    f.audio.dopplerLevel = 0f; f.audio.volume = 0f;
                    f.audio.time = Random.Range(0f, 3.5f);
                    f.audio.Play();
                }
            }
        }

        /// <summary>Stage 13h: the intro hides the inflow for a while (which stops its sound); the pour starts again with it.</summary>
        void OnEnable()
        {
            if (!Application.isPlaying || flows == null) return;
            foreach (var f in flows) if (f != null && f.audio != null && !f.audio.isPlaying) f.audio.Play();
        }

        IEnumerator WarnLater()
        {
            yield return new WaitForSeconds(7f);
            var mm = MissionManager.Instance;
            string line = Wetness < 0.5f && !string.IsNullOrEmpty(sanadWarningDry) ? sanadWarningDry : sanadWarning;
            if (mm != null && mm.State.Phase == MissionPhase.BuildBarrier && !string.IsNullOrEmpty(line)) mm.RaiseFeedback(line, false);
        }

        void Init(Flow f)
        {
            if (f.surface != null && f.baseScale == Vector3.zero) f.baseScale = f.surface.transform.localScale;
            if (f.splash != null && f.splashRate <= 0f) f.splashRate = f.splash.emission.rateOverTimeMultiplier;
            var inflow = FirstInflow(f);
            if (inflow != null && f.inflowRate <= 0f) f.inflowRate = inflow.emission.rateOverTimeMultiplier;
            if (f.level < 0f) f.level = Target(f);
        }

        static ParticleSystem FirstInflow(Flow f)
        {
            if (f.gaps == null || f.gaps.Length != 1 || f.gaps[0] == null) return null;   // only the per-gap flows drive the drops
            return f.gaps[0].inflow;
        }

        bool IsClosed(BarrierGap g) => _previewClosed != null ? _previewClosed.Contains(g) : g.Closed;

        float Target(Flow f)
        {
            if (f.gaps == null || f.gaps.Length == 0) return 1f;
            int open = 0;
            foreach (var g in f.gaps) if (g != null && !IsClosed(g)) open++;
            return open / (float)f.gaps.Length;
        }

        /// <summary>0.45 .. 1: a surge every surgePeriod seconds (waves slopping over the open gaps).</summary>
        float Surge(float time)
        {
            float s = Mathf.Max(0f, Mathf.Sin(time * Mathf.PI * 2f / Mathf.Max(0.5f, surgePeriod)));
            return 0.45f + 0.55f * s * s;
        }

        void Update()
        {
            float dt = Time.deltaTime, surge = Surge(Time.time);
            _wet = Wetness;
            foreach (var f in flows)
            {
                f.level = Mathf.MoveTowards(f.level, Target(f), dt / Mathf.Max(0.05f, fadeSeconds));
                f.offset += f.scroll * f.level * dt;
                if (f.spreads && f.level > 0.01f) f.spread = Mathf.Min(1f, f.spread + dt * f.level * _wet / Mathf.Max(1f, spreadSeconds));
                Apply(f, f.surges ? surge : 1f);
            }
            UpdateWaterline(Time.time);
        }

        float _wet = 1f;

        void Apply(Flow f, float surge)
        {
            // Stage 10h: nothing runs in while the pavement is still dry (the water below it); a doorway sealed before the
            // water came leaves no damp stain either
            float k = f.level * surge * _wet;
            if (f.surface != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                Color c = f.leavesStain ? Color.Lerp(DampColour, WetColour, f.level) : new Color(WetColour.r, WetColour.g, WetColour.b, WetColour.a * k);
                if (f.leavesStain) c.a *= f.spreads ? Mathf.Max(_wet, f.spread > 0.001f ? 1f : 0f) : _wet;
                f.surface.enabled = c.a > 0.01f;
                f.surface.GetPropertyBlock(_mpb);
                _mpb.SetColor(TintId, c);
                _mpb.SetVector(StId, new Vector4(1f, 1f, Mathf.Repeat(f.offset, 1f), 0f));
                f.surface.SetPropertyBlock(_mpb);
                if (f.baseScale != Vector3.zero && (f.leavesStain || f.spreads))
                {
                    float len = f.spreads ? Mathf.Lerp(0.3f, 1f, f.spread) : 1f;
                    if (f.leavesStain) len *= Mathf.Lerp(0.75f, 1f, f.level);
                    f.surface.transform.localScale = new Vector3(f.baseScale.x, f.baseScale.y, f.baseScale.z * len);
                }
            }
            if (f.splash != null)
            {
                var em = f.splash.emission; em.rateOverTimeMultiplier = f.splashRate * k;
                bool runs = f.level * _wet > 0.001f;
                if (!runs && f.splash.isEmitting) f.splash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                else if (runs && !f.splash.isPlaying && Application.isPlaying) f.splash.Play();
            }
            var inflow = FirstInflow(f);
            if (inflow != null && f.inflowRate > 0f) { var em = inflow.emission; em.rateOverTimeMultiplier = f.inflowRate * Mathf.Max(0.3f, surge) * _wet * (f.level > 0.001f ? 1f : 0f); }
            if (f.audio != null) f.audio.volume = pourVolume * f.level * _wet * (0.6f + 0.4f * surge) * (Audio.AudioManager.Instance != null ? Audio.AudioManager.Instance.masterVolume : 1f);
        }

        void UpdateWaterline(float time)
        {
            if (water != null && markers != null)
            {
                float ground = transform.position.y + 0.012f;                     // the barrier root lies on the pavement
                float y = Mathf.Max(ground, water.position.y + markerLift);
                foreach (var m in markers)
                    if (m != null) { var p = m.position; p.y = y; m.position = p; }
            }
            if (waterline == null) return;
            waterline.enabled = _wet > 0.01f;                                     // Stage 10h: no foam line on a dry pavement
            if (water != null)
            {
                var p = waterline.transform.position;
                p.y = water.position.y + waterlineOffset + bobHeight * Mathf.Sin(time * 2.1f);
                waterline.transform.position = p;
            }
            _lineOffset = time * 0.12f;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            waterline.GetPropertyBlock(_mpb);
            _mpb.SetVector(StId, new Vector4(1f, 1f, Mathf.Repeat(_lineOffset, 1f), 0f));
            waterline.SetPropertyBlock(_mpb);
        }

        /// <summary>Editor / review shots: every gap open (closedForShot empty or null) or the listed gaps closed.</summary>
        public void Preview(ICollection<BarrierGap> closedForShot)
        {
            _previewClosed = new HashSet<BarrierGap>(closedForShot ?? new BarrierGap[0]);
            _wet = Wetness;                                                       // the water height set for the shot
            foreach (var f in flows)
            {
                Init(f);
                f.level = Target(f);
                f.spread = _wet > 0.01f ? 1f : 0f;
                Apply(f, 1f);
                if (f.splash != null && f.level <= 0.001f) f.splash.Clear(true);
                if (f.gaps != null)
                    foreach (var g in f.gaps)
                        if (g != null && g.inflow != null)
                        {
                            bool closed = _previewClosed.Contains(g);
                            var em = g.inflow.emission; em.enabled = !closed;
                            if (closed) g.inflow.Clear(true);
                        }
            }
            UpdateWaterline(0.4f);
            if (_previewClosed.Count == 0) _previewClosed = null;            // back to the real gaps
        }

        public void Preview(bool sealedState)
        {
            var all = new List<BarrierGap>();
            if (sealedState) foreach (var f in flows) if (f.gaps != null) foreach (var g in f.gaps) if (g != null && !all.Contains(g)) all.Add(g);
            Preview(all);
        }
    }
}
