// Fills the cut solids of Hidden/RIS/MapSection.
Shader "Hidden/RIS/MapCut"
{
    Properties { _Color ("Colour", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Stencil { Ref 0 Comp NotEqual }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float4 vert(float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            fixed4 frag() : SV_Target { return _Color; }
            ENDCG
        }
    }
}
