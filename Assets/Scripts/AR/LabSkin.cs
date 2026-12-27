using UnityEngine;

namespace SolarSystemAR
{
    /// 实验面板用的圆角底板和描边：运行时生成九宫格图，不依赖额外的美术资源。
    public static class LabSkin
    {
        // Double the sample density while keeping sliced borders the same size on the canvas.
        private const int Density = 2;
        private const int Size = 64 * Density;
        private const float Radius = 20f * Density;
        private const float RingThickness = 3f * Density;
        private static Sprite solid, ring, circle;

        public static Sprite Solid { get { if (solid == null) solid = Build(false); return solid; } }
        public static Sprite Ring { get { if (ring == null) ring = Build(true); return ring; } }
        /// 抗锯齿实心圆（编号圆点、对错标记底）。
        public static Sprite Circle { get { if (circle == null) circle = BuildCircle(); return circle; } }

        /// 屏幕叠加 UI 的放大倍数（720×1280、Expand 画布）：横屏平板上一个画布单位在屏幕上更小，
        /// 文字和按钮按 1.45 倍绘制，保持和手机竖屏差不多的实际大小。
        public static float TouchScale(Rect safeCanvasRect) =>
            safeCanvasRect.width >= safeCanvasRect.height * 1.12f ? 1.45f : 1f;

        // The scan and quiz canvases have different reference resolutions.
        public static Rect LandscapeContent(Rect safe)
        {
            float inset = safe.height * .04f;
            return Rect.MinMaxRect(safe.xMin + inset, safe.yMin + inset, safe.xMax - inset, safe.yMax - inset);
        }

        private static Sprite Build(bool hollow)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[Size * Size];
            float half = Size * 0.5f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    // 圆角矩形的有向距离：内部为负，边缘 1 像素做抗锯齿。
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - Radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - Radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float distance = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - Radius;
                    float alpha = Mathf.Clamp01(0.5f - distance);
                    if (hollow) alpha *= Mathf.Clamp01(0.5f + distance + RingThickness);
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            float border = Radius + 4f * Density;
            var sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f * Density, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static Sprite BuildCircle()
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            float half = size * .5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = new Vector2(x + .5f - half, y + .5f - half).magnitude - (half - 1f);
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(.5f - distance) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
