using System;
using UnityEngine;

namespace VisualPathologies.Vision
{
    public enum EyeSide { Left, Right }

    // Everything the shader needs for one condition + severity.
    public class FieldProfile
    {
        public Texture2D leftMap;
        public Texture2D rightMap;
        public Color veilColor;
        public Color coreColor;
        public float haze;        // alpha of the global low-contrast veil
        public float noiseAmount; // strength of the slow mottling

        // where the rendered image is blurred (R) and warped (G), one map per eye
        public Texture2D zoneLeft;
        public Texture2D zoneRight;
        public float blurDeg;  // blur radius at full weight
        public float warpDeg;  // displacement at full weight (metamorphopsia)
        public float desat;    // colour loss inside the blurred zone
    }

    // Builds the loss maps. A map is a square texture covering +-MapRange degrees around
    // the gaze: x = azimuth (right is positive), y = elevation (up is positive).
    // Value = loss, 0 is normal vision and 1 is nothing seen.
    public static class FieldMapFactory
    {
        public const float MapRange = 60f;
        private const int MapSize = 128;

        // Macular degeneration: central scotoma, size in degrees at half loss.
        // Measured scotomas in AMD patients are roughly 10-14 degrees across; enlarged here so the effect is easy to see.
        private static readonly float[] amdDiameter = { 9f, 15f, 20f };
        private static readonly float[] amdPeak = { 0.88f, 0.98f, 1.0f };
        private static readonly float[] amdHaze = { 0.06f, 0.10f, 0.14f };
        private const float AmdAspect = 0.75f;        // height / width

        // Blur, distortion and colour loss of the rendered image (virtual content only).
        // Blur radius is in degrees: 0.3 / 0.7 / 1.2 corresponds roughly to a visual acuity of
        // 20/60, 20/140 and 20/240. Distortion is the size of the wobble of straight lines.
        private static readonly float[] amdBlurDeg = { 0.3f, 0.7f, 1.2f };
        private static readonly float[] amdWarpDeg = { 0.5f, 1.2f, 2.0f };
        private static readonly float[] amdDesat = { 0.10f, 0.30f, 0.55f };

        // glaucoma blurs inside the defects, mostly at the edges of the field
        private static readonly float[] glaucomaBlurDeg = { 0.15f, 0.35f, 0.6f };
        private static readonly float[] glaucomaDesat = { 0f, 0.15f, 0.30f };
        private const float AmdIrregularity = 0.2f;

        // Glaucoma: arcuate defects. Each one follows an ellipse that starts at the blind spot
        // (about 15 degrees on the temporal side), goes over or under fixation and ends near the
        // nasal horizontal meridian, getting wider towards the nose.
        // "main" is the arc in the worse half of each eye, "other" the one in the opposite half.
        private struct Arc
        {
            public float peak, tStart, tEnd, widthStart, widthEnd; // tStart / tEnd along the arc (0 = blind spot, 1 = nasal end)

            public Arc(float peak, float tStart, float tEnd, float widthStart, float widthEnd)
            {
                this.peak = peak;
                this.tStart = tStart;
                this.tEnd = tEnd;
                this.widthStart = widthStart;
                this.widthEnd = widthEnd;
            }
        }

        private const float ArcCenterX = 3f;
        private const float ArcA = 18.5f;
        private const float ArcB = 15f;
        private const float ArcEndAngle = 8f;
        private const int ArcSamples = 48;

        private static readonly Arc[] mainArc =
        {
            new Arc(0.60f, 0.30f, 0.80f, 2.5f, 4.0f),
            new Arc(0.88f, -0.05f, 1.05f, 3.5f, 6.5f),
            new Arc(0.98f, -0.15f, 1.15f, 4.5f, 8.5f)
        };

        private static readonly Arc[] otherArc =
        {
            new Arc(0f, 0f, 1f, 2.0f, 3.0f),
            new Arc(0.55f, 0.30f, 0.85f, 3.0f, 4.5f),
            new Arc(0.92f, -0.15f, 1.15f, 4.5f, 7.5f)
        };

        // loss of the outer field, nasal side first
        private static readonly float[] peripheryPeak = { 0f, 0.5f, 0.95f };
        private static readonly float[] peripheryNasal = { 40f, 30f, 16f };
        private static readonly float[] peripheryTemporal = { 50f, 40f, 34f };
        private const float PeripheryWidth = 16f;

        // the band grows faster toward the outer field than toward fixation
        private static readonly float[] outerWidthScale = { 1f, 1.5f, 2.4f };

        // glaucoma loses contrast first
        private static readonly float[] glaucomaHaze = { 0.06f, 0.10f, 0.16f };

        private static Vector2[] arcCurve;

