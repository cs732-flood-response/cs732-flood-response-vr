using UnityEngine;

namespace FloodResponse.Audio
{
    /// <summary>
    /// Keeps the rain-splash emitter around the player: on the water surface, or (Stage 10h) on the ground under the player
    /// when that is higher - the dry raised pavements and the start lot before the flood reaches them.
    /// </summary>
    public class SplashFollower : MonoBehaviour
    {
        public Transform water;
        float _groundY = float.NegativeInfinity;
        float _nextProbe;

        void LateUpdate()
        {
            if (water == null || Core.PlayerReference.Head == null) return;
            Vector3 p = Core.PlayerReference.HeadPosition;
            Vector3 feet = Core.PlayerReference.FeetPosition;
            if (Time.time >= _nextProbe)
            {
                // the ground under the player (not the player's own body: the ray starts at the knees, below the head)
                _nextProbe = Time.time + 0.2f;
                _groundY = Physics.Raycast(feet + Vector3.up * 0.4f, Vector3.down, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)
                    ? hit.point.y : float.NegativeInfinity;
            }
            float y = Mathf.Max(water.position.y, _groundY);
            transform.position = new Vector3(p.x, y + 0.01f, p.z);
        }
    }
}
