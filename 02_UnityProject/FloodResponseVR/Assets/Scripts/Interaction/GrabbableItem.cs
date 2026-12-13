using UnityEngine;
using UnityEngine.Events;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Rig-independent grabbable object. In VR the XRIGrabBridge forwards XRGrabInteractable events here;
    /// in desktop mode the DesktopInteractor parents the item to a hold point.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class GrabbableItem : MonoBehaviour
    {
        public string displayName = "Item";
        public UnityEvent onGrabbed = new UnityEvent();
        public UnityEvent onReleased = new UnityEvent();

        public bool IsHeld { get; private set; }
        public bool IsSocketed { get; set; }
        public Rigidbody Body { get; private set; }

        Vector3 _spawnPos;
        Quaternion _spawnRot;

        protected virtual void Awake()
        {
            Body = GetComponent<Rigidbody>();
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
            var mm = Core.MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += ResetToSpawn;
        }

        public virtual void NotifyGrabbed(Transform by)
        {
            IsHeld = true;
            IsSocketed = false;
            onGrabbed?.Invoke();
            Audio.AudioManager.Play(Audio.AudioCue.UiClick, transform.position, 0.5f);
            Feedback.HapticsController.Pulse(by, 0.4f, 0.08f);
        }

        public virtual void NotifyReleased(Transform by)
        {
            IsHeld = false;
            onReleased?.Invoke();
        }

        public void ResetToSpawn()
        {
            IsHeld = false;
            IsSocketed = false;
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(_spawnPos, _spawnRot);
            if (Body != null)
            {
                Body.isKinematic = false;
#if UNITY_6000_0_OR_NEWER
                Body.linearVelocity = Vector3.zero;
#else
                Body.velocity = Vector3.zero;
#endif
                Body.angularVelocity = Vector3.zero;
            }
        }
    }
}
