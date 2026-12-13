using System.Collections;
using UnityEngine;

namespace FloodResponse.Intro
{
    /// <summary>
    /// Stage 12b: the intro's sounds, generated in code (no audio files): on the calm day only soft birdsong and leaves
    /// rustling in a light breeze (very quiet, user's request). Stage 13 (Reem): the storm builds up through the whole
    /// intro - SetStorm(k) is called every frame with the storm level (0 = clear sunny day, 1 = the storm): the birds
    /// thin out and are gone by the middle, the leaves rustle harder and a wind rises steadily and howls at the end.
    /// All 2D (heard the same everywhere), on their own sources.
    /// Stage 13h (playtest: flood sounds on the calm day): the calm part (views 1-2) has only calm daytime city sounds -
    /// birds, leaves in a light breeze and a soft distant street hum (gone as the storm part begins). The howling wind is
    /// silent in the calm part and rises only in the storm part (views 3-4). The flood and rain sounds are not here: they
    /// stay muted by IntroSequence until the game starts.
    /// </summary>
    public class IntroAmbience : MonoBehaviour
    {
        [Range(0f, 1f)] public float birdsVolume = 0.14f;
        [Range(0f, 1f)] public float leavesVolume = 0.11f;
        [Range(0f, 1f)] public float windVolume = 0.45f;
        [Range(0f, 1f)] public float streetHumVolume = 0.09f;
        [Tooltip("Stage 13h: the storm level where the storm part begins (view 3 starts at 0.5): the wind rises only after it, the street hum is gone by it.")]
        [Range(0f, 1f)] public float stormPartFrom = 0.47f;

        AudioSource _birds, _leaves, _wind, _hum;
        float _master, _k;
        const int Rate = 22050;

        AudioSource Src(string n, AudioClip c)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = c; s.loop = true; s.spatialBlend = 0f; s.playOnAwake = false; s.volume = 0f; s.priority = 80;
            return s;
        }

        public void StartCalm(float fadeIn)
        {
            if (_birds == null) _birds = Src("Intro birds", MakeBirds());
            if (_leaves == null) _leaves = Src("Intro leaves", MakeLeaves());
            if (_wind == null) _wind = Src("Intro wind", MakeWind());
            if (_hum == null) _hum = Src("Intro street hum", MakeStreetHum());
            _birds.Play(); _leaves.Play(); _wind.Play(); _hum.Play();
            _k = 0f;
            StopAllCoroutines();
            StartCoroutine(RampMaster(1f, fadeIn));
        }

        /// <summary>The storm level now (0 calm .. 1 storm); the volumes follow it.</summary>
        public void SetStorm(float k) { _k = Mathf.Clamp01(k); }

        public void FadeOutAll(float seconds) { StopAllCoroutines(); StartCoroutine(RampMaster(0f, seconds, true)); }

