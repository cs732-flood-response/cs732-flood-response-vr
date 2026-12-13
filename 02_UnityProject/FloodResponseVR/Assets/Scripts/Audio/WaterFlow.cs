using UnityEngine;

namespace FloodResponse.Audio
{
    /// <summary>Makes the flood water look alive: scrolls the ripple normal map along the street (downstream) and wobbles it slightly.</summary>
    public class WaterFlow : MonoBehaviour
    {
        public Vector2 flow = new Vector2(-0.06f, 0.01f);   // UV units per second (west = downstream)
        Material _mat;
        Vector2 _offset;

        void Start() { var r = GetComponent<Renderer>(); if (r != null) _mat = r.material; }

        void Update()
        {
            if (_mat == null) return;
            _offset += flow * Time.deltaTime;
            Vector2 wobble = new Vector2(Mathf.Sin(Time.time * 0.7f), Mathf.Cos(Time.time * 0.5f)) * 0.01f;
            if (_mat.HasProperty("_BumpMap")) _mat.SetTextureOffset("_BumpMap", _offset + wobble);
            _mat.SetTextureOffset("_MainTex", _offset * 0.5f);
        }

        /// <summary>Stage 11c: the flood water shader reads the camera's depth texture (how deep the water is at each
        /// pixel), so every camera that draws the water renders one (the VR rig's camera, the desktop camera).</summary>
        void OnWillRenderObject()
        {
            var cam = Camera.current;
            if (cam != null && (cam.depthTextureMode & DepthTextureMode.Depth) == 0) cam.depthTextureMode |= DepthTextureMode.Depth;
        }
    }
}
