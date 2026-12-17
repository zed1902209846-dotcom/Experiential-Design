using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace SolarSystemAR
{
    // Shared by the scanner's independent 720 x 1280 Expand canvases.
    public static class ScanStyle
    {
        public static readonly Color Paper = new Color32(255,253,246,255);
        public static readonly Color Ink = new Color32(39,55,84,255);
        public static readonly Color Soft = new Color32(72,88,110,255);
        public static readonly Color Mint = new Color32(159,239,206,255);
        public static readonly Color Teal = new Color32(20,83,69,255);
        public static readonly Color Lilac = new Color32(233,226,255,255);
        public static readonly Color Purple = new Color32(82,70,123,255);
        public static readonly Color Honey = new Color32(255,218,102,255);
        public static readonly Color Sky = new Color32(216,239,255,255);
        public static readonly Color Vanilla = new Color32(255,237,191,255);
        private static Font title, body;
        public static Font Title => title != null ? title : title = Load("Baloo");
        public static Font Body => body != null ? body : body = Load("Nunito");
        private static Font Load(string key) => Resources.Load<Font>("UI/Scan/" + key)
            ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static bool Wide(Rect safe) => safe.width > safe.height * 1.08f;
        public static float Scale(Rect safe) => Mathf.Clamp(safe.width / 1250f, .89f, 1.55f);
        public static float Gutter(Rect safe) => Mathf.Min(safe.width, safe.height) * .03f;
        public static bool Compact(Rect safe) => safe.width < 888f;
        public static float DockScale(Rect safe) => Compact(safe)
            ? Mathf.Min(1,(safe.width - Gutter(safe)*2)/664f)
            : Mathf.Min(Scale(safe), (safe.width - Gutter(safe)*2)/1090f);
        public static float DockHeight(Rect safe) => (Compact(safe) ? 200f : 118f) * DockScale(safe);
        public static float Bottom(Rect safe) => Gutter(safe) + DockHeight(safe) + 16f;
        // Use the guide's space, leaving Move, Spin and Return accessible.
        public static Rect LabStrip(Rect safe)
        {
            float pad = Gutter(safe), scale = DockScale(safe);
            float inner = safe.width - 2 * pad;
            bool narrow = Compact(safe);
            float width = narrow ? inner : (Mathf.Min(860, inner / scale - 295) - 410) * scale;
            return new Rect(safe.xMin + pad, safe.yMin + pad + (narrow ? 112 : 9) * scale,
                width, (narrow ? 88 : 100) * scale);
        }
        // Both canvases use the same Expand coordinates. On narrow screens the
        // toolbar sits above the experiment, still against the right edge.
        public const float ToolWidth = 270f;
        public const float ToolHeight = 310f;
        public static Rect ComparisonArea(Rect safe, out Rect tools)
        {
            float pad = Gutter(safe);
            float scale = Mathf.Min(DockScale(safe), Mathf.Min(1.25f, safe.height / 680f));
            float w = ToolWidth * scale, h = ToolHeight * scale;
            float right = safe.xMax - pad, bottom = safe.yMin + pad;
            bool beside = Wide(safe) && safe.width - 2 * pad - w - 16 >= 880;
            tools = new Rect(right - w, bottom, w, h);
            return Rect.MinMaxRect(safe.xMin + pad, bottom, beside ? tools.xMin - 16 : right, safe.yMax - pad);
        }

        public static Rect Safe(RectTransform canvas)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, Screen.safeArea.min, null, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, Screen.safeArea.max, null, out var max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public static RectTransform RectOf(string name, Transform host)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            if (host != null) rect.SetParent(host, false);
            return rect;
        }

        public static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.sizeDelta = new Vector2(w,h);
            r.anchoredPosition = new Vector2(x,y);
        }

        public static Image Fill(RectTransform r, Color color, float radius = 32, bool shadow = false)
        {
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = LabSkin.Solid;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 20f / radius;
            if (shadow) Lift(img);
            return img;
        }

        public static void Lift(Graphic g)
        {
            var shadow = g.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.20f,.13f,.09f,.24f);
            shadow.effectDistance = new Vector2(0,-6);
        }

        public static RawImage Icon(Transform host, string key, float size, float x = 0, float y = 0)
        {
            var img = RectOf(key + "Icon", host).gameObject.AddComponent<RawImage>();
            img.texture = Resources.Load<Texture2D>("UI/Scan/" + key);
            img.raycastTarget = false;
            Place(img.rectTransform, x,y,size,size);
            return img;
        }

        public static Text Copy(Transform host, string message, int size, bool heading = false)
        {
            var t = RectOf("Label",host).gameObject.AddComponent<Text>();
            t.font = heading ? Title : Body;
            t.text = message;
            t.color = heading ? Ink : Soft;
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = size;
            t.resizeTextMinSize = Mathf.Min(19, size);
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return t;
        }

        public static Image Action(Transform host, string key, string message, Color color, UnityAction click,
            float w, float h, int size = 30, bool shadow = false)
        {
            var rect = RectOf(key,host);
            rect.sizeDelta = new Vector2(w,h);
            var img = Fill(rect,color,h/2,shadow);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(click);
            if (message == null)
            {
                img.sprite = LabSkin.Circle;
                img.type = Image.Type.Simple;
                Icon(rect,key,h*.54f);
            }
            else
            {
                float iconSize = size * 1.22f;
                Icon(rect,key,iconSize,-w/2 + iconSize/2 + 18);
                var label = Copy(rect,message,size,true);
                Place(label.rectTransform,iconSize/2+5,0,w-iconSize-36,h-4);
            }
            return img;
        }
    }
}
