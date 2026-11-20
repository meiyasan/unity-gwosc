// A body with a glowing edge: a core colour facing the camera turning to a rim colour at the limb. A black hole is a
// black core with a pale rim; a neutron star a bright core.
Shader "GWOSC/GlowBody"
{
    Properties { _Core ("Core", Color) = (0, 0, 0, 1) _Rim ("Rim", Color) = (0.6, 0.8, 1, 1) _Power ("Rim power", Float) = 3 }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Core, _Rim; float _Power;
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 view : TEXCOORD1; };
            v2f vert (appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }
            float4 frag (v2f i) : SV_Target
            {
                float rim = pow(1 - saturate(dot(normalize(i.n), normalize(i.view))), _Power);
                return float4(lerp(_Core.rgb, _Rim.rgb, rim), 1);
            }
            ENDCG
        }
    }
}
