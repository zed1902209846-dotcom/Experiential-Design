using UnityEngine;
using UnityEngine.UI;

namespace SolarSystemAR
{
    public class MainMenuPresentation : MonoBehaviour
    {
        [SerializeField] private Image artwork;
        [SerializeField] private Button entry;
        private static readonly Color Ink = new Color32(29, 46, 83, 255);
        public static readonly Color Cream = new Color32(255, 250, 241, 255);
        private Canvas root;
        private RectTransform canvas;
        private Sprite capsule;
        private MainMenuArtwork illustration;
        private Text title, instruction, startLabel;
        private Image face;
        private ScanEntryIcon icon;
        private Shadow shadow;
        private Rect previousCanvas, previousSafe;
        private float previousScale;
        private bool opening;

        // The scene also shows the original full cover as a preview in Edit mode.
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
        }

        private void Start()
        {
            root = artwork.canvas.rootCanvas;
            canvas = (RectTransform)root.transform;
            var source = artwork.sprite.texture;
            var fitter = artwork.GetComponent<AspectRatioFitter>();
            if (fitter != null) fitter.enabled = false;
            artwork.sprite = null;
            artwork.color = Cream;
            Stretch(artwork.rectTransform);

            illustration = ScanStyle.RectOf("Clay illustration", canvas).gameObject.AddComponent<MainMenuArtwork>();
            illustration.texture = source;
            illustration.raycastTarget = false;
            Stretch(illustration.rectTransform);
            title = Label(canvas, "Title", "Astro<color=#0F686B>Scape</color>", ScanStyle.Title);
            instruction = Label(canvas, "Instruction", "Scan a planet card to bring it to life.", ScanStyle.Body);
            face = entry.image;
            // Slice only the two middle pixels of the shared circle, so the ends stay round.
            var circle = LabSkin.Circle;
            float border = circle.rect.width * .5f - 1;
            capsule = Sprite.Create(circle.texture, circle.rect, Vector2.one * .5f, 100f, 0,
                SpriteMeshType.FullRect, Vector4.one * border);
            face.sprite = capsule;
            face.type = Image.Type.Sliced;
            face.color = Color.white;
            shadow = face.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(48, 166, 140, 160);
            icon = ScanStyle.RectOf("Scan brackets", entry.transform).gameObject.AddComponent<ScanEntryIcon>();
            icon.color = Ink;
            icon.raycastTarget = false;
            startLabel = Label(entry.transform, "Start label", "Start scanning", ScanStyle.Title);
            entry.transform.SetAsLastSibling();

            var colors = entry.colors;
            colors.normalColor = new Color32(143, 234, 202, 255);
            colors.highlightedColor = new Color32(161, 243, 213, 255);
            colors.selectedColor = colors.normalColor;
            colors.pressedColor = new Color32(88, 211, 178, 255);
            colors.disabledColor = new Color32(191, 236, 221, 255);
            colors.fadeDuration = .065f;
            face.canvasRenderer.SetColor(colors.normalColor);
            entry.colors = colors;
            ApplyLayout();
        }

        private void OnDestroy()
        {
            if (capsule != null) Destroy(capsule);
        }

        private void LateUpdate() => ApplyLayout();

        private void ApplyLayout()
        {
            var safe = Screen.safeArea;
            float scale = root.scaleFactor;
            if (previousCanvas == canvas.rect && previousSafe == safe && previousScale == scale) return;
            Rect area = ScanStyle.Safe(canvas);
            if (area.width <= 0 || area.height <= 0) return;
            previousCanvas = canvas.rect;
            previousSafe = safe;
            previousScale = scale;
            var layout = new MainMenuLayout(area);
            illustration.SetLayout(layout);
            Fit(title, layout.Title);
            Fit(instruction, layout.Instruction);
            Place(face.rectTransform, layout.Button);
            float height = layout.Button.height;
            face.pixelsPerUnitMultiplier = capsule.rect.height / height;
            shadow.effectDistance = new Vector2(0, -height * .045f);
            LayoutLabel();
        }

        public void SetOpening(bool value)
        {
            opening = value;
            entry.interactable = !opening;
            icon.enabled = !opening;
            startLabel.text = opening ? "Opening scanner…" : "Start scanning";
            LayoutLabel();
        }

        private void LayoutLabel()
        {
            Rect button = face.rectTransform.rect;
            float side = button.height * .49f;
            float gap = button.height * .25f;
            float offset = opening ? 0 : (side + gap) * .5f;
            float width = Mathf.Min(button.width * .82f - 2 * offset, button.height * 3.38f);
            Fit(startLabel, new Rect(offset - width * .5f, -button.height * .30f, width, button.height * .60f));
            ScanStyle.Place(icon.rectTransform, -(startLabel.preferredWidth + gap) * .5f, 0, side, side);
        }

        private static void Fit(Text text, Rect bounds)
        {
            // Measure the actual font at a fixed size to avoid cumulative rounding on rotation.
            text.fontSize = 100;
            float size = 100 * bounds.width / Mathf.Max(text.preferredWidth, 1f);
            text.fontSize = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(size, bounds.height * 1.26f)));
            Place(text.rectTransform, bounds);
        }

        private static Text Label(Transform parent, string name, string message, Font font)
        {
            var text = ScanStyle.RectOf(name, parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = message;
            text.color = Ink;
            text.alignment = TextAnchor.MiddleCenter;
            text.alignByGeometry = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform rect, Rect bounds)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = bounds.size;
            rect.anchoredPosition = bounds.center;
        }
    }
}
