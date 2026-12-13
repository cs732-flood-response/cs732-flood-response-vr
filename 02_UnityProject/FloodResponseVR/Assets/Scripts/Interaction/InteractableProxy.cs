using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Makes an extra collider (e.g. a breaker's knob or base) act exactly like its main interactable,
    /// so the player can click anywhere on the object, not only on one thin part.
    /// </summary>
    public class InteractableProxy : MonoBehaviour, IInteractable
    {
        public InteractableBase target;

        public string Prompt => target != null ? target.Prompt : "";
        public bool CanInteract => target != null && target.CanInteract;
        public void Interact(InteractionContext context) { if (target != null) target.Interact(context); }
        public void SetHighlighted(bool highlighted) { if (target != null) target.SetHighlighted(highlighted); }
    }
}
