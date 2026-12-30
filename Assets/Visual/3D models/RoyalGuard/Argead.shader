Shader "Hidden/GuardReview/Argead"
{
    Properties { _MainTex ("Atlas", 2D)="white" {} _Mark ("Emblem", 2D)="black" {} }
    SubShader { Pass {
        Cull Off ZWrite Off ZTest Always
        CGPROGRAM
        #pragma vertex vert_img
        #pragma fragment frag
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Mark;
        float4 frag(v2f_img i) : SV_Target
        {
            float4 src=tex2D(_MainTex,i.uv);
            float2 p=float2(i.uv.x,1-i.uv.y)*512;
            float x=abs(p.x-122);
            float2 uv=(i.uv*512-float2(122,201))/168+.5;
            float a=tex2D(_Mark,saturate(uv)).a;
            // Front panel only. The top corner fittings use separate UV islands.
            if(p.y<186+x*.32 || p.y>493 || p.x<14 || p.x>226 ||
               (p.y<244 && x>72 && p.y<226+(x-72)*.52) ||
               (p.y>351 && x>113-(p.y-351)*.51)) return src;
            float grain=tex2D(_MainTex,float2(301+frac(p.x/92)*92,512-258-frac(p.y/120)*120)/512).r;
            float wear=.82+min(grain*3,.48);
            float3 navy=float3(.009,.026,.075);
            float3 gold=float3(.96,.56,.105);
            return float4(lerp(navy,gold,smoothstep(.19,.76,a))*wear,src.a);
        }
        ENDCG
    } }
}
