// Stage 13 (Reem): the intro's cloud layer. A big dome over the market street, seen from inside. The clouds are a
// projected noise layer that drifts with the wind; _Cover (0 = clear sky .. 1 = overcast) and _Dark (0 = white
// fair-weather clouds .. 1 = dark storm clouds) are driven by IntroSequence through a MaterialPropertyBlock.
// No depth write and drawn after the sky and the buildings, so the houses stand in front of it.
Shader "FloodResponse/IntroClouds"
{
    Properties
    {
        _MainTex ("Cloud noise (R, tiling)", 2D) = "white" {}
        _Cover ("Cover (0 clear .. 1 overcast)", Range(0, 1)) = 0
        _Dark ("Darkness (0 fair .. 1 storm)", Range(0, 1)) = 0
        _Scale ("Cloud size (smaller = bigger clouds)", Float) = 0.32
        _Scroll ("Drift (uv per second, xy)", Vector) = (0.006, 0.0025, 0, 0)
        _LitColor ("Fair-weather cloud colour", Color) = (0.98, 0.98, 1, 1)
        _StormColor ("Storm cloud colour", Color) = (0.2, 0.21, 0.24, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-200" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Sphere" }
        Cull Front
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Cover, _Dark, _Scale;
            float4 _Scroll;
            fixed4 _LitColor, _StormColor;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;                        // the direction from the dome's centre
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                // Stage 13b (shot 46d: an orange band of sky glow under the clouds at the horizon): when the sky clouds
                // over, the layer reaches down past the horizon (the street's end) instead of thinning out above it
                float overcast = smoothstep(0.5, 1.0, _Cover);
                if (d.y < -0.02 - 0.15 * overcast) discard;
                // a flat cloud layer above the street, projected onto the dome (smaller towards the horizon)
                float2 uv = d.xz / max(d.y + 0.12, 0.05) * _Scale;
                float2 drift = _Scroll.xy * _Time.y * (1.0 + 2.0 * _Cover);   // the wind gets stronger with the storm
                float n = tex2D(_MainTex, uv + drift).r * 0.68 + tex2D(_MainTex, uv * 2.3 + 0.37 + drift * 1.6).r * 0.32;
                n = saturate((n - 0.5) * 1.7 + 0.5);         // Stage 13b: more contrast - separate clouds, not a flat grey (46c)
                // more of the noise becomes cloud as the cover grows; only near full cover it closes to an overcast sky
                float thr = 1.0 - _Cover;
                float a = smoothstep(thr - 0.04, thr + 0.12, n);
                a = max(a, smoothstep(0.88, 1.0, _Cover) * 0.97);
                a *= lerp(saturate(d.y * 6.0 + 0.1), 1.0, overcast);   // thin at the horizon on a fair day only
                // white fair-weather clouds, grey and dark with the storm; the thick middles clearly darker than the edges
                fixed3 c = lerp(_LitColor.rgb, _StormColor.rgb, _Dark);
                c *= lerp(1.08, 0.6, saturate(n * (0.4 + _Cover)));
                return fixed4(c, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
