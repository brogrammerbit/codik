Shader "Custom/URP/OilSurface"
{
    Properties
    {
        _BaseColor("Oil Color", Color) = (0.65, 0.35, 0.08, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.9

        _WaveStrength("Wave Strength", Range(0, 0.3)) = 0.08
        _WaveFrequency("Wave Frequency", Float) = 80
        _WaveSpeed("Wave Speed", Float) = 6

        _RippleAmount("Ripple Amount", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "OilSurface"

            Tags
            {
                "LightMode" = "UniversalForward"
            }

            ZWrite On
            Cull Back

            HLSLPROGRAM

            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;

                float _WaveStrength;
                float _WaveFrequency;
                float _WaveSpeed;
                float _RippleAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                half3 normalOS : TEXCOORD2;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionOS = input.positionOS.xyz;

                output.positionWS =
                    TransformObjectToWorld(input.positionOS.xyz);

                output.positionCS =
                    TransformWorldToHClip(output.positionWS);

                output.normalOS = input.normalOS;

                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 point = input.positionOS.xz;

                float distanceFromCenter = length(point);

                float2 direction =
                    point / max(distanceFromCenter, 0.0001);

                float wave = cos(
                    distanceFromCenter * _WaveFrequency
                    - _Time.y * _WaveSpeed
                );

                float attenuation =
                    saturate(1.0 - distanceFromCenter);

                float strength =
                    wave *
                    _WaveStrength *
                    _RippleAmount *
                    attenuation;

                float topMask = smoothstep(
                    0.8, 1.0, input.normalOS.y
                );

                float3 rippleNormal = normalize(
                    float3(
                        direction.x * strength,
                        1.0,
                        direction.y * strength
                    )
                );

                float3 normalOS = normalize(
                    lerp(
                        input.normalOS,
                        rippleNormal,
                        topMask
                    )
                );

                InputData inputData = (InputData)0;

                inputData.positionWS = input.positionWS;

                inputData.normalWS =
                    TransformObjectToWorldNormal(normalOS);

                inputData.viewDirectionWS =
                    GetWorldSpaceNormalizeViewDir(
                        input.positionWS
                    );

                inputData.bakedGI =
                    SampleSH(inputData.normalWS);

                inputData.shadowMask = half4(1,1,1,1);

                inputData.normalizedScreenSpaceUV =
                    GetNormalizedScreenSpaceUV(
                        input.positionCS
                    );

                SurfaceData surfaceData = (SurfaceData)0;

                surfaceData.albedo = _BaseColor.rgb;
                surfaceData.metallic = 0;
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;

                return UniversalFragmentPBR(
                    inputData,
                    surfaceData
                );
            }

            ENDHLSL
        }
    }

    FallBack Off
}