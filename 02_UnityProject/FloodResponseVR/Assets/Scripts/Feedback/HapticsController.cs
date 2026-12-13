using UnityEngine;
#if XRI_PRESENT
using UnityEngine.XR.Interaction.Toolkit;
#endif

namespace FloodResponse.Feedback
{
    /// <summary>Optional controller vibration. Silently does nothing on desktop or if no XR controller is found.</summary>
    public static class HapticsController
    {
        public static bool Enabled = true;

        public static void Pulse(Transform interactor, float amplitude, float seconds)
        {
            if (!Enabled || interactor == null) return;
#if XRI_PRESENT
            var controller = interactor.GetComponentInParent<XRBaseController>();
            if (controller != null) controller.SendHapticImpulse(Mathf.Clamp01(amplitude), seconds);
#endif
        }
    }
}