        public static FieldProfile Build(VisionCondition condition, Severity severity)
        {
            int i = (int)severity;

            if (condition == VisionCondition.MacularDegeneration)
            {
                Texture2D zoneL, zoneR;
                Texture2D mapL = BuildAmd(i, EyeSide.Left, out zoneL);
                Texture2D mapR = BuildAmd(i, EyeSide.Right, out zoneR);
                return new FieldProfile
                {
                    leftMap = mapL,
                    rightMap = mapR,
                    zoneLeft = zoneL,
                    zoneRight = zoneR,
                    veilColor = new Color(0.05f, 0.05f, 0.06f),
                    coreColor = new Color(0.01f, 0.01f, 0.01f),
                    haze = amdHaze[i],
                    noiseAmount = 0.12f,
                    blurDeg = amdBlurDeg[i],
                    warpDeg = amdWarpDeg[i],
                    desat = amdDesat[i]
                };
            }

            if (condition == VisionCondition.Glaucoma)
            {
                // glaucoma looks pale and washed out, so no dark core
                Color veil = new Color(0.05f, 0.05f, 0.06f);
                Texture2D zoneL, zoneR;
                Texture2D mapL = BuildGlaucoma(i, EyeSide.Left, out zoneL);
                Texture2D mapR = BuildGlaucoma(i, EyeSide.Right, out zoneR);
                return new FieldProfile
                {
                    leftMap = mapL,
                    rightMap = mapR,
                    zoneLeft = zoneL,
                    zoneRight = zoneR,
                    veilColor = veil,
                    coreColor = new Color(0.01f, 0.01f, 0.01f),
                    haze = glaucomaHaze[i],
                    noiseAmount = 0.1f,
                    blurDeg = glaucomaBlurDeg[i],
                    warpDeg = 0f,
                    desat = glaucomaDesat[i]
                };
            }

            return null;
        }

        private static Texture2D BuildAmd(int i, EyeSide eye, out Texture2D zone)
        {
            float a = amdDiameter[i] * 0.5f;
            float b = a * AmdAspect;

            // the two eyes are not identical
            Vector2 offset = eye == EyeSide.Left ? new Vector2(-0.4f, -0.3f) : new Vector2(0.3f, -0.2f);
            int seed = eye == EyeSide.Left ? 11 : 23;

            // distance to the lesion centre, 1 = edge of the scotoma
            Func<float, float, float> distance = (x, y) =>
            {
                float xe = (x - offset.x) / a;
                float ye = (y - offset.y) / b;
                float d = Mathf.Sqrt(xe * xe + ye * ye);

                // irregular edge
                float n = ValueNoise(xe * 1.2f + 5f, ye * 1.2f + 5f, seed);
                return d * (1f + AmdIrregularity * (n * 2f - 1f));
            };

            // blur reaches a bit past the scotoma, distortion is wider (it surrounds the lesion)
            zone = FillZone((x, y) =>
            {
                float d = distance(x, y);
                return new Vector2(1f - Smooth(0.8f, 2.2f, d), 1f - Smooth(0.5f, 2.8f, d));
            }, eye == EyeSide.Left ? "AMD_Zone_L" : "AMD_Zone_R");

            return Fill((x, y) => amdPeak[i] * (1f - Smooth(0.85f, 1.5f, distance(x, y))),
                eye == EyeSide.Left ? "AMD_L" : "AMD_R");
        }

        private static Vector2[] GetArcCurve()
        {
            if (arcCurve != null)
                return arcCurve;

            arcCurve = new Vector2[ArcSamples];
            for (int k = 0; k < ArcSamples; k++)
            {
                float phi = Mathf.Lerp(180f, ArcEndAngle, k / (ArcSamples - 1f)) * Mathf.Deg2Rad;
                arcCurve[k] = new Vector2(ArcCenterX + ArcA * Mathf.Cos(phi), ArcB * Mathf.Sin(phi));
            }
            return arcCurve;
        }

