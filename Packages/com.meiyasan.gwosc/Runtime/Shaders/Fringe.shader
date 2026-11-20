// What a photodetector at an interferometer's dark port sees: rings of interference, their centre dark while the two
// arms are the same length and lighting up as a wave makes them differ. _Phase is the arms' difference in radians.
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
                float light = 0.5 * (1 - cos(_Phase + 16.0 * r2)) * exp(-r2 * 2.6);
                return float4(_Color.rgb * light * 1.4 + 0.015, 1);
            }
            ENDCG
        }
    }
}
