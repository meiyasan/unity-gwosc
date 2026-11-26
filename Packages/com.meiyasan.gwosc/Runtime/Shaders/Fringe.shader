// What the photodetector at an interferometer's dark port sees: one spot of the laser's light, dark while the two
// arms are the same length (the light from them cancels) and lighting up as a wave makes them differ, as
// sin^2(_Phase / 2), _Phase being the arms' difference in radians. A faint rim shows the screen while it is dark.
// (It drew rings, bright away from the middle even with the arms equal: the dark port never looked dark.)
Shader "GWOSC/Fringe"
{
    Properties { _Color ("Light", Color) = (1, 0.15, 0.1, 1) _Phase ("Phase", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color; float _Phase;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * 2 - 1; return o; }
            float4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float light = 0.5 * (1 - cos(_Phase)) * exp(-r2 * 4.0);
                float rim = smoothstep(0.86, 0.9, sqrt(r2)) * (1 - smoothstep(0.94, 0.98, sqrt(r2)));
                return float4(_Color.rgb * light * 1.5 + float3(0.25, 0.27, 0.32) * rim + 0.015, 1);
            }
            ENDCG
        }
    }
}
