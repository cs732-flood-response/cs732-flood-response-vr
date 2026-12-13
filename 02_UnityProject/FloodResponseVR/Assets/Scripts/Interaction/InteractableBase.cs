using UnityEngine;
using UnityEngine.Events;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Base implementation shared by panels, buttons and doors. Handles hover highlighting
    /// (emission colour) and fires a UnityEvent so designers can wire extra behaviour in the Inspector.
    /// </summary>
    public class InteractableBase : MonoBehaviour, IInteractable
    {
        [SerializeField] protected string prompt = "Interact";
        [SerializeField] protected bool interactable = true;
        [SerializeField] protected Renderer highlightRenderer;
        [SerializeField] protected Color highlightEmission = new Color(0.2f, 0.6f, 1f);
        public UnityEvent onInteracted = new UnityEvent();

        MaterialPropertyBlock _mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public virtual string Prompt => prompt;
        public virtual bool CanInteract => interactable && isActiveAndEnabled;

        protected virtual void Awake()
        {
            if (highlightRenderer == null) highlightRenderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void SetInteractable(bool value) => interactable = value;

        public virtual void Interact(InteractionContext context)
        {
            if (!CanInteract) return;
            OnInteract(context);
            onInteracted?.Invoke();
        }

        protected virtual void OnInteract(InteractionContext context) { }

        public virtual void SetHighlighted(bool highlighted)
        {
            // can be called before Awake (e.g. through an InteractableProxy whose target started inactive)
            if (highlightRenderer == null) highlightRenderer = GetComponentInChildren<Renderer>();
            if (highlightRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            highlightRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(EmissionId, highlighted && CanInteract ? highlightEmission : Color.black);
            highlightRenderer.SetPropertyBlock(_mpb);
        }
    }
}
