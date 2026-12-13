using System.Collections.Generic;
using UnityEngine;

namespace FloodResponse.Audio
{
    public enum AudioCue { UiClick, Success, Error, SandbagThud, BreakerClick, GateSlide, MissionComplete, SirenLoop, RainLoop, Thunder }

    /// <summary>
    /// Spatial audio: one-shot cues are played at the world position of the object that caused them
    /// (spatialBlend = 1) and loops (vehicle siren, rain) are attached to scene objects.
    /// Clips are generated procedurally by tools/generate_audio.py and live in Resources/Audio.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Range(0f, 1f)] public float masterVolume = 0.9f;
        readonly Dictionary<AudioCue, AudioClip> _clips = new Dictionary<AudioCue, AudioClip>();
        readonly List<AudioSource> _pool = new List<AudioSource>();

        static readonly Dictionary<AudioCue, string> ClipNames = new Dictionary<AudioCue, string>
        {
            { AudioCue.UiClick, "ui_click" }, { AudioCue.Success, "success_chime" }, { AudioCue.Error, "error_buzz" },
            { AudioCue.SandbagThud, "sandbag_thud" }, { AudioCue.BreakerClick, "breaker_click" }, { AudioCue.GateSlide, "gate_slide" },
            { AudioCue.MissionComplete, "mission_complete" }, { AudioCue.SirenLoop, "siren_loop" },
            { AudioCue.RainLoop, "rain_loop" }, { AudioCue.Thunder, "thunder" }
        };

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            foreach (var kv in ClipNames)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + kv.Value);
                if (clip != null) _clips[kv.Key] = clip;
                else Debug.LogWarning("[Audio] Missing clip Resources/Audio/" + kv.Value + " - run tools/generate_audio.py");
            }
        }

        public static void Play(AudioCue cue, Vector3 position, float volume = 1f)
        {
            if (Instance == null) return;
            Instance.PlayInternal(cue, position, volume);
        }

        /// <summary>Attach a looping spatial source to a scene object (alarm panel, air vents...).</summary>
        public static AudioSource AttachLoop(AudioCue cue, GameObject target, float volume = 0.5f, float maxDistance = 12f)
        {
            if (Instance == null || !Instance._clips.TryGetValue(cue, out var clip)) return null;
            var src = target.AddComponent<AudioSource>();
            src.clip = clip; src.loop = true; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f; src.maxDistance = maxDistance; src.volume = volume * Instance.masterVolume; src.playOnAwake = false;
            src.dopplerLevel = 0f;                                     // Stage 10h: no pitch wobble when the head moves
            src.Play();
            return src;
        }

        /// <summary>
        /// Stage 10h: a natural distance fall-off for a 3D source: full volume within 'full' metres, then like a real sound
        /// (half the volume at twice the distance), smoothly down to silence at 'silent' metres.
        /// </summary>
        public static void MakeNaturalRolloff(AudioSource src, float full, float silent)
        {
            if (src == null) return;
            full = Mathf.Max(0.5f, full); silent = Mathf.Max(full + 1f, silent);
            src.spatialBlend = 1f; src.dopplerLevel = 0f;
            src.minDistance = full; src.maxDistance = silent;
            src.rolloffMode = AudioRolloffMode.Custom;
            var keys = new List<Keyframe>();
            const int n = 24;
            for (int i = 0; i <= n; i++)
            {
                float x = i / (float)n, d = x * silent;                // the curve's x is the distance / maxDistance
                float v = d <= full ? 1f : full / d;
                v *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(silent * 0.6f, silent, d));
                keys.Add(new Keyframe(x, v));
            }
            var curve = new AnimationCurve(keys.ToArray());
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
        }

        /// <summary>
        /// Stage 10h: a one-shot clip at a world position with a set range (AudioSource.PlayClipAtPoint uses Unity's
        /// default 500 m range, so a "nearby" sound was heard almost anywhere in the street).
        /// </summary>
        public static void PlayClipAt(AudioClip clip, Vector3 position, float volume, float full = 2f, float silent = 30f)
        {
            if (clip == null) return;
            var go = new GameObject("One-shot (" + clip.name + ")");
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip; src.playOnAwake = false; src.loop = false;
            src.volume = volume * (Instance != null ? Instance.masterVolume : 1f);
            MakeNaturalRolloff(src, full, silent);
            src.Play();
            Destroy(go, clip.length + 0.2f);
        }

        /// <summary>A looping background sound heard the same everywhere (not positional), e.g. the steady rain.</summary>
        public static AudioSource AttachAmbientLoop(AudioCue cue, GameObject target, float volume)
        {
            if (Instance == null || !Instance._clips.TryGetValue(cue, out var clip)) return null;
            var src = target.AddComponent<AudioSource>();
            src.clip = clip; src.loop = true; src.spatialBlend = 0f; src.playOnAwake = false;
            src.volume = volume * Instance.masterVolume; src.priority = 64;
            src.Play();
            return src;
        }

        /// <summary>A one-shot heard the same everywhere (not positional), e.g. distant thunder. pitch below 1 = deeper, further away.</summary>
        public static void PlayAmbient(AudioCue cue, float volume, float pitch = 1f)
        {
            if (Instance == null || !Instance._clips.TryGetValue(cue, out var clip)) return;
            if (Instance._ambient == null)
            {
                var go = new GameObject("Ambient one-shots"); go.transform.SetParent(Instance.transform);
                Instance._ambient = go.AddComponent<AudioSource>();
                Instance._ambient.spatialBlend = 0f; Instance._ambient.playOnAwake = false;
            }
            Instance._ambient.pitch = pitch;
            Instance._ambient.PlayOneShot(clip, volume * Instance.masterVolume);
        }
        AudioSource _ambient;

        /// <summary>Stage 13h: the source that plays the ambient one-shots (the thunder); null until the first one. The intro
        /// keeps only this one audible from the audio object (not the rain loop on the same object).</summary>
        public static AudioSource AmbientOneShots => Instance != null ? Instance._ambient : null;

        void PlayInternal(AudioCue cue, Vector3 position, float volume)
        {
            if (!_clips.TryGetValue(cue, out var clip)) return;
            AudioSource src = null;
            foreach (var s in _pool) if (!s.isPlaying) { src = s; break; }
            if (src == null)
            {
                var go = new GameObject("SFX");
                go.transform.SetParent(transform);
                src = go.AddComponent<AudioSource>();
                src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 0.5f; src.maxDistance = 15f;
                src.dopplerLevel = 0f;
                _pool.Add(src);
            }
            src.transform.position = position;
            src.volume = volume * masterVolume;
            src.PlayOneShot(clip);
        }
    }
}
