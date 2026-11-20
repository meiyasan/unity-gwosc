// A globe for a wave to cross: land and sea from a map when one is given (_Map: white land on black, longitude -180 at
// the left, north at the top; _HasMap 1), a graticule every 15 degrees (the equator and the meridian of longitude
// 0 a little brighter), lit from _Sun (object space), a thin glow at the limb.
Shader "GWOSC/Globe"
{
    Properties { _Map ("Land map", 2D) = "black" {} _Land ("Land", Color) = (0.2, 0.44, 0.3, 1) _HasMap ("Has a map", Float) = 0 _Color ("Sea", Color) = (0.06, 0.16, 0.32, 1) _Line ("Lines", Color) = (0.5, 0.75, 1, 1) _Sun ("Sun", Vector) = (0.4, 0.5, -0.76, 0) }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _Map;
            float4 _Color, _Line, _Sun, _Land;
            float _HasMap;
            struct v2f { float4 pos : SV_POSITION; float3 local : TEXCOORD0; float3 n : TEXCOORD1; float3 view : TEXCOORD2; };
            v2f vert (appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.local = v.vertex.xyz;
                o.n = UnityObjectToWorldNormal(v.normal); o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }
            float4 frag (v2f i) : SV_Target
            {
                float3 p = normalize(i.local);
                float lat = asin(p.y) * 57.29578, lon = atan2(p.z, p.x) * 57.29578;
                float2 c = float2(lon, lat) / 15.0;
                // (Meridians close up at the poles: their width kept even on the ground.)
                float2 w = max(fwidth(c), 1e-5); w.x = min(w.x, 0.5);
                float2 g = abs(frac(c - 0.5) - 0.5) / w;
                float ln = (1 - saturate(min(g.x, g.y))) * step(abs(lat), 86.0);
                float main = max(1 - saturate(abs(lat) / (15.0 * w.y)), 1 - saturate(abs(lon) / (15.0 * w.x)));
                float lit = 0.35 + 0.65 * saturate(dot(p, normalize(_Sun.xyz)) * 0.8 + 0.3);
                // (The map read with its own slopes: across longitude 180 the plain ones jump a whole turn.)
                float2 uv = float2(lon / 360.0 + 0.5, lat / 180.0 + 0.5);
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x = frac(dx.x + 0.5) - 0.5; dy.x = frac(dy.x + 0.5) - 0.5;
                float land = _HasMap * tex2Dgrad(_Map, uv, dx, dy).r;
                float3 col = lerp(_Color.rgb, _Land.rgb, land) * lit;
                // (Over a map the lines are fainter: the land says where things are.)
                col = lerp(col, _Line.rgb * (0.45 + 0.55 * lit), saturate(ln * 0.55 + main * 0.5) * (1 - 0.6 * _HasMap));
                float rim = pow(1 - saturate(dot(normalize(i.n), normalize(i.view))), 3.0);
                return float4(col + float3(0.25, 0.5, 0.9) * rim * 0.7, 1);
            }
            ENDCG
        }
    }
}
