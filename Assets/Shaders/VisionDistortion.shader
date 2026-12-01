// Gaze-contingent blur and distortion of the rendered image (virtual content only,
// the passthrough is composited by the system and cannot be touched).
// Used by VisionDistortionFeature as a full screen pass. Everything comes from globals set
// by VisionEffectController, so the material itself has no properties.
//
// Zone map per eye (RG): R = blur weight, G = distortion weight. It is sampled with the angle
// between the pixel's view ray and the gaze, like the loss maps of GazeMaskOverlay.
Shader "VisualPathologies/VisionDistortion"
{
    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "VisionDistortion"

            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_DistZoneL);
            TEXTURE2D(_DistZoneR);

            float4 _DistGazeDir;
            float _DistRange;
            float _DistBlurDeg;
            float _DistWarpDeg;
            float _DistDesat;
            float _DistFlipY;

            #define MAX_TAPS 12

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

            // world direction of the view ray through a screen position
            float3 PixelDir(float2 uv)
            {
                if (_DistFlipY > 0.5)
                    uv.y = 1.0 - uv.y;

                float3 posWS = ComputeWorldSpacePosition(uv, 0.5, UNITY_MATRIX_I_VP);
                return normalize(posWS - GetCameraPositionWS());
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;

                float3 viewDir = PixelDir(uv);
                float3 gazeDir = normalize(_DistGazeDir.xyz);

                // axes around the gaze, keeping the head's up direction (same as GazeMaskOverlay)
                float3 headUp = GetWorldToViewMatrix()[1].xyz;
                float3 r = cross(headUp, gazeDir);
                float3 right = r / max(length(r), 1e-4);
                float3 up = cross(gazeDir, right);

                // azimuth / elevation relative to the gaze, in degrees
                float z = dot(viewDir, gazeDir);
                float2 ang = float2(atan2(dot(viewDir, right), z), atan2(dot(viewDir, up), z)) * (180.0 / PI);
                float2 mapUV = ang / (2.0 * _DistRange) + 0.5;

            #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                uint eye = unity_StereoEyeIndex;
            #else
                uint eye = 0;
            #endif

                float2 zone;
                if (eye == 0)
                    zone = SAMPLE_TEXTURE2D_LOD(_DistZoneL, sampler_LinearClamp, mapUV, 0).rg;
                else
                    zone = SAMPLE_TEXTURE2D_LOD(_DistZoneR, sampler_LinearClamp, mapUV, 0).rg;

                float blurW = zone.x;
                float warpW = zone.y;

                // most pixels are outside the zones: one fetch and done
                if (blurW < 0.004 && warpW < 0.004)
                    return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);

                // how many degrees one unit of uv is here, measured with the same inverse matrix
                const float uvStep = 0.01;
                float3 dirX = PixelDir(uv + float2(uvStep, 0.0));
                float3 dirY = PixelDir(uv + float2(0.0, uvStep));
                float2 degPerUv = float2(acos(saturate(dot(viewDir, dirX))), acos(saturate(dot(viewDir, dirY))))
                                  * (180.0 / PI) / uvStep;
                float2 uvPerDeg = 1.0 / max(degPerUv, 1e-3);

                // metamorphopsia: straight lines wobble. Smooth noise plus a slow wave, fixed on the retina
                float2 np = ang * 0.2;
                float2 n = float2(ValueNoise(np + 3.7), ValueNoise(np + 19.1)) * 2.0 - 1.0;
                float2 wave = float2(sin(ang.y * 0.85 + 1.3), sin(ang.x * 0.75 + 0.4));
                float2 shiftDeg = (n * 0.75 + wave * 0.35) * (_DistWarpDeg * warpW);
                float2 suv = uv + shiftDeg * uvPerDeg;

                // blur: disc of taps, rotated per pixel so there are no ghost copies
                float radiusDeg = _DistBlurDeg * blurW;
                float radiusPx = radiusDeg * uvPerDeg.x * _ScreenParams.x;

                float4 col;
                if (radiusPx < 0.8)
                {
                    col = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, suv, 0);
                }
                else
                {
                    int taps = radiusPx < 3.0 ? 6 : MAX_TAPS;
                    float rot = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715)))) * 6.2831853;

                    col = 0;
                    for (int i = 0; i < taps; i++)
                    {
                        float rr = sqrt((i + 0.5) / taps);
                        float a = i * 2.399963 + rot;
                        float2 o = float2(cos(a), sin(a)) * rr * radiusDeg * uvPerDeg;
                        col += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, suv + o, 0);
                    }
                    col /= taps;
                }

                // washed out colours inside the blurred zone
                float g = dot(col.rgb, float3(0.299, 0.587, 0.114));
                col.rgb = lerp(col.rgb, g.xxx, saturate(_DistDesat * blurW));

                return col;
            }
            ENDHLSL
        }
    }
}
