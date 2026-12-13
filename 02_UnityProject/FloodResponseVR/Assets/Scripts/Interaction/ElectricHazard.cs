using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 3, visible result. While the shop's distribution board is live: bursts of sparks from the board, electric
    /// flickers on the water in front of it, a flickering blue-white light, an electrical buzz and crackle, a red LIVE lamp,
    /// and the shop lit (warm door lights, lit sign). When the power is isolated (all breakers off in the right order):
    /// sparks, flicker and buzz stop with a "power down" clunk, the shop goes dark and the lamp turns green (OFF - SAFE).
    /// A wrong breaker gives a sharp burst of sparks. The buzz and the clunk are generated in code (no audio files).
    /// </summary>
    public class ElectricHazard : MonoBehaviour
    {
        public PowerIsolationPanel panel;
        [Header("Live board")]
        public ParticleSystem sparks;
        public ParticleSystem waterArcs;
        [Tooltip("Stage 12a-2: tiny sparks jumping off the water with the arcs.")]
        public ParticleSystem waterSparks;
        public Light flickerLight;
        public float flickerIntensity = 3.2f;
        [Header("Lamp and label on the board")]
        public Renderer lamp;
        public Material lampLive, lampSafe;
        public UI.WorldTextPanel boardLabel;
        [Header("Shop")]
        public Light[] shopLights = new Light[0];
        public UI.WorldTextPanel shopSign;
        public Color signOn = new Color(1f, 0.85f, 0.3f), signOff = new Color(0.28f, 0.27f, 0.25f);
        [Header("Warning")]
        [Tooltip("SANAD warns once when the player comes this close to the live board.")]
        public float warnRadius = 7f;
        [Tooltip("The warning can come again after the player has been this far away.")]
        public float rearmRadius = 12f;
        public const string LiveWaterWarning = "SANAD: The water near the shop may be live. Cut the power first.";
        bool _warned;

        public bool IsLive { get; private set; } = true;

        AudioSource _buzz;
        AudioClip _clunk;
        float _nextBurst, _flickerT;

        void Start()
        {
            if (panel != null)
            {
                panel.onPowerIsolated.AddListener(() => SetLive(false));
                panel.onWrongBreaker.AddListener(WrongBreakerBurst);
            }
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += () => { _warned = false; SetLive(true); };
            if (Application.isPlaying)
            {
                _buzz = gameObject.AddComponent<AudioSource>();
                _buzz.clip = MakeBuzz(); _buzz.loop = true; _buzz.spatialBlend = 1f; _buzz.volume = 0.55f;
                _buzz.rolloffMode = AudioRolloffMode.Linear; _buzz.minDistance = 1.5f; _buzz.maxDistance = 22f; _buzz.dopplerLevel = 0f;
                _clunk = MakeClunk();
            }
            SetLive(true);
        }

        /// <summary>Stage 12b: the intro hides the hazard for a while; the buzz comes back with it if the board is still live.</summary>
        void OnEnable()
        {
            if (Application.isPlaying && IsLive && _buzz != null && !_buzz.isPlaying) _buzz.Play();
            if (Application.isPlaying && IsLive) foreach (var ps in new[] { sparks, waterArcs, waterSparks }) if (ps != null && !ps.isPlaying) ps.Play();
        }

        /// <summary>Switches every live effect on or off. Safe to call in the editor (review shots).</summary>
        public void SetLive(bool live)
        {
            bool wasLive = IsLive;
            IsLive = live;
            foreach (var ps in new[] { sparks, waterArcs, waterSparks })
            {
                if (ps == null) continue;
                if (live) { if (Application.isPlaying) ps.Play(); }
                else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (flickerLight != null) { flickerLight.enabled = live; flickerLight.intensity = flickerIntensity; }
            if (lamp != null) lamp.sharedMaterial = live ? lampLive : lampSafe;
            if (boardLabel != null) boardLabel.SetText(live ? "DANGER  -  LIVE BOARD" : "OFF  -  SAFE");
            foreach (var l in shopLights) if (l != null) l.enabled = live;
            if (shopSign != null && shopSign.text != null) shopSign.text.color = live ? signOn : signOff;
            if (Application.isPlaying && _buzz != null)
            {
                if (live && !_buzz.isPlaying) _buzz.Play();
                if (!live) _buzz.Stop();
                if (wasLive && !live && _clunk != null) Audio.AudioManager.PlayClipAt(_clunk, transform.position, 0.9f, 2f, 30f);   // Stage 10h: a set range
            }
        }

        void WrongBreakerBurst()
        {
            if (sparks != null && IsLive) sparks.Emit(60);
            if (flickerLight != null && IsLive) { flickerLight.intensity = flickerIntensity * 1.8f; _flickerT = 0.12f; }
        }

        /// <summary>
        /// Danger left, from the breakers switched off in the right order: 1 = full (none), after C (main supply) much
        /// less, after B (generator) very weak, after A nothing (SetLive(false)). A wrong breaker resets it to full.
        /// </summary>
        public float Level
        {
            get
            {
                if (!IsLive) return 0f;
                int steps = panel != null ? panel.CorrectSteps : 0;
                return steps <= 0 ? 1f : steps == 1 ? 0.35f : steps == 2 ? 0.1f : 0f;
            }
        }

        void Update()
        {
            if (!IsLive) return;
            float k = Level;
            WarnIfClose();
            if (_buzz != null) _buzz.volume = 0.55f * Mathf.Max(k, 0.05f);
            var em = sparks != null ? sparks.emission : default;
            if (sparks != null) em.rateOverTime = 10f * k;                           // small fast sparks between the bursts
            if (waterArcs != null) { var wem = waterArcs.emission; wem.rateOverTime = k > 0.2f ? 10f * k : 0f; }   // short blue flickers on the water
            if (waterSparks != null) { var sem = waterSparks.emission; sem.rateOverTime = k > 0.2f ? 8f * k : 0f; } // Stage 12a-2: with tiny jumping sparks
            // irregular bursts, so the sparking catches the eye from far away (the situation console); fewer and smaller
            // as the danger drops
            if (sparks != null && k > 0f && Time.time >= _nextBurst)
            {
                sparks.Emit(Mathf.Max(2, Mathf.RoundToInt(Random.Range(18, 40) * k)));
                if (waterArcs != null && k > 0.2f) waterArcs.Emit(Mathf.Max(1, Mathf.RoundToInt(Random.Range(3, 8) * k)));
                if (waterSparks != null && k > 0.2f) waterSparks.Emit(Mathf.Max(2, Mathf.RoundToInt(Random.Range(6, 14) * k)));
                _nextBurst = Time.time + Random.Range(0.25f, 1.1f) / Mathf.Max(k, 0.25f);
                if (flickerLight != null) { flickerLight.intensity = flickerIntensity * Random.Range(1.2f, 1.8f) * k; _flickerT = 0.05f; }
            }
            // fast electric flicker: mostly dark, short bluish flashes (not a steady lamp)
            if (flickerLight != null)
            {
                if (_flickerT > 0f) _flickerT -= Time.deltaTime;
                else flickerLight.intensity = Random.value < 0.3f * k + 0.05f ? flickerIntensity * Random.Range(0.4f, 1f) * k : 0f;
            }
        }

        /// <summary>One SANAD line when the player comes near the live board; again only after walking well away.</summary>
        void WarnIfClose()
        {
            var mm = MissionManager.Instance;
            if (mm == null || !mm.IsRunning || PlayerReference.Head == null) return;
            Vector3 d = PlayerReference.FeetPosition - transform.position; d.y = 0f;
            float dist = d.magnitude;
            if (_warned) { if (dist > rearmRadius) _warned = false; return; }
            if (dist > warnRadius) return;
            _warned = true;
            mm.RaiseFeedback(LiveWaterWarning, false);
            Audio.AudioManager.Play(Audio.AudioCue.Error, PlayerReference.HeadPosition, 0.6f);
        }

        // ------------------------------------------------------------------ generated sounds
        /// <summary>2 s loop: 100 Hz mains hum with harmonics, plus random electric crackles.</summary>
        static AudioClip MakeBuzz()
        {
            const int rate = 44100, n = rate * 2;
            var data = new float[n];
            var rnd = new System.Random(5);
            float crackle = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float hum = 0.35f * Mathf.Sin(2f * Mathf.PI * 100f * t) + 0.2f * Mathf.Sin(2f * Mathf.PI * 200f * t)
                          + 0.12f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 300f * t)) * 0.5f;
                if (rnd.NextDouble() < 0.0009) crackle = 1f;                        // a crack starts
                crackle *= 0.9965f;
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0) * crackle;
                data[i] = Mathf.Clamp(hum * 0.5f + noise * 0.8f, -1f, 1f);
            }
            var clip = AudioClip.Create("Electric buzz (generated)", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Short low "power down" clunk.</summary>
        static AudioClip MakeClunk()
        {
            const int rate = 44100, n = rate / 3;
            var data = new float[n];
            var rnd = new System.Random(9);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, env = Mathf.Exp(-t * 18f);
                float f = Mathf.Lerp(140f, 55f, t * 3f);
                data[i] = env * (0.8f * Mathf.Sin(2f * Mathf.PI * f * t) + 0.2f * (float)(rnd.NextDouble() * 2.0 - 1.0));
            }
            var clip = AudioClip.Create("Power down (generated)", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
