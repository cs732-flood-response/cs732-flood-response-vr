using UnityEngine;

namespace FloodResponse.Interaction
{
    public struct InteractionContext
    {
        public Transform Interactor;   // controller or desktop camera
        public bool IsVR;
    }

    /// <summary>Anything the player can activate with a ray/direct select (VR) or a click (desktop).</summary>
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract { get; }
        void Interact(InteractionContext context);
        void SetHighlighted(bool highlighted);
    }
}
