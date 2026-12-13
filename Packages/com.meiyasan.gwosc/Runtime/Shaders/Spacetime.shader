// A sheet of space with two masses on it and their gravitational wave running out: the picture of the LIGO videos.
// Each mass dents the sheet; the wave is a two-armed spiral, cos(2 theta - phase(t - r / speed)): the sheet at a
// distance shows what left the pair a while ago, so the chirp is seen as ripples closing up on each other. Phase and
// size at each time come from a texture (_Wave: r size 0 to 1, g phase in radians) over _Start to _End seconds.
// With _ToneCount tones (the Tones view's one sheet), what leaves after the peak is their sum instead: each a row of
// _Tones (size and phase over the same seconds), with its arms (_ToneM) and its share (_ToneGain).
Shader "GWOSC/Spacetime"
{
    Properties
    {
        _Color ("Sheet", Color) = (0.05, 0.08, 0.16, 0.55)
        _Line ("Lines", Color) = (0.45, 0.7, 1, 0.9)
        _Crest ("Crests", Color) = (0.5, 0.95, 1, 1)
        _Trough ("Troughs", Color) = (0.05, 0.2, 0.3, 1)
        _Cell ("Cell", Float) = 1
        _M ("Arms of the wave (its m: 2 for the main wave, 4 for a (4,4) tone)", Float) = 2
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _Wave;
            float4 _Color, _Line, _BodyA, _BodyB, _Crest, _Trough;
            float _Cell, _T, _Start, _End, _Speed, _Ripple, _Near, _Half, _M;
            sampler2D _Tones;
            float _ToneCount, _ToneM[8], _ToneGain[8];

            struct v2f { float4 pos : SV_POSITION; float3 flat : TEXCOORD0; float wave : TEXCOORD1; };

            v2f vert (appdata_base v)
            {
                v2f o;
                float3 p = v.vertex.xyz;
                float2 a = p.xz - _BodyA.xy, b = p.xz - _BodyB.xy;
                // (Each body its own dent: _BodyN.z deep at its middle and _BodyN.w wide, falling off as 1 / distance.)
                float well = _BodyA.z / sqrt(1 + dot(a, a) / max(_BodyA.w * _BodyA.w, 1e-4)) + _BodyB.z / sqrt(1 + dot(b, b) / max(_BodyB.w * _BodyB.w, 1e-4));
                float r = length(p.xz);
                float u = (_T - r / _Speed - _Start) / (_End - _Start);
                float4 w = tex2Dlod(_Wave, float4(saturate(u), 0.5, 0, 0));
                // (The wave's first and last edges are eased: its front was a step across the sheet.)
                float size = w.r * smoothstep(0, 0.03, u) * (1 - smoothstep(0.97, 1, u));
                float theta = atan2(p.z, p.x);
                float shape = size * cos(_M * theta - w.g);
                if (_ToneCount > 0.5)
                {
                    // (Before the peak the orbit's wave; after it, the tones added: each 0 before the peak.)
                    float tret = _T - r / _Speed;
                    shape = tret < 0 ? shape : 0;
                    float ease = smoothstep(0, 0.03, u) * (1 - smoothstep(0.97, 1, u));
                    for (int k = 0; k < 8; k++)
                    {
                        if (k >= _ToneCount) break;
                        float4 tk = tex2Dlod(_Tones, float4(saturate(u), (k + 0.5) / 8.0, 0, 0));
                        shape += _ToneGain[k] * tk.r * ease * cos(_ToneM[k] * theta - tk.g);
                    }
                }
                float wave = shape * smoothstep(_Near * 0.6, _Near * 1.6, r) * (2 * _Near / (r + 2 * _Near));
                o.flat = p; o.wave = wave;
                p.y += -well + _Ripple * wave;
                o.pos = UnityObjectToClipPos(float4(p, 1));
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float2 c = i.flat.xz / _Cell;
                float2 g = abs(frac(c - 0.5) - 0.5) / max(fwidth(c), 1e-5);
                float ln = 1 - saturate(min(g.x, g.y));
                // (Crests cyan, troughs a deeper blue.)
                float3 tint = lerp(_Trough.rgb, _Crest.rgb, saturate(i.wave * 4 + 0.5));
                // (The sheet itself takes the wave's shade, as a lit surface would; the lines stay pale over it.)
                float3 fill = lerp(_Color.rgb, tint, saturate(abs(i.wave) * 3));
                float4 col = lerp(float4(fill, _Color.a), float4(_Line.rgb, _Line.a), ln * 0.75);
                col.a *= 1 - smoothstep(_Half * 0.7, _Half, length(i.flat.xz));
                return col;
            }
            ENDCG
        }
    }
}