        void Update()
        {
            if (_birds == null) return;
            float birds = Mathf.Clamp01(1f - _k / 0.55f);                     // fewer and fewer birds, gone at about half way
            float leaves = 1f + 1.4f * Mathf.SmoothStep(0f, 1f, _k);         // the breeze in the leaves grows
            float wind = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stormPartFrom, 1f, _k));   // Stage 13h: storm part only
            float hum = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stormPartFrom * 0.45f, stormPartFrom, _k));   // calm part only
            _birds.volume = birdsVolume * birds * birds * _master;
            _leaves.volume = leavesVolume * leaves * _master;
            _wind.volume = windVolume * wind * _master;
            _hum.volume = streetHumVolume * hum * _master;
            _wind.pitch = Mathf.Lerp(0.85f, 1.12f, _k);                     // a deeper breeze becomes a howl
        }

        IEnumerator RampMaster(float to, float seconds, bool stop = false)
        {
            float from = _master;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { _master = Mathf.Lerp(from, to, t / seconds); yield return null; }
            _master = to;
            if (stop && to <= 0f) foreach (var s in new[] { _birds, _leaves, _wind, _hum }) if (s != null) s.Stop();
        }

        // ---- generated clips --------------------------------------------------------------------
        /// <summary>12 s of scattered small birds: groups of 2-6 quick chirps (rising/falling whistles) at random times.</summary>
        static AudioClip MakeBirds()
        {
            int n = Rate * 12; var d = new float[n]; var rnd = new System.Random(21);
            float t0 = 0.3f;
            while (t0 < 11.2f)
            {
                int chirps = rnd.Next(2, 7); float f0 = 2600f + (float)rnd.NextDouble() * 2200f; float sweep = ((float)rnd.NextDouble() - 0.4f) * 2500f;
                float len = 0.05f + (float)rnd.NextDouble() * 0.07f, gap = 0.04f + (float)rnd.NextDouble() * 0.08f;
                float amp = 0.25f + (float)rnd.NextDouble() * 0.35f;
                for (int c = 0; c < chirps; c++)
                {
                    int a = (int)((t0 + c * (len + gap)) * Rate), m = (int)(len * Rate); double ph = 0;
                    for (int i = 0; i < m && a + i < n; i++)
                    {
                        float u = i / (float)m;
                        float f = f0 + sweep * u + Mathf.Sin(u * 40f) * 120f;
                        ph += 2.0 * Mathf.PI * f / Rate;
                        float env = Mathf.Sin(u * Mathf.PI);
                        d[a + i] += (float)(System.Math.Sin(ph) + 0.25 * System.Math.Sin(2 * ph)) * env * env * amp;
                    }
                }
                t0 += chirps * (len + gap) + 0.5f + (float)rnd.NextDouble() * 1.6f;
            }
            return Clip("Intro birds", d, 0.02f);
        }

        /// <summary>Leaves in a light breeze: soft filtered noise with slow gusts (seamless 10 s loop).</summary>
        static AudioClip MakeLeaves()
        {
            int n = Rate * 10; var d = new float[n]; var rnd = new System.Random(8); float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += (x - lp) * 0.35f; hp = lp - prev; prev = lp;                    // a band of rustle: no rumble, no hiss
                float gust = 0.45f + 0.35f * Mathf.Sin(2f * Mathf.PI * t / 10f) + 0.2f * Mathf.Sin(2f * Mathf.PI * t * 3f / 10f + 1.3f);
                float crackle = rnd.NextDouble() < 0.002 ? 1.6f : 1f;
                d[i] = hp * gust * crackle * 1.4f;
            }
            return Clip("Intro leaves", d, 0.15f);
        }

        /// <summary>A rising, howling wind: dark filtered noise with slow swells (seamless 8 s loop).</summary>
        static AudioClip MakeWind()
        {
            int n = Rate * 8; var d = new float[n]; var rnd = new System.Random(3); float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 8f * 2f);
                lp += ((float)(rnd.NextDouble() * 2.0 - 1.0) - lp) * (0.03f + 0.04f * swell);
                lp2 += (lp - lp2) * 0.2f;
                d[i] = lp2 * swell * 5f;
            }
            return Clip("Intro wind", d, 0.2f);
        }

        /// <summary>
        /// Stage 13h: a soft distant street hum (14 s seamless loop): a low, even traffic rumble from far away with slow
        /// swells, and now and then a car passing a few streets off (a gentle rise of rumble and tyre hiss, never close).
        /// </summary>
        static AudioClip MakeStreetHum()
        {
            int n = Rate * 14; var d = new float[n]; var rnd = new System.Random(5);
            float lp = 0f, lp2 = 0f, band = 0f;
            float[] passAt = { 2.6f, 6.9f, 11.2f }, passW = { 1.6f, 1.3f, 1.8f }, passAmp = { 0.8f, 0.55f, 0.7f };   // inside the loop, not at its ends
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.02f; lp2 += (lp - lp2) * 0.05f;                 // deep, far-off rumble
                band += (white - band) * 0.12f; float hiss = band - lp;                // soft tyre hiss (above the rumble)
                float pass = 0f;
                for (int c = 0; c < passAt.Length; c++) { float x = (t - passAt[c]) / passW[c]; pass += passAmp[c] * Mathf.Exp(-x * x); }
                float swell = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * t / 14f);      // a whole cycle in 14 s: no jump at the loop
                d[i] = lp2 * 6f * swell * (1f + 0.6f * pass) + hiss * 0.12f * pass;
            }
            return Clip("Intro street hum", d, 0.3f);
        }

        /// <summary>Normalises, cross-fades the ends (seamless loop) and makes the clip.</summary>
        static AudioClip Clip(string name, float[] d, float fadeSeconds)
        {
            float max = 0.0001f; foreach (var v in d) max = Mathf.Max(max, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] = d[i] / max * 0.8f;
            int f = Mathf.Min(d.Length / 4, (int)(fadeSeconds * Rate));
            for (int i = 0; i < f; i++) { float w = i / (float)f; float a = d[i], b = d[d.Length - f + i]; d[i] = a * w + b * (1f - w); }
            var trimmed = new float[d.Length - f]; System.Array.Copy(d, 0, trimmed, 0, trimmed.Length);
            var c = AudioClip.Create(name, trimmed.Length, 1, Rate, false); c.SetData(trimmed, 0);
            return c;
        }
    }
}
