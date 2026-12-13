using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Audio
{
    /// <summary>
    /// Rain loop, occasional distant thunder, and the slowly rising street water plane. The water level is
    /// purely visual (no physics on the player) and rises with mission time to communicate urgency.
    /// </summary>
    public class WeatherController : MonoBehaviour
    {
        public Transform waterPlane;
        [Tooltip("World height of the street surface; water levels are added to it.")]
        public float baseHeight = 0f;
        public float startLevel = 0.05f;
        public float endLevel = 0.32f;
        [Tooltip("Stage 10h: the level (above the street) reached at kerbTime - just under the raised pavements, so they and the " +
                 "lots stay dry until then and flood only after it. Below 0: a plain rise from startLevel to endLevel.")]
        public float kerbLevel = -1f;
        [Tooltip("Share of the time limit when the water reaches kerbLevel (0.5 of 20 min = minute 10).")]
        [Range(0.05f, 0.95f)] public float kerbTime = 0.5f;
        public float thunderMinSeconds = 25f;
        public float thunderMaxSeconds = 55f;
        [Header("Volumes (rain stays under SANAD's alerts, the clicks and the sparks)")]
        [Range(0f, 1f)] public float rainVolume = 0.3f;
        [Range(0f, 1f)] public float thunderVolume = 0.45f;

        float _nextThunder;

        /// <summary>Stage 12b: no thunder during the calm-day intro (it plays its own); the next roll comes 12+ s after.</summary>
        public static bool Paused;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Paused = false; }

        void Start()
        {
            // steady rain everywhere: not positional (the old 3D loop sat at the world origin, 200+ m from the street)
            AudioManager.AttachAmbientLoop(AudioCue.RainLoop, gameObject, rainVolume);
            _nextThunder = Time.time + Random.Range(10f, 20f);
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += () => SetLevel(startLevel);
            SetLevel(startLevel);
        }

        void Update()
        {
            var mm = MissionManager.Instance;
            if (mm != null && waterPlane != null)
            {
                float t = mm.timeLimitSeconds > 0 ? Mathf.Clamp01(mm.State.ElapsedSeconds / mm.timeLimitSeconds) : 0f;
                if (mm.State.Phase == MissionPhase.Complete) t = Mathf.Min(t, 0.6f);
                SetLevel(LevelAt(t));
            }
            if (Paused) _nextThunder = Mathf.Max(_nextThunder, Time.time + 12f);
            else if (Time.time >= _nextThunder)
            {
                // distant thunder: not positional (the old one played 25+ m away from sources that carry only 15 m);
                // a slightly lower pitch makes it sound further away and varies each roll
                AudioManager.PlayAmbient(AudioCue.Thunder, thunderVolume * Random.Range(0.75f, 1f), Random.Range(0.8f, 0.95f));
                _nextThunder = Time.time + Random.Range(thunderMinSeconds, thunderMaxSeconds);
            }
        }

        /// <summary>
        /// Water level above the street at time fraction t (0..1): startLevel -> kerbLevel by kerbTime (in the street only,
        /// the pavements stay dry), then kerbLevel -> endLevel (over the pavements and lots).
        /// </summary>
        public float LevelAt(float t)
        {
            t = Mathf.Clamp01(t);
            if (kerbLevel < 0f) return Mathf.Lerp(startLevel, endLevel, t);
            return t <= kerbTime ? Mathf.Lerp(startLevel, kerbLevel, t / kerbTime)
                                 : Mathf.Lerp(kerbLevel, endLevel, (t - kerbTime) / (1f - kerbTime));
        }

        void SetLevel(float y)
        {
            if (waterPlane == null) return;
            var p = waterPlane.position; p.y = baseHeight + y; waterPlane.position = p;
        }
    }
}
