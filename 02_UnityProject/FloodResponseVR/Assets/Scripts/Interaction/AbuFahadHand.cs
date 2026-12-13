using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 5: taking Abu Fahad's hand. Desktop: aim at him and click / press E. VR: point at him and pull the trigger.
    /// Only usable while he is waiting for the player's hand (after he is convinced, or after he let go).
    /// </summary>
    [RequireComponent(typeof(AbuFahadNPC))]
    public class AbuFahadHand : InteractableBase
    {
        AbuFahadNPC _npc;

        protected override void Awake()
        {
            base.Awake();
            _npc = GetComponent<AbuFahadNPC>();
            prompt = "take Abu Fahad's hand";
        }

        public override bool CanInteract => base.CanInteract && _npc != null && _npc.CanTakeHand;

        protected override void OnInteract(InteractionContext context) => _npc.TakeHand();
    }
}
