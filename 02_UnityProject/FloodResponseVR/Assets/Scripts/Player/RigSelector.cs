using System.Collections;
using FloodResponse.Core;
using UnityEngine;
using UnityEngine.XR;

namespace FloodResponse.Player
{
    /// <summary>
    /// Enables the XR rig when a headset is active, otherwise the desktop test rig. This gives the team a
    /// documented alternative when headset deployment is blocked (editor / PC demo).
    /// </summary>
    public class RigSelector : MonoBehaviour
    {
        public GameObject xrRig;
        public GameObject desktopRig;
        public Transform xrHead;          // Main Camera inside the XR Origin
        public float detectSeconds = 1.0f;
        public bool forceDesktop;

        /// <summary>Stage 12b: true once the rig (XR or desktop) is chosen and registered (the intro waits for it).</summary>
        public static bool Ready { get; private set; }

        void Awake() { Ready = false; }

        IEnumerator Start()
        {
            // The XR rig stays active while we detect the device so that the XR Interaction Manager inside it
            // exists before interactables register themselves. Only the desktop rig starts disabled.
            if (desktopRig != null) desktopRig.SetActive(false);
            if (xrRig != null)
            {
                var head0 = xrHead != null ? xrHead : xrRig.transform;
                PlayerReference.Register(xrRig.transform, head0, true);
            }

            float t = 0f; bool xr = false;
            while (t < detectSeconds)
            {
                if (!forceDesktop && XRSettings.isDeviceActive && xrRig != null) { xr = true; break; }
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            if (xr)
            {
                var head = xrHead != null ? xrHead : (xrRig.GetComponentInChildren<Camera>() != null ? xrRig.GetComponentInChildren<Camera>().transform : xrRig.transform);
                PlayerReference.Register(xrRig.transform, head, true);
                Debug.Log("[Rig] XR device active - using XR Origin.");
            }
            else if (desktopRig != null)
            {
                if (xrRig != null) xrRig.SetActive(false);
                desktopRig.SetActive(true);
                var cam = desktopRig.GetComponentInChildren<Camera>();
                PlayerReference.Register(desktopRig.transform, cam != null ? cam.transform : desktopRig.transform, false);
                Debug.Log("[Rig] No XR device - using desktop test rig.");
            }
            Ready = true;
        }
    }
}
