using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Audio
{
    /// <summary>
    /// Keeps the rain emitter above the player so it rains everywhere they go in the city. Particles are simulated in
    /// world space, so drops already falling stay where they are while the emitter moves.
    /// </summary>
    public class RainFollower : MonoBehaviour
    {
        public float heightAbovePlayer = 14f;

        void LateUpdate()
        {
            if (PlayerReference.Head == null) return;
            Vector3 p = PlayerReference.HeadPosition;
            transform.position = new Vector3(p.x, p.y + heightAbovePlayer, p.z);
        }
    }
}
