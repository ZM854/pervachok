Shader "Pervachok/RetroVhs"
{
    Properties
    {
        _PixelHeight ("Virtual screen height", Range(120, 720)) = 360
        _ColorLevels ("Color levels", Range(8, 64)) = 32
        _Dither ("Dither strength", Range(0, 1)) = 0.3
        _Noise ("Noise strength", Range(0, 0.1)) = 0.015
        _Scanlines ("Scanline strength", Range(0, 0.3)) = 0.04
        _Chroma ("Color offset in pixels", Range(0, 2)) = 0.35
        _Vignette ("Vignette strength", Range(0, 1)) = 0.15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "RetroVhs"

            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM

            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PixelHeight;
                float _ColorLevels;
                float _Dither;
                float _Noise;
                float _Scanlines;
                float _Chroma;
                float _Vignette;
            CBUFFER_END

            float Hash(float2 position)
            {
                return frac(
                    sin(dot(position, float2(127.1, 311.7)))
                    * 43758.5453
                );
            }

            half3 ReadScreen(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(
                    _BlitTexture,
                    sampler_PointClamp,
                    saturate(uv)
                ).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float aspect =
                    _ScaledScreenParams.x / _ScaledScreenParams.y;

                float height = max(1.0, floor(_PixelHeight));
                float width = max(1.0, floor(height * aspect));
                float2 resolution = float2(width, height);

                float2 pixel = floor(input.texcoord * resolution);
                float2 uv = (pixel + 0.5) / resolution;

                float2 colorOffset = float2(
                    _Chroma / resolution.x,
                    0.0
                );

                half3 color = ReadScreen(uv);
                color.r = ReadScreen(uv + colorOffset).r;
                color.b = ReadScreen(uv - colorOffset).b;

                float levels = max(2.0, floor(_ColorLevels));
                float dither = (Hash(pixel) - 0.5) * _Dither;

                color = floor(
                    saturate(color) * (levels - 1.0)
                    + 0.5
                    + dither
                ) / (levels - 1.0);

                float noiseFrame = floor(_Time.y * 12.0);
                float noise = Hash(
                    pixel + float2(noiseFrame * 17.0, noiseFrame * 31.0)
                ) - 0.5;

                color += noise * _Noise;

                float oddLine = fmod(pixel.y, 2.0);
                color *= 1.0 - oddLine * _Scanlines;

                float2 centered = input.texcoord * 2.0 - 1.0;
                float edge = saturate(
                    dot(centered, centered) * 0.5
                );

                color *= 1.0 - edge * _Vignette;

                return half4(saturate(color), 1.0);
            }

            ENDHLSL
        }
    }
}