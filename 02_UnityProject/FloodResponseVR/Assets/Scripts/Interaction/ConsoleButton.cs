using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>A physical 3D push button. Plays a press animation and a click sound; logic is wired through onInteracted.</summary>
    public class ConsoleButton : InteractableBase
    {
        [SerializeField] float pressDepth = 0.015f;
        [SerializeField] float pressSeconds = 0.12f;
        Vector3 _restLocalPos;
        float _pressTimer;

        protected override void Awake()
        {
            base.Awake();
            _restLocalPos = transform.localPosition;
        }

        protected override void OnInteract(InteractionContext context)
        {
            _pressTimer = pressSeconds;
            Audio.AudioManager.Play(Audio.AudioCue.UiClick, transform.position);
            Feedback.HapticsController.Pulse(context.Interactor, 0.3f, 0.05f);
        }

        void Update()
        {
            if (_pressTimer > 0f)
            {
                _pressTimer -= Time.deltaTime;
                transform.localPosition = _restLocalPos - new Vector3(0f, pressDepth, 0f);
            }
            else if (transform.localPosition != _restLocalPos)
            {
                transform.localPosition = _restLocalPos;
            }
        }
    }
}
