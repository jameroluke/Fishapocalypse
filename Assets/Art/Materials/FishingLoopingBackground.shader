Shader "Fishapocalypse/Looping Background"
{
    Properties
    {
        _SurfaceTex("Surface", 2D) = "white" {}
        _UnderwaterTex("Repeating Underwater", 2D) = "white" {}
        _SkyTex("Repeating Sky", 2D) = "white" {}
        _Layout("Origin XY, Tile Width, Waterline", Vector) = (0, 0, 12.4, 0.795)
        _TransitionHeight("Transition Height", Float) = 1.5
        _UnderwaterTint("Map Water Colour (A = strength)", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_SurfaceTex); SAMPLER(sampler_SurfaceTex);
            TEXTURE2D(_UnderwaterTex); SAMPLER(sampler_UnderwaterTex);
            TEXTURE2D(_SkyTex); SAMPLER(sampler_SkyTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _SurfaceTex_TexelSize;
                float4 _UnderwaterTex_TexelSize;
                float4 _SkyTex_TexelSize;
                half4 _UnderwaterTint;
                float4 _Layout;
                float _TransitionHeight;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 world : TEXCOORD0; };
            // Overlap the end and beginning of each repeat to soften nonmatching image edges.
            half4 SampleLoop(TEXTURE2D_PARAM(tex, texSampler), float2 uv)
            {
                float v = frac(uv.y) * 0.92;
                // Derive mip gradients before wrapping; a discontinuous frac derivative can
                // otherwise leave a one-pixel stripe at each tile boundary on mipmapped art.
                float2 coord = float2(uv.x, v);
                float2 dx = ddx(uv) * float2(1, 0.92), dy = ddy(uv) * float2(1, 0.92);
                half4 current = SAMPLE_TEXTURE2D_GRAD(tex, texSampler, coord, dx, dy);
                half4 previous = SAMPLE_TEXTURE2D_GRAD(tex, texSampler, coord + float2(0, 0.92), dx, dy);
                return lerp(previous, current, smoothstep(0, 0.08, v));
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.world = world.xy;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float width = _Layout.z;
                float surfaceHeight = width * _SurfaceTex_TexelSize.w / _SurfaceTex_TexelSize.z;
                float underwaterHeight = width * _UnderwaterTex_TexelSize.w / _UnderwaterTex_TexelSize.z;
                float skyHeight = width * _SkyTex_TexelSize.w / _SkyTex_TexelSize.z;
                float bottom = _Layout.y - surfaceHeight * _Layout.w;
                float top = bottom + surfaceHeight;
                float x = (input.world.x - _Layout.x) / width + 0.5;
                float y = input.world.y;
                half4 surface = SAMPLE_TEXTURE2D(_SurfaceTex, sampler_SurfaceTex, float2(x, saturate((y-bottom)/surfaceHeight)));
                half4 underwater = SampleLoop(TEXTURE2D_ARGS(_UnderwaterTex, sampler_UnderwaterTex), float2(x, (y-bottom)/(underwaterHeight * 0.92)));
                half4 sky = SampleLoop(TEXTURE2D_ARGS(_SkyTex, sampler_SkyTex), float2(x, (y-top)/(skyHeight * 0.92)));
                float blendHeight = min(_TransitionHeight, surfaceHeight * 0.2);
                half4 color = lerp(underwater, surface, smoothstep(bottom, bottom+blendHeight, y));
                color = lerp(color, sky, smoothstep(top-blendHeight, top, y));
                // Fade the map's grade in below the waterline, retaining the painting's light and shadow.
                half light = dot(color.rgb, half3(0.2126, 0.7152, 0.0722));
                half amount = _UnderwaterTint.a * smoothstep(0, blendHeight * 2, _Layout.y - y);
                color.rgb = lerp(color.rgb, _UnderwaterTint.rgb * (0.5 + light), amount);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }
    }
}
