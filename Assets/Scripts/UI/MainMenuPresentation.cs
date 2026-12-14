using UnityEngine;
using UnityEngine.UI;

namespace SolarSystemAR
{
    /// Places the museum introduction and scan entry inside the available screen area.
    [ExecuteAlways]
    public class MainMenuPresentation : MonoBehaviour
    {
        [SerializeField] private Image artwork;
        [SerializeField] private Button entry;
        private RectTransform artworkArea;
        private Text title;
        private Text instruction;
        private Text startLabel;
        private RawImage sky;
        private Rect previousCanvas, previousSafe;
        private bool dirty = true;

        public void Configure(Image background, Button start)
        {
            artwork = background;
            entry = start;
            artwork.preserveAspect = true;
            artwork.raycastTarget = false;
            var fitter = artwork.GetComponent<AspectRatioFitter>();
            if (fitter == null) fitter = artwork.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            if (artwork.sprite != null) fitter.aspectRatio = artwork.sprite.rect.width / artwork.sprite.rect.height;
            dirty = true;
            ApplyLayout();
        }

        private void OnEnable() { dirty = true; }
        private void LateUpdate() { ApplyLayout(); }

        private void ApplyLayout()
        {
            if (!Application.isPlaying || artwork == null || entry == null || artwork.canvas == null) return;
            var root = artwork.canvas.rootCanvas;
            var canvas = (RectTransform)root.transform;
            var safe = Screen.safeArea;
            if (!dirty && canvas.rect == previousCanvas && safe == previousSafe) return;
            var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, safe.min, camera, out var min)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, safe.max, camera, out var max)) return;

            if (title == null) CreateMuseumContent(canvas);
            previousCanvas = canvas.rect;
            previousSafe = safe;
            dirty = false;

            float width = max.x - min.x;
            float height = max.y - min.y;
            bool landscape = width > height * 1.12f;
            Rect canvasRect = canvas.rect;
            if (sky != null) sky.gameObject.SetActive(landscape);
            if (landscape)
            {
                LayoutLandscape(canvas, canvasRect, min, max);
                return;
            }

            Position(artworkArea, canvasRect, canvasRect.center.x, canvasRect.yMin, canvasRect.width, canvasRect.height);
            title.resizeTextMaxSize = 78;
            instruction.resizeTextMaxSize = 39;
            startLabel.resizeTextMaxSize = 48;
            float copyCenter = (min.x + max.x) * .5f;
            float copyWidth = Mathf.Min(width * .87f, 880f);
            float copyBottom = min.y + Mathf.Max(40f, height * .026f) + Mathf.Min(72f, height * .045f);
            Position((RectTransform)entry.transform, canvasRect, copyCenter, copyBottom, Mathf.Min(420f, copyWidth), 108f);
            Position(instruction.rectTransform, canvasRect, copyCenter, copyBottom + 128f, copyWidth, 105f);
            Position(title.rectTransform, canvasRect, copyCenter, copyBottom + 234f, copyWidth, 105f);
        }

        private void LayoutLandscape(RectTransform canvas, Rect bounds, Vector2 min, Vector2 max)
        {
            // Keep Earth's centre (37% down the portrait artwork) level with the scan prompt.
            float aspect = artwork.sprite.rect.width / artwork.sprite.rect.height;
            float artWidth = Mathf.Clamp(bounds.width * .53f, bounds.height * aspect, bounds.height * .81f);
            float artHeight = artWidth / aspect;
            float bottom = Mathf.Clamp(bounds.center.y - artHeight * .63f, bounds.yMax - artHeight, bounds.yMin);
            Position(artworkArea, bounds, bounds.xMin + artWidth * .5f, bottom, artWidth, artHeight);

            if (sky == null)
            {
                sky = Child("Sky extension", canvas).gameObject.AddComponent<RawImage>();
                sky.transform.SetSiblingIndex(artworkArea.GetSiblingIndex() + 1);
                sky.raycastTarget = false;
                sky.texture = CreateSky();
            }
            float blendStart = bounds.xMin + artWidth * .78f;
            float skyWidth = bounds.xMax - blendStart;
            Position(sky.rectTransform, bounds, bounds.xMax - skyWidth * .5f, bounds.yMin, skyWidth, bounds.height);
            // The fade must finish before the image ends, even on very wide screens.
            sky.uvRect = new Rect(0, 0, skyWidth / artWidth, 1);

            float left = Mathf.Max(min.x, bounds.xMin + artWidth * .96f);
            float width = (max.x - left) * .86f;
            float center = (left + max.x) * .5f;
            float scale = Mathf.Min(1f, width / 1050f, (max.y - min.y) / 1250f);
            float y = (min.y + max.y) * .5f - 278f * scale;
            title.resizeTextMaxSize = Mathf.RoundToInt(168f * scale);
            instruction.resizeTextMaxSize = Mathf.RoundToInt(51f * scale);
            startLabel.resizeTextMaxSize = Mathf.RoundToInt(54f * scale);
            Position(title.rectTransform, bounds, center, y + 337f * scale, width, 220f * scale);
            Position(instruction.rectTransform, bounds, center, y + 229f * scale, width, 96f * scale);
            Position((RectTransform)entry.transform, bounds, center, y, 570f * scale, 148f * scale);
        }

        private static Texture2D CreateSky()
        {
            const int size = 768;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var random = new System.Random(37);
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float fade = Mathf.SmoothStep(0, 1, Mathf.Clamp01(u / .21f));
                for (int y = 0; y < size; y++)
                {
                    float v = y / (float)size - .51f;
                    float light = Mathf.Clamp01(1f - u * .9f - v * v * 2f);
                    int star = random.Next(1800) == 0 ? random.Next(35, 168) : 0;
                    pixels[y * size + x] = new Color32((byte)(3 + star), (byte)(10 + 16 * light + star),
                        (byte)(25 + 35 * light + star), (byte)(255 * fade));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnDestroy()
        {
            if (sky != null) Destroy(sky.texture);
        }

        private void CreateMuseumContent(RectTransform canvas)
        {
            artworkArea = Child("Artwork Area", canvas);
            artworkArea.SetAsFirstSibling();
            artwork.transform.SetParent(artworkArea, false);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title = Label(canvas, "MuseumTitle", Application.productName, font, 78, Color.white);
            title.fontStyle = FontStyle.Bold;
            instruction = Label(canvas, "MuseumStartInstruction",
                "Scan a planet card to bring it to life.", font, 39,
                new Color(.77f, .88f, .97f));

            var icon = entry.GetComponent<ScanEntryIcon>();
            if (icon != null) icon.enabled = false;
            var face = Child("MuseumStartFace", entry.transform).gameObject.AddComponent<Image>();
            Stretch(face.rectTransform);
            face.sprite = LabSkin.Solid;
            face.type = Image.Type.Sliced;
            face.color = new Color(.38f, .89f, 1f);
            entry.targetGraphic = face;
            startLabel = Label(face.transform, "MuseumStartLabel", "Start scanning", font, 48,
                new Color(.025f, .075f, .12f));
            startLabel.fontStyle = FontStyle.Bold;
            Stretch(startLabel.rectTransform);
            entry.transform.SetAsLastSibling();
        }

        private static Text Label(Transform parent, string name, string value, Font font, int size, Color color)
        {
            var text = Child(name, parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = size * 3 / 4;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);
            return host.GetComponent<RectTransform>();
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Position(RectTransform rect, Rect canvas, float center, float bottom, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(.5f, 0f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(center - canvas.xMin, bottom - canvas.yMin);
        }
    }
}
