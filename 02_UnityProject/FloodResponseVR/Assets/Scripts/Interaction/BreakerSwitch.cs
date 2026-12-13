using UnityEngine;
using UnityEngine.Events;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// A large breaker handle (A/B/C) on the distribution board. In VR the XRILeverBridge drives
    /// SetPullProgress from the controller while held; in desktop mode a click flips it with an animation.
    /// </summary>
    public class BreakerSwitch : InteractableBase
    {
        public char breakerId = 'A';
        public Transform handlePivot;
        public float restAngle = 0f;
        public float engagedAngle = 60f;
        [Range(0.5f, 1f)] public float engageThreshold = 0.85f;
        public UnityEvent<char> onSwitchedOff = new UnityEvent<char>();

        /// <summary>World-space direction the handle must be pulled (down and towards the volunteer).</summary>
        public Vector3 PullDirection => handlePivot != null && handlePivot.parent != null ? -handlePivot.parent.right : -transform.right;

        public bool Engaged { get; private set; }
        public float Progress { get; private set; }
        bool _animating;

        protected override void Awake()
        {
            base.Awake();
            prompt = "Switch OFF breaker " + breakerId;
            if (handlePivot == null) handlePivot = transform;
            ApplyVisual();
            var mm = Core.MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += ResetSwitch;
        }

        public void ResetSwitch()
        {
            Engaged = false; Progress = 0f; _animating = false;
            ApplyVisual();
        }

        public void SetPullProgress(float progress)
        {
            if (Engaged) return;
            Progress = Mathf.Clamp01(progress);
            ApplyVisual();
            if (Progress >= engageThreshold) Engage();
        }

        public void ReleaseWithoutEngage()
        {
            if (Engaged) return;
            Progress = 0f;
            ApplyVisual();
        }

        protected override void OnInteract(InteractionContext context)
        {
            if (Engaged || _animating) return;
            if (context.IsVR) return; // in VR the handle must be physically pulled
            StartCoroutine(AnimatePull());
        }

        System.Collections.IEnumerator AnimatePull()
        {
            _animating = true;
            float t = 0f;
            while (t < 1f) { t += Time.deltaTime * 2.5f; Progress = Mathf.Clamp01(t); ApplyVisual(); yield return null; }
            _animating = false;
            Engage();
        }

        void Engage()
        {
            Engaged = true; Progress = 1f;
            ApplyVisual();
            Audio.AudioManager.Play(Audio.AudioCue.BreakerClick, transform.position);
            onSwitchedOff?.Invoke(breakerId);
        }

        void ApplyVisual()
        {
            if (handlePivot == null) return;
            handlePivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(restAngle, engagedAngle, Progress));
        }
    }
}
