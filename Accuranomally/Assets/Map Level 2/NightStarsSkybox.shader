Shader "Custom/NightStarsSkybox"
{
    Properties
    {
        _SkyTopColor ("Sky Top Color", Color) = (0.01, 0.02, 0.06, 1)
        _HorizonColor ("Horizon Color", Color) = (0.04, 0.07, 0.14, 1)
        _GroundColor ("Ground Color", Color) = (0.01, 0.01, 0.02, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(0.5, 8)) = 2.5

        _StarDensity ("Star Grid Density", Range(40, 200)) = 100
        _StarSize ("Star Size", Range(0.05, 0.25)) = 0.16
        _StarThreshold ("Star Threshold (Kecil = Lebih Banyak)", Range(0.9, 0.999)) = 0.97
        _StarBrightness ("Star Brightness", Range(0.5, 5)) = 2.2
        _TwinkleSpeed ("Twinkle Speed", Range(0, 5)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _SkyTopColor;
                float4 _HorizonColor;
                float4 _GroundColor;
                float _HorizonSharpness;
                float _StarDensity;
                float _StarSize;
                float _StarThreshold;
                float _StarBrightness;
                float _TwinkleSpeed;
            CBUFFER_END

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);

                // Gradien langit malam (atas -> cakrawala -> bawah)
                float horizonFactor = pow(max(0.0001, 1.0 - saturate(abs(dir.y))), _HorizonSharpness);
                float3 skyColor = dir.y >= 0.0
                    ? lerp(_SkyTopColor.rgb, _HorizonColor.rgb, horizonFactor)
                    : lerp(_GroundColor.rgb, _HorizonColor.rgb, horizonFactor);

                // Gambar bintang hanya di atas garis cakrawala
                if (dir.y > 0.0)
                {
                    float3 a = abs(dir);
                    float2 uv;
                    float faceId;

                    if (a.x >= a.y && a.x >= a.z)
                    {
                        uv = dir.yz / a.x;
                        faceId = dir.x > 0.0 ? 0.0 : 1.0;
                    }
                    else if (a.y >= a.x && a.y >= a.z)
                    {
                        uv = dir.xz / a.y;
                        faceId = dir.y > 0.0 ? 2.0 : 3.0;
                    }
                    else
                    {
                        uv = dir.xy / a.z;
                        faceId = dir.z > 0.0 ? 4.0 : 5.0;
                    }

                    float2 grid = (uv * 0.5 + 0.5) * _StarDensity;
                    float2 cell = floor(grid);
                    float2 f = frac(grid);

                    float3 rnd = Hash33(float3(cell, faceId * 17.0));
                    float3 rnd2 = Hash33(float3(cell + 19.19, faceId * 31.0));

                    if (rnd.z > _StarThreshold)
                    {
                        float2 starPos = 0.25 + 0.5 * rnd.xy;
                        float starRadius = _StarSize * lerp(0.5, 1.0, rnd2.z);
                        float dist = length(f - starPos);

                        float starShape = pow(saturate(1.0 - dist / starRadius), 2.0);
                        float twinkle = 0.65 + 0.35 * sin(_Time.y * _TwinkleSpeed + rnd2.x * 62.8318);
                        float3 starTint = lerp(float3(0.75, 0.86, 1.0), float3(1.0, 0.94, 0.82), rnd2.y);

                        // Memudar halus di dekat cakrawala agar menyatu dengan kabut hutan
                        float horizonFade = smoothstep(0.02, 0.25, dir.y);

                        skyColor += starTint * (starShape * twinkle * horizonFade * _StarBrightness);
                    }
                }

                return half4(skyColor, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}