        private static Texture2D BuildGlaucoma(int i, EyeSide eye, out Texture2D zone)
        {
            // left eye: worse above fixation, right eye: worse below
            bool mainAbove = eye == EyeSide.Left;
            float nasal = eye == EyeSide.Left ? 1f : -1f;
            int seed = eye == EyeSide.Left ? 31 : 47;
            Vector2[] curve = GetArcCurve();

            Func<float, float, float> loss = (x, y) =>
            {
                float xn = x * nasal; // nasal side is positive
                float ay = Mathf.Abs(y);
                float arc = 0f;

                if (Mathf.Abs(xn) < 50f && ay < 40f)
                {
                    // soft switch between the worse and the better hemifield, so no straight cut on the meridian
                    float wMain = Smooth(-5f, 5f, mainAbove ? y : -y);
                    Arc a = mainArc[i];
                    Arc b = otherArc[i];
                    Arc spec = new Arc(
                        Mathf.Lerp(b.peak, a.peak, wMain),
                        Mathf.Lerp(b.tStart, a.tStart, wMain),
                        Mathf.Lerp(b.tEnd, a.tEnd, wMain),
                        Mathf.Lerp(b.widthStart, a.widthStart, wMain),
                        Mathf.Lerp(b.widthEnd, a.widthEnd, wMain));

                    // nearest point on the arc
                    float best = float.MaxValue;
                    int nearest = 0;
                    for (int k = 0; k < ArcSamples; k++)
                    {
                        float dx = xn - curve[k].x;
                        float dy = ay - curve[k].y;
                        float d2 = dx * dx + dy * dy;
                        if (d2 < best)
                        {
                            best = d2;
                            nearest = k;
                        }
                    }

                    float t = nearest / (ArcSamples - 1f);
                    float w = Mathf.Lerp(spec.widthStart, spec.widthEnd, t);

                    float ex = (xn - ArcCenterX) / ArcA;
                    float ey = ay / ArcB;
                    float outside = Smooth(0.85f, 1.15f, ex * ex + ey * ey);
                    w *= Mathf.Lerp(1f, outerWidthScale[i], outside);

                    // irregular edge and patchy density
                    float edge = ValueNoise(x * 0.2f + 3f, y * 0.2f + 3f, seed + 5);
                    float d = Mathf.Sqrt(best) * (1f + 0.25f * (edge * 2f - 1f));
                    float patch = 1f + 0.18f * (ValueNoise(x * 0.18f, y * 0.18f, seed) * 2f - 1f);

                    float radial = 1f - Smooth(0.8f, 1.4f, d / w);
                    float along = Smooth(spec.tStart - 0.12f, spec.tStart + 0.12f, t) * (1f - Smooth(spec.tEnd - 0.12f, spec.tEnd + 0.12f, t));
                    arc = spec.peak * radial * along * patch;
                }

                float r = Mathf.Sqrt(xn * xn + y * y);
                float start = Mathf.Lerp(peripheryTemporal[i], peripheryNasal[i], Smooth(-10f, 10f, xn));
                float periphery = peripheryPeak[i] * Smooth(start, start + PeripheryWidth, r);

                return Mathf.Max(arc, periphery);
            };

            // blur follows the defect itself, no distortion
            zone = FillZone((x, y) => new Vector2(Mathf.Clamp01(loss(x, y) * 1.2f), 0f),
                eye == EyeSide.Left ? "Glaucoma_Zone_L" : "Glaucoma_Zone_R");

            return Fill(loss, eye == EyeSide.Left ? "Glaucoma_L" : "Glaucoma_R");
        }

        private static Texture2D Fill(Func<float, float, float> loss, string name)
        {
            byte[] data = new byte[MapSize * MapSize];

            for (int j = 0; j < MapSize; j++)
            {
                float y = ((j + 0.5f) / MapSize * 2f - 1f) * MapRange;
                for (int k = 0; k < MapSize; k++)
                {
                    float x = ((k + 0.5f) / MapSize * 2f - 1f) * MapRange;
                    data[j * MapSize + k] = (byte)Mathf.RoundToInt(Mathf.Clamp01(loss(x, y)) * 255f);
                }
            }

            Texture2D tex = new Texture2D(MapSize, MapSize, TextureFormat.R8, false, true);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixelData(data, 0);
            tex.Apply(false, true);
            return tex;
        }

        // two channels: x = blur weight, y = distortion weight
        private static Texture2D FillZone(Func<float, float, Vector2> zone, string name)
        {
            byte[] data = new byte[MapSize * MapSize * 2];

            for (int j = 0; j < MapSize; j++)
            {
                float y = ((j + 0.5f) / MapSize * 2f - 1f) * MapRange;
                for (int k = 0; k < MapSize; k++)
                {
                    float x = ((k + 0.5f) / MapSize * 2f - 1f) * MapRange;
                    Vector2 v = zone(x, y);
                    int o = (j * MapSize + k) * 2;
                    data[o] = (byte)Mathf.RoundToInt(Mathf.Clamp01(v.x) * 255f);
                    data[o + 1] = (byte)Mathf.RoundToInt(Mathf.Clamp01(v.y) * 255f);
                }
            }

            Texture2D tex = new Texture2D(MapSize, MapSize, TextureFormat.RG16, false, true);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixelData(data, 0);
            tex.Apply(false, true);
            return tex;
        }

        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144665);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float fx = x - xi;
            float fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);

            float a = Hash(xi, yi, seed);
            float b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed);
            float d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
    }
}
