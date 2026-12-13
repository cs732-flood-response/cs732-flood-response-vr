// Built-in render pipeline version of the "Urban City Buildings Pack" building shader (that pack ships a URP-only
// Shader Graph). Property names match the pack's materials, so a material only needs its shader switched:
// albedo = _BaseMap (UV0, _Tiling/_Offset) x _BaseColor, darkened by the baked ambient occlusion in _BaseMap2
// (UV2 when _MAP2_UV = 1), normal = _Normal_Map, smoothness = _Smoothness.
Shader "FloodResponse/UrbanBuilding"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Tiling ("Tiling", Vector) = (1,1,0,0)
        _Offset ("Offset", Vector) = (0,0,0,0)
        _BaseMap2 ("Ambient Occlusion (Map 2)", 2D) = "white" {}
        _MAP2_UV ("Map 2 uses UV2", Float) = 0
        _AOStrength ("AO Strength", Range(0,1)) = 1
        [Normal] _Normal_Map ("Normal Map", 2D) = "bump" {}
        _Normal_Strength ("Normal Strength", Float) = 1
        _Smoothness ("Smoothness", Range(0,1)) = 0.3
        _Fill ("Shadow Fill (sky light on shaded sides)", Range(0,1)) = 0.28
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0

        sampler2D _BaseMap, _BaseMap2, _Normal_Map;
        fixed4 _BaseColor;
        float4 _Tiling, _Offset;
        float _MAP2_UV, _AOStrength, _Normal_Strength, _Smoothness, _Fill;

        struct Input { float2 texA; float2 texB; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.texA = v.texcoord.xy;
            o.texB = v.texcoord1.xy;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.texA * _Tiling.xy + _Offset.xy;
            fixed4 c = tex2D(_BaseMap, uv) * _BaseColor;
            float2 uvAO = _MAP2_UV > 0.5 ? IN.texB : IN.texA;
            fixed ao = tex2D(_BaseMap2, uvAO).r;
            c.rgb *= lerp(1, ao, _AOStrength);
            o.Albedo = c.rgb;
            // the city is lit by a baked lightmap these buildings are not part of; a little sky fill keeps shaded facades readable
            o.Emission = c.rgb * _Fill;
            float3 n = UnpackNormal(tex2D(_Normal_Map, uv));
            n.xy *= _Normal_Strength;
            o.Normal = normalize(n);
            o.Smoothness = _Smoothness * 0.7;
            o.Metallic = 0;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
