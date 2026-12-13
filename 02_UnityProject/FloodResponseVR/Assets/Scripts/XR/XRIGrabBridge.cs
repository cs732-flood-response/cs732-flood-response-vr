#if XRI_PRESENT
using FloodResponse.Interaction;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace FloodResponse.XR
{
    /// <summary>Forwards XRGrabInteractable events to GrabbableItem.</summary>
    [RequireComponent(typeof(XRGrabInteractable), typeof(GrabbableItem))]
    public class XRIGrabBridge : MonoBehaviour
    {
        XRGrabInteractable _grab; GrabbableItem _item;
        void Awake() { _grab = GetComponent<XRGrabInteractable>(); _item = GetComponent<GrabbableItem>(); }
        void OnEnable() { _grab.selectEntered.AddListener(OnGrab); _grab.selectExited.AddListener(OnRelease); }
        void OnDisable() { _grab.selectEntered.RemoveListener(OnGrab); _grab.selectExited.RemoveListener(OnRelease); }
        void OnGrab(SelectEnterEventArgs a) { if (!(a.interactorObject is XRSocketInteractor)) _item.NotifyGrabbed(a.interactorObject.transform); }
        void OnRelease(SelectExitEventArgs a) { if (!(a.interactorObject is XRSocketInteractor)) _item.NotifyReleased(a.interactorObject.transform); }
    }
}
#endif
