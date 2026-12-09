// What the photodetector at an interferometer's dark port sees: the laser's spot with the two arms' light laid over
// each other, so it shows their interference as rings. The two beams come back with slightly different curvatures,
// so the difference between their paths grows from the middle out as r^2; the light at a radius r is
// sin^2((_Phase + _Curvature r^2) / 2) under the beam's Gaussian profile, _Phase being the arms' difference in
// radians. The middle is dark while the arms are equal (it is the share the label gives), and as a wave makes them
// differ the rings move in or out through it. A faint rim shows the screen; outside it the quad is see-through
// (its corners drew black, a square round the screen on any background but the night's).
Shader "GWOSC/Fringe"
{
    Properties
    {
        _Color ("Light", Color) = (1, 0.15, 0.1, 1)
        _Phase ("Phase", Float) = 0
        _Curvature ("Rings (phase at the edge, radians)", Float) = 22
        _Width ("Beam width", Float) = 0.6
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color; float _Phase, _Curvature, _Width;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * 2 - 1; return o; }
            float4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv), r = sqrt(r2);
                float fringes = 0.5 * (1 - cos(_Phase + _Curvature * r2));
                float beam = exp(-2 * r2 / (_Width * _Width)) * (1 - smoothstep(0.8, 0.86, r));
                float light = fringes * beam;
                // (Bright light turns whiter, as a camera sees a strong red laser.)
                float3 colour = lerp(_Color.rgb, float3(1, 0.85, 0.8), saturate(light * light * 0.8)) * light * 1.6;
                float rim = smoothstep(0.86, 0.9, r) * (1 - smoothstep(0.94, 0.98, r));
                // (Solid inside the rim, so the dark port reads dark; nothing outside it. Premultiplied.)
                float a = 1 - smoothstep(0.96, 0.99, r);
                return float4((colour + float3(0.25, 0.27, 0.32) * rim + 0.015) * a, a);
            }
            ENDCG
        }
    }
}
