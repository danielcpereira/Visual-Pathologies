// Gaze-contingent visual field defect.
// Each eye has a loss map (R channel, 0 = normal, 1 = nothing seen). The map is sampled
// with the angle between the pixel's view ray and the gaze, so the defect stays fixed
// on the retina. The loss is drawn as a grey veil with slow mottling, not as a black patch.
Shader "VisualPathologies/GazeMaskOverlay"
{
    Properties
    {
        _FieldMapL ("Field Map Left", 2D) = "black" {}
        _FieldMapR ("Field Map Right", 2D) = "black" {}
        _FieldRange ("Map Half Range (degrees)", Float) = 60
        _GazeDir ("Gaze Direction (World)", Vector) = (0, 0, 1, 0)
        _VeilColor ("Veil Color", Color) = (0.45, 0.45, 0.47, 1)
        _CoreColor ("Dense Core Color", Color) = (0.05, 0.05, 0.06, 1)
        _HazeColor ("Haze Color", Color) = (0.5, 0.5, 0.52, 1)
        _Haze ("Haze (global contrast loss)", Range(0, 1)) = 0
        _NoiseAmount ("Mottling Amount", Range(0, 1)) = 0.25
        _NoiseScale ("Mottling Size (degrees)", Float) = 5
        _NoiseSpeed ("Mottling Speed", Float) = 0.04
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Overlay"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GazeMask"

            // second part writes alpha too, so the veil also covers the passthrough
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FieldMapL);
            SAMPLER(sampler_FieldMapL);
            TEXTURE2D(_FieldMapR);
            SAMPLER(sampler_FieldMapR);

            CBUFFER_START(UnityPerMaterial)
                float4 _GazeDir;
                float _FieldRange;
                half4 _VeilColor;
                half4 _CoreColor;
                half4 _HazeColor;
                float _Haze;
                float _NoiseAmount;
                float _NoiseScale;
                float _NoiseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDir = normalize(input.positionWS - GetCameraPositionWS());
                float3 gazeDir = normalize(_GazeDir.xyz);

                // axes around the gaze, keeping the head's up direction
                float3 headUp = GetWorldToViewMatrix()[1].xyz;
                float3 r = cross(headUp, gazeDir);
                float3 right = r / max(length(r), 1e-4);
                float3 up = cross(gazeDir, right);

                // azimuth / elevation of the pixel relative to the gaze, in degrees
                float z = dot(viewDir, gazeDir);
                float2 ang = float2(atan2(dot(viewDir, right), z), atan2(dot(viewDir, up), z)) * (180.0 / PI);
                float2 uv = ang / (2.0 * _FieldRange) + 0.5;

            #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                uint eye = unity_StereoEyeIndex;
            #else
                uint eye = 0;
            #endif

                float loss;
                if (eye == 0)
                    loss = SAMPLE_TEXTURE2D(_FieldMapL, sampler_FieldMapL, uv).r;
                else
                    loss = SAMPLE_TEXTURE2D(_FieldMapR, sampler_FieldMapR, uv).r;

                // slow mottling, fixed on the retina
                float t = _Time.y * _NoiseSpeed;
                float2 np = ang / max(_NoiseScale, 0.01);
                float n = ValueNoise(np + t) * 0.65 + ValueNoise(np * 2.3 + 17.0 - t * 0.7) * 0.35;

                float lossAlpha = saturate(loss * (1.0 + (n - 0.5) * 2.0 * _NoiseAmount));
                float hazeAlpha = saturate(_Haze * (1.0 + (n - 0.5) * _NoiseAmount));

                // denser parts of the defect get darker
                float3 lossColor = lerp(_VeilColor.rgb, _CoreColor.rgb, smoothstep(0.55, 1.0, loss));

                float alpha = lossAlpha + hazeAlpha * (1.0 - lossAlpha);
                float3 color = (lossColor * lossAlpha + _HazeColor.rgb * hazeAlpha * (1.0 - lossAlpha)) / max(alpha, 1e-4);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
