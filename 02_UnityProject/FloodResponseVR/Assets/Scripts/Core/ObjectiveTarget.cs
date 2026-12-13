using UnityEngine;

namespace FloodResponse.Core
{
    /// <summary>Marks a scene object as the place the volunteer must go to during a mission phase.</summary>
    public class ObjectiveTarget : MonoBehaviour
    {
        public MissionPhase phase;
        [Tooltip("Lower order first when several targets share a phase (e.g. family first, then the school).")]
        public int order;
        [Tooltip("Marker height above this transform.")]
        public float markerHeight = 2.2f;
        [Tooltip("Optional: a transform to point at instead of this object.")]
        public Transform pointAt;

        public Transform Anchor => pointAt != null ? pointAt : transform;
    }
}
