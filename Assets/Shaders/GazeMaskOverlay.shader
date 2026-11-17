// Darkens pixels based on their angle to the gaze direction.
// Mode 0 = macular (dark center), Mode 1 = glaucoma (dark edges).
Shader "VisualPathologies/GazeMaskOverlay"
{
    Properties
    {
        _Color ("Mask Color", Color) = (0, 0, 0, 1)
        _GazeDir ("Gaze Direction (World)", Vector) = (0, 0, 1, 0)
        _InnerAngle ("Inner Angle (degrees)", Float) = 5
        _OuterAngle ("Outer Angle (degrees)", Float) = 10
        _MaxOpacity ("Max Opacity", Range(0, 1)) = 1
        _Mode ("Mode", Float) = 0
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

            // second part writes alpha too, so the mask also covers the passthrough
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _GazeDir;
                float _InnerAngle;
                float _OuterAngle;
                float _MaxOpacity;
                float _Mode;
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

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDir = normalize(input.positionWS - GetCameraPositionWS());
                float3 gazeDir = normalize(_GazeDir.xyz);

                float angle = degrees(acos(clamp(dot(viewDir, gazeDir), -1.0, 1.0)));

                float t = smoothstep(_InnerAngle, _OuterAngle, angle);

                float mask = (_Mode < 0.5) ? (1.0 - t) : t;

                return half4(_Color.rgb, mask * _MaxOpacity);
            }
            ENDHLSL
        }
    }
}
