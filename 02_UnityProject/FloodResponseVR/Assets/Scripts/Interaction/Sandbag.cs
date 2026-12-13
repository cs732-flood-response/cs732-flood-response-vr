using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>One of the six sandbags on the pile (4 filled, 1 torn, 1 empty). Only filled bags are accepted in a doorway slot.</summary>
    public class Sandbag : GrabbableItem
    {
        public SandbagState state = SandbagState.Filled;
        [Tooltip("Torn bag only: sand trickling from the tear (always on, so the bag can be spotted on the pile).")]
        public ParticleSystem sandTrickle;
        float _spillUntil, _trickleRate;

        public string Label
        {
            get
            {
                switch (state)
                {
                    case SandbagState.Filled: return "SANDBAG\n20 kg  OK";
                    case SandbagState.Torn:   return "SANDBAG\nTORN";
                    default:                  return "SANDBAG\nEMPTY";
                }
            }
        }

        protected override void Awake()
        {
            base.Awake();
            displayName = "Sandbag (" + state + ")";
            if (sandTrickle != null) _trickleRate = sandTrickle.emission.rateOverTimeMultiplier;
        }

        /// <summary>Tried in a gap: sand pours out of the tear for a few seconds.</summary>
        public void SpillSand(float seconds)
        {
            if (sandTrickle == null) return;
            _spillUntil = Time.time + seconds;
            var em = sandTrickle.emission; em.rateOverTimeMultiplier = _trickleRate * 8f;
            sandTrickle.Emit(40);
        }

        void Update()
        {
            if (sandTrickle == null || _spillUntil <= 0f || Time.time < _spillUntil) return;
            _spillUntil = 0f;
            var em = sandTrickle.emission; em.rateOverTimeMultiplier = _trickleRate;
        }

        /// <summary>
        /// VR: a bag let go near a gap (not exactly in the socket) snaps into the nearest open gap. Waits two frames so a
        /// bag dropped into the socket is handled by the socket first. Desktop drops are handled by the desktop rig.
        /// </summary>
        public override void NotifyReleased(Transform by)
        {
            base.NotifyReleased(by);
            if (PlayerReference.IsVR && isActiveAndEnabled) StartCoroutine(SnapAfterRelease());
        }

        System.Collections.IEnumerator SnapAfterRelease()
        {
            yield return null; yield return null;
            if (!IsHeld && !IsSocketed) BarrierGap.TrySnapNearest(this);
        }
    }
}
