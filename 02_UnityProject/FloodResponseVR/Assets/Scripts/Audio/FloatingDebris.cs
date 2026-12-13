using UnityEngine;

namespace FloodResponse.Audio
{
    /// <summary>Debris carried by the flood: floats on the water surface, bobs, and drifts downstream, wrapping back upstream.</summary>
    public class FloatingDebris : MonoBehaviour
    {
        public Transform water;
        public float speed = 0.6f;            // m/s downstream (-x)
        public float minX = -322f, maxX = -222f;
        public float floatOffset = 0.02f;
        float _phase;
        Quaternion _baseRot;

        void Start() { _phase = Random.value * 10f; _baseRot = transform.rotation; }

        void Update()
        {
            if (water == null) return;
            Vector3 p = transform.position;
            p.x -= speed * Time.deltaTime;
            if (p.x < minX) p.x = maxX;
            p.y = water.position.y + floatOffset + Mathf.Sin(Time.time * 1.6f + _phase) * 0.02f;
            transform.position = p;
            transform.rotation = _baseRot * Quaternion.Euler(Mathf.Sin(Time.time + _phase) * 6f, Time.time * 8f, Mathf.Cos(Time.time * 0.8f + _phase) * 6f);
        }
    }
}
