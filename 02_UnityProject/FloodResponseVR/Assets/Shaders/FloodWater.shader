// Stage 11c (playtest: "use one water surface only; where the water is shallow, make it more see-through, so the
// ground shows under it"). The flood water: Standard lighting (smooth, slightly metallic, rippled normal map) with a
// see-through amount that follows the water's depth at each pixel - the scene depth behind the water (the camera's
// depth texture, switched on by WaterFlow) minus the water's own depth. 0 m: clear (the ground shows, no hard line
// where the water meets the ground); _ClearDepth and deeper: the full muddy colour (_Color.a). Vertex alpha fades the
// far edges of the water mesh.
Shader "FloodResponse/FloodWater"
{
    Properties
    {
        _Color ("Colour (alpha = deep water)", Color) = (0.34, 0.27, 0.17, 0.9)
        _MainTex ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Ripples (normal map)", 2D) = "bump" {}
        _BumpScale ("Ripple strength", Float) = 0.6
        _Glossiness ("Smoothness", Range(0, 1)) = 0.93
        _Metallic ("Metallic", Range(0, 1)) = 0.05
        _ClearDepth ("Depth (m) for the full colour", Float) = 0.4
        _ShallowAlpha ("See-through at 0 m (alpha)", Range(0, 1)) = 0.12
        _EdgeSoft ("Soft waterline (m)", Float) = 0.03
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        LOD 300
        ZWrite Off

        CGPROGRAM
        #pragma surface surf Standard alpha:fade vertex:vert
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        half _BumpScale, _Glossiness, _Metallic, _ShallowAlpha;
        fixed4 _Color;
        float _ClearDepth, _EdgeSoft;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float4 screenPos;
            float eyeDepth;
            float4 color : COLOR;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            COMPUTE_EYEDEPTH(o.eyeDepth);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(IN.screenPos)));
            float depth = max(0, scene - IN.eyeDepth);                      // water along the view ray, metres
            float k = saturate(depth / max(0.01, _ClearDepth));
            k = k * (2 - k);                                                 // quicker towards the full colour
            float a = lerp(_ShallowAlpha, c.a, k) * saturate(depth / max(0.001, _EdgeSoft)) * IN.color.a;
            o.Albedo = c.rgb;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = a;
        }
        ENDCG
    }
    FallBack "Transparent/Diffuse"
}
