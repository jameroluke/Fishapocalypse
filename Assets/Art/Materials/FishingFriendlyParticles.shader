Shader "Fishapocalypse/Friendly Particles"
{
    Properties
    {
        [Toggle] _Bubble ("Bubble shape", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Bubble;
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 color = i.color;
                if (_Bubble > 0.5)
                {
                    float2 p = i.uv * 2 - 1;
                    float r = length(p);
                    float edge = max(fwidth(r), 0.015);
                    float disk = 1 - smoothstep(0.92 - edge, 0.92 + edge, r);
                    float ring = smoothstep(0.65 - edge, 0.78 + edge, r);
                    float shine = 1 - smoothstep(0.1, 0.23, length(p - float2(-0.28, 0.32)));
                    color.rgb = lerp(color.rgb, 1, shine * 0.8);
                    color.a *= disk * max(0.18 + 0.72 * ring, shine);
                }
                return color;
            }
            ENDHLSL
        }
    }
}
