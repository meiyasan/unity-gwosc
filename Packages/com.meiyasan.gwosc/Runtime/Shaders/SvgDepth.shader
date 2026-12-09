// For an SVG of the scene (SceneSvg): how far from the camera the solid parts are, in each pixel, so the lines
// drawn as paths over their picture are cut where a solid part is in front of them. Used as a replacement shader
// on the "RenderType" tag: only opaque parts stand in front; the see-through ones (the sheet of space, the wave's
// surface, the fringe screen) do not hide a line.
Shader "Hidden/GWOSC/SvgDepth"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            ZWrite On Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float depth : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.depth = -UnityObjectToViewPos(v.vertex).z; return o; }
            float4 frag (v2f i) : SV_Target { return i.depth; }
            ENDCG
        }
    }
}
