Shader "Hidden/GuardReview/PlainCloth"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 frag(v2f_img i) : SV_Target
            {
                // Atlas coordinates measured from the top left on a 512px preview.
                float2 p = float2(i.uv.x,1-i.uv.y)*512;
                float2 d = abs(p-float2(104,344));
                float edge = min(max(d.x-22,d.y-52),max(d.x-58,d.y-22));
                float mask = 1-smoothstep(0,3,edge);
                float2 cloth = i.uv + float2(112,234)/512;
                return lerp(tex2D(_MainTex,i.uv),tex2D(_MainTex,cloth),mask);
            }
            ENDCG
        }
    }
}
