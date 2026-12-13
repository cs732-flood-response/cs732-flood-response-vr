#if XRI_PRESENT
using FloodResponse.Interaction;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace FloodResponse.XR
{
    /// <summary>Forwards XRSimpleInteractable select/hover events to our rig-independent IInteractable.</summary>
    [RequireComponent(typeof(XRBaseInteractable))]
    public class XRIInteractableBridge : MonoBehaviour
    {
        XRBaseInteractable _xri;
        IInteractable _target;

        void Awake()
        {
            _xri = GetComponent<XRBaseInteractable>();
            _target = GetComponent<IInteractable>();
        }
        void OnEnable()
        {
            _xri.selectEntered.AddListener(OnSelect);
            _xri.hoverEntered.AddListener(OnHoverEnter);
            _xri.hoverExited.AddListener(OnHoverExit);
        }
        void OnDisable()
        {
            _xri.selectEntered.RemoveListener(OnSelect);
            _xri.hoverEntered.RemoveListener(OnHoverEnter);
            _xri.hoverExited.RemoveListener(OnHoverExit);
        }
        void OnSelect(SelectEnterEventArgs args)
        {
            if (_target == null) return;
            _target.Interact(new InteractionContext { Interactor = args.interactorObject.transform, IsVR = true });
        }
        void OnHoverEnter(HoverEnterEventArgs args) => _target?.SetHighlighted(true);
        void OnHoverExit(HoverExitEventArgs args) => _target?.SetHighlighted(false);
    }
}
#endif
