Shader "TipsyXR/PropGuidanceGlow"
{
    Properties
    {
        [MainTexture] _MainTex ("Original art", 2D) = "white" {}
        _ArtRect ("Source rectangle", Vector) = (0,0,1,1)
        _SourcePixel ("Source texel size", Vector) = (.01,.01,0,0)
        _GlowColor ("Guidance color", Color) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _ArtRect;
                float4 _SourcePixel;
                half4 _GlowColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = _ArtRect.xy + input.uv * _ArtRect.zw;
                return output;
            }

            half SourceAlpha(float2 uv)
            {
                float2 minimum = _ArtRect.xy;
                float2 maximum = minimum + _ArtRect.zw;
                float2 inside = step(minimum, uv) * (1.0 - step(maximum, uv));
                return inside.x * inside.y * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
            }

            half Spread(float2 uv, float2 spread)
            {
                return max(max(SourceAlpha(uv + float2(spread.x, 0)), SourceAlpha(uv - float2(spread.x, 0))),
                    max(SourceAlpha(uv + float2(0, spread.y)), SourceAlpha(uv - float2(0, spread.y))));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half art = SourceAlpha(input.uv);
                half edge = Spread(input.uv, _SourcePixel.xy);
                half halo = Spread(input.uv, _SourcePixel.xy * 2.0);
                half pulse = .89h + .11h * sin(_Time.y * 2.35);
                half alpha = max(edge * .89h, halo * .36h) * (1.0h - art) * _GlowColor.a * pulse;
                return half4(_GlowColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
