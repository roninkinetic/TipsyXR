Shader "TipsyXR/PixelProp"
{
    Properties
    {
        [MainTexture] _MainTex ("Art", 2D) = "white" {}
        _ArtRect ("Source Rectangle", Vector) = (0,0,1,1)
        _GlassTex ("Glass Sheen", 2D) = "black" {}
        _HasGlass ("Uses Glass Layer", Float) = 0
        _FillLine ("Fill Height", Range(0, 1)) = 0
        _LiquidColor ("Liquid Color", Color) = (1,1,1,1)
        _LiquidLayerCount ("Liquid Layer Count", Float) = 0
        _Spectral ("Spectral Finish", Float) = 0
        [HideInInspector] _WriteDepth ("Opaque Pixel Depth Write", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite [_WriteDepth]
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_GlassTex);
            SAMPLER(sampler_GlassTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _ArtRect;
                half4 _LiquidColor;
                float4 _LiquidLayers[8];
                half _HasGlass;
                float _FillLine;
                float _LiquidLayerCount;
                half _Spectral;
                half _WriteDepth;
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
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 sourceUV = _ArtRect.xy + input.uv * _ArtRect.zw;
                half4 outline = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sourceUV);
                if (_WriteDepth > .5h)
                {
                    clip(outline.a - .5h);
                    return half4(outline.rgb, 1.0h);
                }
                if (_HasGlass < .5h) return outline;

                // The original glass texture defines where liquid and sheen are visible.
                half4 sheen = SAMPLE_TEXTURE2D(_GlassTex, sampler_GlassTex, sourceUV);
                half liquid = step(.001, _FillLine) * step(input.uv.y, _FillLine) * step(.01h, sheen.a);
                half surface = liquid * step(_FillLine - 2.0 / 78.0, input.uv.y);
                half3 liquidColor = _LiquidColor.rgb;
                if (_LiquidLayerCount > 1.0 && liquid > .5h)
                {
                    // Visit top to bottom so the lowest band containing the pixel wins.
                    [unroll] for (int layer = 7; layer >= 0; layer--)
                    {
                        float4 band = _LiquidLayers[layer];
                        half inside = step(layer + .5, _LiquidLayerCount) * step(input.uv.y, band.a);
                        liquidColor = lerp(liquidColor, (half3)band.rgb, inside);
                    }
                }
                half3 fill = lerp(liquidColor * (.60h + .35h * input.uv.y), liquidColor * 1.25h, surface);
                sheen.rgb = lerp(sheen.rgb, fill, liquid);
                sheen.a = max(sheen.a * .68h, liquid * .9h);

                half under = sheen.a * (1.0h - outline.a);
                half alpha = outline.a + under;
                half3 result = (outline.rgb * outline.a + sheen.rgb * under) / max(alpha, .001h);
                if (_Spectral > .5h)
                {
                    // The original spectral glass uses cyan and violet wisps
                    // without moving the physical glass or its sprite outline.
                    float2 cell = floor(input.uv * float2(73.0, 78.0)) / float2(73.0, 78.0);
                    half wisp = .5h + .5h * sin(cell.y * 18.0 + _Time.y * 3.6 + sin(cell.x * 12.0 + _Time.y));
                    half3 glow = lerp(half3(.45h, .92h, 1.0h), half3(.55h, .65h, 1.0h), wisp * .65h);
                    half luma = dot(result, half3(.299h, .587h, .114h));
                    result = lerp(result, glow * (.28h + luma * .82h), lerp(.30h, .53h, wisp));
                }
                return half4(result, alpha);
            }
            ENDHLSL
        }
    }
}
