#if XRI_PRESENT
using FloodResponse.Interaction;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace FloodResponse.XR
{
    /// <summary>
    /// Physical lever: while the handle is selected, the pull progress follows the controller's position
    /// along the lever's pull axis (world up -> down). Letting go early returns the lever to rest.
    /// </summary>
    [RequireComponent(typeof(XRBaseInteractable), typeof(BreakerSwitch))]
    public class XRILeverBridge : MonoBehaviour
    {
        public float pullDistance = 0.25f;
        XRBaseInteractable _xri; BreakerSwitch _lever; Transform _hand; Vector3 _startHand;
        void Awake() { _xri = GetComponent<XRBaseInteractable>(); _lever = GetComponent<BreakerSwitch>(); }
        void OnEnable() { _xri.selectEntered.AddListener(OnGrab); _xri.selectExited.AddListener(OnRelease); _xri.hoverEntered.AddListener(a => _lever.SetHighlighted(true)); _xri.hoverExited.AddListener(a => _lever.SetHighlighted(false)); }
        void OnDisable() { _xri.selectEntered.RemoveListener(OnGrab); _xri.selectExited.RemoveListener(OnRelease); }
        void OnGrab(SelectEnterEventArgs a) { if (!_lever.CanInteract) return; _hand = a.interactorObject.transform; _startHand = _hand.position; }
        void OnRelease(SelectExitEventArgs a) { _hand = null; _lever.ReleaseWithoutEngage(); }
        void Update()
        {
            if (_hand == null) return;
            // Pulling the handle down (or towards the player) increases progress.
            Vector3 delta = _hand.position - _startHand;
            float pulled = Vector3.Dot(delta, _lever.PullDirection) + Vector3.Dot(delta, Vector3.down) * 0.5f;
            _lever.SetPullProgress(pulled / pullDistance);
            Feedback.HapticsController.Pulse(_hand, 0.05f + 0.2f * _lever.Progress, 0.02f);
            if (_lever.Engaged) _hand = null;
        }
    }
}
#endif
