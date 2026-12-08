// Map background: the scene without lights in dark greys, cut open at the height _RisMapCut. The stencil counts how many solids contain a
// point of the cut (back faces minus front faces below it); Hidden/RIS/MapCut fills those places.
Shader "Hidden/RIS/MapSection"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGINCLUDE
        #include "UnityCG.cginc"
        float _RisMapCut;
        struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
        v2f vert(appdata_base v)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.normal = UnityObjectToWorldNormal(v.normal);
            return o;
        }
        ENDCG

        Pass
        {
            Cull Off ZWrite Off ZTest Always ColorMask 0
            Stencil { CompFront Always PassFront DecrWrap CompBack Always PassBack IncrWrap }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag(v2f i) : SV_Target { clip(_RisMapCut - i.world.y); return 0; }
            ENDCG
        }

        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 _Color, _RisMapLow, _RisMapHigh;
            float _RisMapRange;
            fixed4 frag(v2f i) : SV_Target
            {
                clip(_RisMapCut - i.world.y);
                float3 n = normalize(i.normal);
                float tone = 0.6 + 0.8 * sqrt(saturate(dot(_Color.rgb, float3(0.2126, 0.7152, 0.0722)))); // keeps road, pavement and lawn apart
                float light = 0.45 + 0.4 * saturate(n.y) + 0.15 * abs(n.x);
                return fixed4(lerp(_RisMapLow.rgb, _RisMapHigh.rgb, saturate(i.world.y / _RisMapRange)) * tone * light, 1);
            }
            ENDCG
        }
    }
}
