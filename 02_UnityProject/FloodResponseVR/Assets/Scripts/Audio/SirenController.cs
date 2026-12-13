using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Audio
{
    /// <summary>
    /// Orange beacon lights on the Civil Defense vehicle plus the siren loop while the alert is active. Pulse is slow
    /// (1 Hz) and the siren is quiet for comfort.
    /// Stage 10h (playtest: the siren stopped while the player was still at the table and never changed with distance):
    /// it sounds from START until the power is cut (Task 3 done), so the player hears it fade while walking to the
    /// shop; 3D with a natural fall-off - full within fullWithin, about half at twice that, silent by silentBeyond.
    /// </summary>
    public class SirenController : MonoBehaviour
    {
        public Light[] beaconLights;
        public float pulseHz = 1f;
        public float maxIntensity = 1.6f;
        [Header("Siren sound (3D)")]
        [Range(0f, 1f)] public float volume = 0.35f;
        [Tooltip("Full volume within this distance (metres).")]
        public float fullWithin = 4f;
        [Tooltip("Silent beyond this distance (metres).")]
        public float silentBeyond = 60f;
        AudioSource _loop;
        bool _active;

        void Start()
        {
            var mm = MissionManager.Instance;
            if (mm != null) { mm.PhaseChanged += OnPhase; mm.MissionRestarted += () => SetActive(false); }
            SetActive(false);
        }

        void OnPhase(MissionPhase p)
        {
            // on from START (Stage 13: straight into the hazard choice), while the power is being cut; off once it is cut
            if (p == MissionPhase.Assess) SetActive(true);
            else if (p != MissionPhase.Assess && p != MissionPhase.IsolatePower) SetActive(false);
        }

        public void SetActive(bool on)
        {
            _active = on;
            if (on && _loop == null)
            {
                _loop = AudioManager.AttachLoop(AudioCue.SirenLoop, gameObject, volume, silentBeyond);
                if (_loop != null) AudioManager.MakeNaturalRolloff(_loop, fullWithin, silentBeyond);
            }
            if (_loop != null) { if (on && !_loop.isPlaying) _loop.Play(); else if (!on) _loop.Stop(); }
            foreach (var l in beaconLights) if (l != null) l.enabled = on;
        }

        void Update()
        {
            if (!_active) return;
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseHz * Mathf.PI * 2f);
            foreach (var l in beaconLights) if (l != null) l.intensity = Mathf.Lerp(0.4f, maxIntensity, k);
        }
    }
}
