#if XRI_PRESENT
using FloodResponse.Interaction;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace FloodResponse.XR
{
    /// <summary>Validates whatever is placed in the XRSocketInteractor; wrong sandbags are pushed back out.</summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    public class XRISocketBridge : MonoBehaviour
    {
        public BarrierGap socket;
        XRSocketInteractor _xrSocket;
        void Awake()
        {
            _xrSocket = GetComponent<XRSocketInteractor>(); if (socket == null) socket = GetComponentInParent<BarrierGap>();
        }
        // Stage 11d: the scene builder adds the socket switched off (switched on and off in the editor before its own Awake,
        // it threw "routine is null"); in play every Awake has run by Start, so it is switched on here
        void Start() { if (_xrSocket != null && !_xrSocket.enabled) _xrSocket.enabled = true; }
        void OnEnable()
        {
            _xrSocket.selectEntered.AddListener(OnPlaced);
            if (Core.MissionManager.Instance != null) Core.MissionManager.Instance.MissionRestarted += ReleaseAll;
        }
        void OnDisable()
        {
            _xrSocket.selectEntered.RemoveListener(OnPlaced);
            if (Core.MissionManager.Instance != null) Core.MissionManager.Instance.MissionRestarted -= ReleaseAll;
        }
        void ReleaseAll()
        {
            if (_xrSocket.interactionManager == null) return;
            foreach (var sel in new System.Collections.Generic.List<IXRSelectInteractable>(_xrSocket.interactablesSelected))
                _xrSocket.interactionManager.SelectExit(_xrSocket, sel);
        }
        void OnPlaced(SelectEnterEventArgs args)
        {
            var item = args.interactableObject.transform.GetComponent<GrabbableItem>();
            if (item == null || socket == null) return;
            if (!socket.TryPlace(item))
                StartCoroutine(EjectNextFrame(args.interactableObject));
        }
        System.Collections.IEnumerator EjectNextFrame(IXRSelectInteractable interactable)
        {
            yield return null;
            if (_xrSocket.interactionManager != null && _xrSocket.IsSelecting(interactable))
                _xrSocket.interactionManager.SelectExit(_xrSocket, interactable);
            _xrSocket.socketActive = false;
            var rb = interactable.transform.GetComponent<Rigidbody>();
            if (rb != null) rb.AddForce(_xrSocket.transform.forward * -1.5f + Vector3.up * 0.5f, ForceMode.VelocityChange);
            yield return new WaitForSeconds(1.5f);
            _xrSocket.socketActive = true;
        }
    }
}
#endif
