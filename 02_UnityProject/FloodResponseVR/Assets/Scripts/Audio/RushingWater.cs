using UnityEngine;

namespace FloodResponse.Audio
{
    /// <summary>
    /// The roar of the fast current around the stalled car: a positional loop, strong near the water (full within
    /// minDistance) and gone by maxDistance. The sound is generated in code (no audio file): filtered noise, a deep rumble
    /// plus a rushing hiss, with a slow surge; 4 s, looping seamlessly.
    /// </summary>
    public class RushingWater : MonoBehaviour
    {
        [Range(0f, 1f)] public float volume = 0.7f;
        public float minDistance = 4f;
        public float maxDistance = 28f;

        AudioSource _src;

        void Start()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.clip = MakeClip(17, 6f, 0.45f, "Rushing water (generated)"); _src.loop = true; _src.playOnAwake = false;
            _src.spatialBlend = 1f; _src.rolloffMode = AudioRolloffMode.Linear; _src.dopplerLevel = 0f;
            _src.minDistance = minDistance; _src.maxDistance = maxDistance;
            float master = AudioManager.Instance != null ? AudioManager.Instance.masterVolume : 1f;
            _src.volume = volume * master;
            _src.time = Random.Range(0f, 3.5f);
            _src.Play();
        }

        /// <summary>Stage 13h: the intro hides the current for a while (which stops its sound); the roar starts again with it.</summary>
        void OnEnable()
        {
            if (_src != null && !_src.isPlaying) _src.Play();
        }

        /// <summary>
        /// 4 s seamless water loop from filtered noise. rumble: weight of the deep part (6 = river roar), hiss: weight of the
        /// splashing part (a small pour is mostly hiss). Also used by EntranceInflow for the water pouring over the gaps.
        /// </summary>
        public static AudioClip MakeClip(int seed, float rumble, float hiss, string name)
        {
            const int rate = 44100, n = rate * 4, fade = rate / 4;
            var raw = new float[n + fade];
            var rnd = new System.Random(seed);
            float low = 0f, low2 = 0f, mid = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float white = (float)(rnd.NextDouble() * 2.0 - 1.0);
                low += 0.02f * (white - low);                                    // deep rumble
                low2 += 0.02f * (low - low2);
                mid += 0.3f * (white - mid);                                     // rushing hiss (band above the rumble)
                float t = i / (float)rate;
                // slow surges: whole numbers of cycles in 4 s, so the loop has no jump
                float surge = 0.75f + 0.15f * Mathf.Sin(2f * Mathf.PI * 0.25f * t) + 0.1f * Mathf.Sin(2f * Mathf.PI * 1.5f * t + 1.3f);
                raw[i] = (rumble * low2 + hiss * (mid - low)) * surge;
            }
            // crossfade the extra tail into the start: seamless loop
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = raw[n + i] * (1f - w) + raw[i] * w;
            }
            float peak = 0.001f;
            foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
            for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.9f;
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
