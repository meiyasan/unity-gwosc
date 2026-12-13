// A sheet of space with two masses on it and their gravitational wave running out: the picture of the LIGO videos.
// Each mass dents the sheet; the wave is a two-armed spiral, cos(2 theta - phase(t - r / speed)): the sheet at a
// distance shows what left the pair a while ago, so the chirp is seen as ripples closing up on each other. Phase and
// size at each time come from a texture (_Wave: r size 0 to 1, g phase in radians) over _Start to _End seconds.
// With _ToneCount tones (the Tones view's full wave, on one sheet or first in the row), what leaves after the peak is their sum instead: each a row of
// _Tones (size and phase over the same seconds), with its arms (_ToneM) and its height (_ToneGain, of the peak's).
// The sheet's relief is that sum, one spacetime; each tone's own crests are drawn on it as lines in its colour
// (_ToneColor, its alpha 0 for a tone not shown), so the tones are seen laid over one another. With _Show a sheet is
// drawn only where what left at the peak has come (1: a tone's own grid, laid over the others) or has not yet (-1).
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
        // (Set from the director; declared so a material keeps them when the shader is loaded again, an import in
        // Play: undeclared, they went to 0 and the sheet was gone, its speed and size 0.)
        [HideInInspector] _Wave ("Wave", 2D) = "black" {}
        [HideInInspector] _Tones ("Tones", 2D) = "black" {}
        [HideInInspector] _T ("Time", Float) = 0
        [HideInInspector] _Start ("Start", Float) = 0
        [HideInInspector] _End ("End", Float) = 1
        [HideInInspector] _Speed ("Speed", Float) = 200
        [HideInInspector] _Ripple ("Ripple", Float) = 1
        [HideInInspector] _Near ("Near", Float) = 1.5
        [HideInInspector] _Half ("Half", Float) = 30
        [HideInInspector] _ToneCount ("Tone count", Float) = 0
        [HideInInspector] _Show ("Show (0 all, 1 where the peak's wave has come, -1 where it has not yet)", Float) = 0
        [HideInInspector] _BodyA ("Body A", Vector) = (0, 0, 0, 1)
        [HideInInspector] _BodyB ("Body B", Vector) = (0, 0, 0, 1)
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
            float _Cell, _T, _Start, _End, _Speed, _Ripple, _Near, _Half, _M, _Show;
            sampler2D _Tones;
            float _ToneCount, _ToneM[8], _ToneGain[8];
            float4 _ToneColor[8];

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
                    // (Before the peak the orbit's wave; after it, the tones added. The one hands over to the other
                    // over half a millisecond each side of the peak, where they are nearly the same: switched at once,
                    // a row of the sheet's points fell between them and the front was jagged.)
                    float tret = _T - r / _Speed;
                    float after = smoothstep(-0.0005, 0.0005, tret);
                    shape *= 1 - after;
                    float ease = smoothstep(0, 0.03, u) * (1 - smoothstep(0.97, 1, u));
                    for (int k = 0; k < 8; k++)
                    {
                        if (k >= _ToneCount) break;
                        float4 tk = tex2Dlod(_Tones, float4(saturate(u), (k + 0.5) / 8.0, 0, 0));
                        shape += after * _ToneGain[k] * tk.r * ease * cos(_ToneM[k] * theta - tk.g);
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
                if (_ToneCount > 0.5)
                {
                    // Each tone's crests (m theta - its phase a whole turn), a line about three pixels wide in its colour,
                    // as bright as the tone is loud against the loudest (its colour's alpha, never under a third) and
                    // still loud against its own start: it fades as it dies away.
                    float2 xz = i.flat.xz;
                    float r = length(xz);
                    float u = (_T - r / _Speed - _Start) / (_End - _Start);
                    float fade = smoothstep(0, 0.03, u) * (1 - smoothstep(0.97, 1, u)) * smoothstep(_Near * 0.6, _Near * 1.6, r) * smoothstep(-0.0005, 0.0005, _T - r / _Speed);
                    float theta = atan2(xz.y, xz.x);
                    // (Theta's change across a pixel from x and z, which do not jump where theta goes round.)
                    float2 dx = ddx(xz), dy = ddy(xz);
                    float r2 = max(dot(xz, xz), 1e-6);
                    float thx = (xz.x * dx.y - xz.y * dx.x) / r2, thy = (xz.x * dy.y - xz.y * dy.x) / r2;
                    [unroll] for (int k = 0; k < 8; k++)
                    {
                        float4 tk = tex2Dlod(_Tones, float4(saturate(u), (k + 0.5) / 8.0, 0, 0));
                        float turns = (_ToneM[k] * theta - tk.g) / 6.2831853;
                        float width = (abs(_ToneM[k] * thx - ddx(tk.g)) + abs(_ToneM[k] * thy - ddy(tk.g))) / 6.2831853;
                        float onLine = 1 - smoothstep(1.1, 2.3, abs(frac(turns + 0.5) - 0.5) / max(width, 1e-6));
                        float a = onLine * sqrt(saturate(tk.r)) * fade * _ToneColor[k].a * step(k + 0.5, _ToneCount);
                        col.rgb = lerp(col.rgb, _ToneColor[k].rgb, a * 0.9);
                        col.a = max(col.a, a);
                    }
                }
                col.a *= 1 - smoothstep(_Half * 0.7, _Half, length(i.flat.xz));
                // (The Tones view's grids laid over one another: each tone's drawn where what left at the peak has come,
                // the full wave's where it has not yet, so it hands over to them as the front runs out.)
                if (abs(_Show) > 0.5)
                {
                    float came = smoothstep(-0.0005, 0.0005, _T - length(i.flat.xz) / _Speed);
                    col.a *= _Show > 0 ? came : 1 - came;
                }
                return col;
            }
            ENDCG
        }
    }
}
