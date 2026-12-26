Shader "UI/StatContourWave"
{
    Properties
    {
        [PerRendererData] _MainTex ("Frame", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Keep the frame silhouette without multiplying by its dark artwork.
                half edge = tex2D(_MainTex, i.uv).a;
                half glow = 0;
                [unroll]
                for (int x = -2; x <= 2; x++)
                {
                    [unroll]
                    for (int y = -2; y <= 2; y++)
                    {
                        float2 offset = float2(x, y) * _MainTex_TexelSize.xy * 2.5;
                        glow += tex2D(_MainTex, i.uv + offset).a * (3-abs(x)) * (3-abs(y));
                    }
                }
                return half4(i.color.rgb, i.color.a * saturate(edge + glow / 81.0));
            }
            ENDCG
        }
    }
}
