using UnityEngine;
using UnityEngine.UI;

namespace VisualPathologies.Menu
{
    // Builds simple UI pieces in code: rounded sprites, condition icons and text.
    public static class UiFactory
    {
        private static Sprite rounded, outline, dot, macularIcon, glaucomaIcon, normalIcon;
        private static Font font;
        private static Material overlay;

        // UI material that draws on top of everything, so nothing in the scene cuts through the menu
        public static Material Overlay
        {
            get
            {
                if (overlay == null)
                {
                    overlay = new Material(Canvas.GetDefaultCanvasMaterial()) { name = "UI Overlay" };
                    overlay.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                    overlay.renderQueue = 4000;
                }
                return overlay;
            }
        }

        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        public static Sprite Rounded => rounded != null ? rounded : (rounded = MakeRounded(false));
        public static Sprite Outline => outline != null ? outline : (outline = MakeRounded(true));
        public static Sprite Dot => dot != null ? dot : (dot = MakeIcon(0));
        public static Sprite MacularIcon => macularIcon != null ? macularIcon : (macularIcon = MakeIcon(1));
        public static Sprite NormalIcon => normalIcon != null ? normalIcon : (normalIcon = MakeIcon(3));
        public static Sprite GlaucomaIcon => glaucomaIcon != null ? glaucomaIcon : (glaucomaIcon = MakeIcon(2));

        public static RectTransform MakeRect(string name, Transform parent, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        public static Image MakeImage(RectTransform r, Sprite sprite, Color color, bool sliced = true)
        {
            Image img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = !sliced;
            img.color = color;
            img.raycastTarget = false;
            img.material = Overlay;
            return img;
        }

        public static Text MakeText(Transform parent, string name, float x, float y, float w, float h,
            string value, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            RectTransform r = MakeRect(name, parent, x, y, w, h);
            Text t = r.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = value;
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.material = Overlay;
            return t;
        }

        // 64 px rounded square, 24 px corners, used 9-sliced. Ring = 4 px outline only.
        private static Sprite MakeRounded(bool ring)
        {
            const int size = 64, radius = 24;
            Texture2D tex = NewTexture(size);
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = RoundedAlpha(x + 0.5f, y + 0.5f, size, radius, 0f);
                if (ring)
                    a *= 1f - RoundedAlpha(x + 0.5f, y + 0.5f, size, radius, 4f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        private static float RoundedAlpha(float px, float py, int size, float radius, float inset)
        {
            float c = size * 0.5f;
            float half = c - inset;
            float r = Mathf.Max(radius - inset, 0.5f);
            float dx = Mathf.Max(Mathf.Abs(px - c) - (half - r), 0f);
            float dy = Mathf.Max(Mathf.Abs(py - c) - (half - r), 0f);
            float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
            return Mathf.Clamp01(0.5f - d);
        }

        // kind 0 = plain white dot, 1 = macular (dark centre), 2 = glaucoma (dark edges), 3 = normal
        private static Sprite MakeIcon(int kind)
        {
            const int size = 128;
            Texture2D tex = NewTexture(size);
            Color32[] px = new Color32[size * size];
            Color top = new Color(0.95f, 0.91f, 0.84f);
            Color bottom = new Color(0.80f, 0.56f, 0.36f);
            float c = size * 0.5f;

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - c) / c, dy = (y + 0.5f - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01((1f - r) * c);

                Color col = Color.white;
                if (kind != 0)
                {
                    col = y > size * 0.55f ? top : bottom;
                    float dark = kind == 1
                        ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.34f, r))
                        : kind == 2 ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.80f, r)) : 0f;
                    col = Color.Lerp(col, new Color(0.06f, 0.05f, 0.05f), dark);
                }
                col.a = alpha;
                px[y * size + x] = col;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Texture2D NewTexture(int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }
    }
}
