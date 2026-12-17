using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SolarSystemAR
{
    public enum PlanetGesture { Resize, Move, Scan }

    /// 行星名称使用屏幕空间，介绍面板则位于行星旁的 AR 世界空间。
    public class PlanetAnnotations : MonoBehaviour
    {
        private class Annotation
        {
            public ScanPlanetContent content;
            public PlanetData.Info info;
            public RectTransform label;
            public Image background, connector;
            public bool tracked;
            public PlanetTapTarget tap;
            public bool visible;
            public Rect screenBounds;
            public Profile profile;
            public bool open;
            public bool panelVisible;
            public bool reportedOpen;
            public Vector2? labelOffset;
            // 实际显示的位置：平滑追向布局结果；null 表示刚出现，直接就位。
            public Vector2? labelShown;
            // 资料面板实际显示的位置：仍然合适就不动，避免跟着追踪抖动。
            public Rect? panelShown;
            public bool panelMoving;
            // 抽屉卡牌排序用：画面上的水平位置和上一次的名次。
            public float deckX;
            public int deckRank = int.MaxValue;
        }

        private class Profile
        {
            public RectTransform panel, viewport, close, track;
            public Canvas canvas;
            public Text title, tagline, body;
            public ScanPlanetContent owner;
            public RectTransform inside;   // 太阳 / 地球的「SEE INSIDE」剖面按钮
            public Text insideLabel;
            public ScrollRect scroll;
            public float lastBodyWidth = -1f;
            public bool resetScroll;
        }

        private readonly Dictionary<ScanPlanetContent, Annotation> annotations = new Dictionary<ScanPlanetContent, Annotation>();
        private readonly HashSet<int> pressedPointers = new HashSet<int>();
        private readonly List<Rect> labelRects = new List<Rect>();
        private readonly List<Annotation> openAnnotations = new List<Annotation>();
        private readonly List<Rect> layoutObstacles = new List<Rect>();
        private GravityJumpComparison gravityLab;
        private SunQuizMode quiz;
        private PlanetCutaway cutaway;
        // 资料展示方式：底部抽屉（默认）；关掉则回到星球旁边的浮动面板，方便对比。
        [SerializeField] private bool useDrawer = true;
        private PlanetInfoDrawer drawer;
        private readonly Color accent = new Color(0.32f, 0.88f, 0.96f);
        private RectTransform canvasRect;
        private Font font;
        private Texture2D profileAtlas;
        private ARScanUIController scanUI;
        private readonly Dictionary<string, Sprite> profileSkins = new Dictionary<string, Sprite>();
        // Art 图集：从左到右、从上到下；不依赖 PlanetData.All 的顺序。
        private static readonly string[] skinIds =
        {
            "mercury", "venus", "earth", "mars", "jupiter",
            "saturn", "uranus", "neptune", "sun", "solarsystem"
        };
        private Annotation lastOpened;
        private float suppressTapUntil;

        public event System.Action<PlanetData.Info> ProfileOpened;

        public bool SpinMode => scanUI != null && scanUI.SpinMode;
        public bool InputBlocked => (scanUI != null && scanUI.Blocked) || (quiz != null && quiz.Active);
        public int TrackedCount { get; private set; }

        // The most recently moved, still tracked planet is named on the return button.
        public PlanetTapTarget ReturnCandidate(out string name)
        {
            name = null;
            PlanetTapTarget target = null;
            foreach (var a in annotations.Values)
            {
                if (!a.tracked || a.tap == null || !a.tap.Displaced) continue;
                if (target != null && a.tap.LastMoved <= target.LastMoved) continue;
                target = a.tap;
                name = DisplayName(a.info);
            }
            return target;
        }

        public bool IsOpen => openAnnotations.Count > 0;
        public int OpenPanelCount => openAnnotations.Count;
        public string SelectedPlanetId => lastOpened != null ? lastOpened.info.id : null;
        public bool CanOpenFromTap
        {
            get
            {
                if (TouchCount() >= 2) suppressTapUntil = Time.unscaledTime + 0.25f;
                return !InputBlocked && Time.unscaledTime >= suppressTapUntil;
            }
        }

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            profileAtlas = Resources.Load<Texture2D>("UI/PlanetInfoPanels");
            scanUI = FindFirstObjectByType<ARScanUIController>();
            cutaway = GetComponent<PlanetCutaway>();
            if (cutaway == null) cutaway = gameObject.AddComponent<PlanetCutaway>();
            if (useDrawer)
            {
                drawer = GetComponent<PlanetInfoDrawer>();
                if (drawer == null) drawer = gameObject.AddComponent<PlanetInfoDrawer>();
                drawer.CloseRequested += CloseDrawer;
                drawer.CurrentChanged += OnDrawerChanged;
            }
            var root = new GameObject("PlanetAnnotations", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasRect = root.GetComponent<RectTransform>();
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            // Expand：手机（比 9:16 更高）与按宽度匹配完全一致；平板和横屏则保证至少有 720×1280 的排版空间。
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        private void Update()
        {
            int touches = TouchCount();
            if (touches >= 2) suppressTapUntil = Time.unscaledTime + 0.25f;
            if (touches == 0) pressedPointers.Clear();
        }

        public void PointerDown(int pointerId)
        {
            pressedPointers.Add(pointerId);
            if (pressedPointers.Count > 1 || TouchCount() >= 2)
                suppressTapUntil = Time.unscaledTime + 0.25f;
        }

        public void PointerUp(int pointerId)
        {
            pressedPointers.Remove(pointerId);
        }

        private static int TouchCount()
        {
            int count = 0;
            var screen = Touchscreen.current;
            if (screen != null)
                foreach (var touch in screen.touches)
                    if (touch.press.isPressed) count++;
            return count;
        }

        public void Track(ScanPlanetContent content, PlanetData.Info info)
        {
            if (!annotations.TryGetValue(content, out var annotation))
            {
                annotation = new Annotation { content = content, info = info };
                var label = NewRect("Name_" + info.id, canvasRect);
                label.sizeDelta = new Vector2(220, 64);
                annotation.background = ScanStyle.Fill(label,ScanStyle.Mint,32,true);
                var line = NewRect("Link_" + info.id,canvasRect);
                line.SetAsFirstSibling();
                annotation.connector = ScanStyle.Fill(line,ScanStyle.Mint,2,true);
                annotation.connector.raycastTarget = false;
                annotation.connector.enabled = false;
                var text = NewText("Name", label, DisplayName(info), 34, ScanStyle.Teal);
                text.font = ScanStyle.Title;
                text.resizeTextForBestFit = true;
                text.resizeTextMaxSize = 34;
                text.resizeTextMinSize = 21;
                Stretch(text.rectTransform, 12, 1, 39, 1);
                text.alignment = TextAnchor.MiddleCenter;
                var next = ScanStyle.Icon(label,"Next",30,-26).rectTransform;
                next.anchorMin = next.anchorMax = new Vector2(1,.5f);
                label.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    Tap(content);
                });
                annotation.label = label;
                annotations.Add(content, annotation);
                AddTapTarget(content);
                annotation.tap = content.Model.GetComponent<PlanetTapTarget>();
            }
            if (!annotation.tracked) TrackedCount++;
            annotation.tracked = true;
            annotation.label.gameObject.SetActive(true);
        }

        public void Untrack(ScanPlanetContent content)
        {
            if (!annotations.TryGetValue(content, out var annotation)) return;
            if (annotation.tracked) TrackedCount--;
            annotation.tracked = false;
            annotation.labelOffset = null;
            annotation.labelShown = null;
            annotation.label.gameObject.SetActive(false);
            annotation.connector.enabled = false;
            if (drawer != null)
            {
                // 卡片拿走：剖面复原；抽屉里那张卡牌在下一次同步时移除，抽屉换到相邻的星球。
                cutaway.Close(content);
                SetOpen(annotation, false);
                return;
            }
            Close(content);
        }

        /// 抽屉模式：openAnnotations 只放抽屉当前那颗星球。
        private void SetOpen(Annotation annotation, bool open)
        {
            annotation.open = open;
            if (!open)
            {
                annotation.reportedOpen = false;
                openAnnotations.Remove(annotation);
                if (lastOpened == annotation) lastOpened = null;
                return;
            }
            foreach (var other in openAnnotations)
                if (other != annotation) { other.open = false; other.reportedOpen = false; }
            openAnnotations.Clear();
            openAnnotations.Add(annotation);
            lastOpened = annotation;
            if (!annotation.reportedOpen)
            {
                annotation.reportedOpen = true;
                ProfileOpened?.Invoke(annotation.info);
            }
        }

        private void OnDrawerChanged(ScanPlanetContent content)
        {
            if (content != null && annotations.TryGetValue(content, out var annotation)) SetOpen(annotation, true);
        }

        /// 关掉整个抽屉：所有剖面一起复原（它们的按钮都在抽屉里）。
        private void CloseDrawer()
        {
            foreach (var annotation in annotations.Values)
            {
                cutaway.Close(annotation.content);
                SetOpen(annotation, false);
            }
            drawer.Hide();
        }

        public void Tap(ScanPlanetContent content)
        {
            if (!CanOpenFromTap || !annotations.TryGetValue(content, out var a) || !a.tracked) return;
            if (gravityLab != null && gravityLab.TryPick(a.info.id)) return;
            Show(content);
        }

        public void Show(ScanPlanetContent content)
        {
            if (!annotations.TryGetValue(content, out var annotation) || !annotation.tracked) return;
            if (drawer != null)
            {
                if (drawer.Showing && drawer.Current == content) { CloseDrawer(); return; }
                drawer.Show(annotation.info, content);
                SetOpen(annotation, true);
                return;
            }
            if (annotation.profile == null) annotation.profile = BuildPanel(annotation);
            lastOpened = annotation;
            if (!annotation.open)
            {
                annotation.open = true;
                annotation.profile.resetScroll = true;
            }
            else openAnnotations.Remove(annotation);
            openAnnotations.Add(annotation);
            LateUpdate();
        }

        public void Close(ScanPlanetContent content)
        {
            if (!annotations.TryGetValue(content, out var annotation)) return;
            annotation.open = false;
            annotation.reportedOpen = false;
            openAnnotations.Remove(annotation);
            if (drawer != null && drawer.Current == content)
            {
                CloseDrawer();
                return;
            }
            cutaway.Close(content);
            if (annotation.profile != null) HideProfile(annotation);
            if (lastOpened == annotation)
                lastOpened = openAnnotations.Count > 0 ? openAnnotations[openAnnotations.Count - 1] : null;
        }

        public void Close()
        {
            while (openAnnotations.Count > 0) Close(openAnnotations[openAnnotations.Count - 1].content);
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            if (camera == null || canvasRect == null)
            {
                foreach (var annotation in openAnnotations)
                    if (annotation.profile != null) HideProfile(annotation);
                return;
            }
            if (camera.GetComponent<PhysicsRaycaster>() == null)
                camera.gameObject.AddComponent<PhysicsRaycaster>();

            if (quiz == null) quiz = GetComponent<SunQuizMode>();
            Rect safe = SafeRect();
            layoutObstacles.Clear();
            labelRects.Clear();
            foreach (var annotation in annotations.Values)
            {
                annotation.visible = annotation.tracked && annotation.content != null
                    && annotation.content.TryGetScreenBounds(camera, canvasRect, out annotation.screenBounds);
                annotation.panelVisible = false;
                if (annotation.visible) layoutObstacles.Add(annotation.screenBounds);
            }
            if (gravityLab == null) gravityLab = GetComponent<GravityJumpComparison>();
            if (gravityLab != null) layoutObstacles.AddRange(gravityLab.ScreenExclusions);
            if (quiz == null) quiz = GetComponent<SunQuizMode>();
            if (quiz != null) layoutObstacles.AddRange(quiz.ScreenExclusions);
            layoutObstacles.AddRange(cutaway.ScreenExclusions);
            if (drawer != null)
            {
                SyncDeck();
                if (drawer.ScreenRect.height > 0) layoutObstacles.Add(drawer.ScreenRect);
            }


            // 横屏平板上资料面板整体放大（文字、按钮一起），而不是只把面板拉大、字还是手机大小。
            float uiScale = LabSkin.TouchScale(safe);
            var preferred = new Vector2(320f, openAnnotations.Count == 1 ? 400f : 340f) * uiScale;
            // Give the most recently tapped planet priority when left-side space is shared.
            for (int i = openAnnotations.Count - 1; i >= 0; i--)
            {
                var annotation = openAnnotations[i];
                if (drawer != null) break;   // 抽屉固定在屏幕底部，不需要在星球旁边找位置
                var profile = annotation.profile;
                if (!annotation.visible
                    || !PlanetPanelLayout.PlaceProfileToLeft(safe, annotation.screenBounds, layoutObstacles,
                        labelRects, preferred, out Rect rect))
                {
                    HideProfile(annotation);
                    continue;
                }
                rect = annotation.panelShown.HasValue
                    ? PlanetPanelLayout.Steady(annotation.panelShown.Value, rect, safe, annotation.screenBounds,
                        layoutObstacles, labelRects, ref annotation.panelMoving, Time.unscaledDeltaTime)
                    : rect;
                if (!PositionProfile(profile, annotation.content.AnchorWorldPosition, camera, rect, uiScale))
                {
                    HideProfile(annotation);
                    continue;
                }
                annotation.panelShown = rect;
                annotation.panelVisible = true;
                labelRects.Add(rect);
                if (!annotation.reportedOpen)
                {
                    annotation.reportedOpen = true;
                    ProfileOpened?.Invoke(annotation.info);
                }
            }

            foreach (var annotation in annotations.Values)
            {
                annotation.connector.enabled = false;
                if (!annotation.visible || annotation.panelVisible || (quiz != null && quiz.Active) || (drawer != null && drawer.Current == annotation.content))
                {
                    annotation.label.gameObject.SetActive(false);
                    annotation.labelShown = null;
                    continue;
                }
                Rect labelRect;
                bool placed = PlanetPanelLayout.PlaceLabel(safe, annotation.screenBounds, layoutObstacles, labelRects,
                    annotation.labelOffset, out labelRect);
                annotation.label.gameObject.SetActive(placed);
                if (!placed) { annotation.labelShown = null; continue; }
                annotation.labelShown = annotation.labelShown.HasValue
                    ? PlanetPanelLayout.Follow(annotation.labelShown.Value, labelRect.center, Time.unscaledDeltaTime)
                    : labelRect.center;
                // Smoothing must never carry a label through a newly opened panel or prompt.
                var shown = new Rect(annotation.labelShown.Value - labelRect.size * .5f, labelRect.size);
                if (!PlanetPanelLayout.StillFits(shown, safe, annotation.screenBounds, layoutObstacles, labelRects))
                    annotation.labelShown = labelRect.center;
                else labelRect = shown;
                annotation.label.sizeDelta = labelRect.size;
                annotation.label.anchoredPosition = annotation.labelShown.Value;
                annotation.labelOffset = labelRect.center - annotation.screenBounds.center;
                bool picked = gravityLab != null && gravityLab.PickedId == annotation.info.id;
                annotation.background.color = picked ? ScanStyle.Honey : ScanStyle.Mint;
                if (TrackedCount > 1) ConnectLabel(annotation, labelRect, camera);
                labelRects.Add(labelRect);
            }
        }

        private void ConnectLabel(Annotation a, Rect label, Camera camera)
        {
            var bounds = a.content.BodyWorldBounds;
            var center = camera.WorldToScreenPoint(bounds.center);
            var edge = camera.WorldToScreenPoint(bounds.center + camera.transform.right * bounds.extents.x);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, center, null, out var point);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, edge, null, out var rim);
            if (!canvasRect.rect.Contains(point)) return;
            var dir = (label.center - point).normalized;
            var start = point + dir * (Vector2.Distance(point,rim) + 6);
            float length = Vector2.Distance(start,label.center);
            if (length < label.height * .5f + 18) return;
            var line = a.connector.rectTransform;
            line.anchoredPosition = (start + label.center) * .5f;
            line.sizeDelta = new Vector2(length, 4);
            line.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
            a.connector.color = a.background.color;
            a.connector.enabled = true;
        }

        private readonly List<Annotation> deckOrder = new List<Annotation>();
        private readonly List<PlanetData.Info> deckInfos = new List<PlanetData.Info>();
        private readonly List<ScanPlanetContent> deckContents = new List<ScanPlanetContent>();

        /// 卡牌顺序和星球在画面上从左到右一致；暂时出了画面的星球沿用上次的位置。
        private void SyncDeck()
        {
            deckOrder.Clear();
            foreach (var annotation in annotations.Values)
            {
                if (!annotation.tracked || annotation.content == null) continue;
                if (annotation.visible) annotation.deckX = annotation.screenBounds.center.x;
                deckOrder.Add(annotation);
            }
            // 从上一次的顺序出发，只有明显超过（40 单位以上）才换位，两张卡并排抖动时卡牌不会来回跳。
            deckOrder.Sort((a, b) => a.deckRank != b.deckRank ? a.deckRank.CompareTo(b.deckRank) : a.deckX.CompareTo(b.deckX));
            for (bool swapped = true; swapped;)
            {
                swapped = false;
                for (int i = 1; i < deckOrder.Count; i++)
                {
                    if (deckOrder[i - 1].deckX <= deckOrder[i].deckX + 40f) continue;
                    (deckOrder[i - 1], deckOrder[i]) = (deckOrder[i], deckOrder[i - 1]);
                    swapped = true;
                }
            }
            deckInfos.Clear();
            deckContents.Clear();
            for (int i = 0; i < deckOrder.Count; i++)
            {
                deckOrder[i].deckRank = i;
                deckInfos.Add(deckOrder[i].info);
                deckContents.Add(deckOrder[i].content);
            }
            drawer.Sync(deckInfos, deckContents);
        }

        private static void HideProfile(Annotation annotation)
        {
            if (annotation.profile != null) annotation.profile.panel.gameObject.SetActive(false);
            annotation.panelShown = null;
            annotation.panelMoving = false;
        }

        private void ApplyProfileLayout(Profile profile, float height)
        {
            float header = height < 260 ? Mathf.Min(84, height * 0.5f) : 132;
            bool compact = header <= 100;
            var background = profile.panel.GetComponent<Image>();
            background.pixelsPerUnitMultiplier = compact ? 1.7f : 1f;
            float closeSize = Mathf.Clamp(header - 16, 48, 64);
            profile.close.sizeDelta = new Vector2(closeSize, closeSize);
            TopRect(profile.title.rectTransform, 18, 12, compact ? 82 : 110, compact ? 55 : 52);
            int bodySize = compact ? 24 : 28;
            if (profile.body.fontSize != bodySize)
            {
                profile.body.fontSize = bodySize;
                profile.lastBodyWidth = -1f;
            }
            profile.tagline.gameObject.SetActive(header > 100);
            TopRect(profile.tagline.rectTransform, 18, 72, 28, 48);
            float footer = 14;
            if (profile.inside != null)
            {
                float buttonHeight = compact ? 52 : 64;
                profile.inside.anchorMin = Vector2.zero;
                profile.inside.anchorMax = new Vector2(1, 0);
                profile.inside.offsetMin = new Vector2(18, 14);
                profile.inside.offsetMax = new Vector2(-28, 14 + buttonHeight);
                footer += buttonHeight + 10;
            }
            Stretch(profile.viewport, 18, header, 28, footer);
            profile.track.offsetMin = new Vector2(-14, footer);
            profile.track.offsetMax = new Vector2(-8, -header);
        }

        private bool PositionProfile(Profile profile, Vector3 planetPosition, Camera camera, Rect rect, float uiScale)
        {
            float depth = camera.WorldToScreenPoint(planetPosition).z;
            if (depth <= camera.nearClipPlane || depth >= camera.farClipPlane) return false;

            // The same projected rectangle is used by the world-space canvas and the annotation solver.
            // Placing it at the planet's depth keeps it with the card while its text remains readable.
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, canvasRect.TransformPoint(rect.center));
            Vector2 right = RectTransformUtility.WorldToScreenPoint(null,
                canvasRect.TransformPoint(new Vector2(rect.xMax, rect.center.y)));
            Vector3 position = camera.ScreenToWorldPoint(new Vector3(center.x, center.y, depth));
            Vector3 edge = camera.ScreenToWorldPoint(new Vector3(right.x, right.y, depth));
            profile.canvas.worldCamera = camera;
            profile.panel.SetPositionAndRotation(position, camera.transform.rotation);
            profile.panel.localScale = Vector3.one * (Vector3.Distance(position, edge) * 2f / rect.width * uiScale);
            profile.panel.sizeDelta = rect.size / uiScale;
            ApplyProfileLayout(profile, rect.height / uiScale);
            profile.panel.gameObject.SetActive(true);
            if (profile.insideLabel != null)
                profile.insideLabel.text = cutaway.IsOpen(profile.owner) ? "BACK TO SURFACE" : "SEE INSIDE";
            ResizeBody(profile);
            if (profile.resetScroll)
            {
                Canvas.ForceUpdateCanvases();
                profile.scroll.StopMovement();
                profile.scroll.verticalNormalizedPosition = 1f;
                profile.resetScroll = false;
            }
            return true;
        }

        private void ResizeBody(Profile profile)
        {
            float width = Mathf.Max(1, profile.panel.rect.width - 46);
            if (Mathf.Approximately(profile.lastBodyWidth, width)) return;
            profile.lastBodyWidth = width;
            profile.body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            profile.body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, profile.body.preferredHeight + 16);
        }

        private Rect SafeRect()
        {
            var area = Screen.safeArea;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, area.min, null, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, area.max, null, out var max);
            Rect raw = Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            float pad = ScanStyle.Gutter(raw);
            float bottom = min.y + ScanStyle.Bottom(raw);
            float top = max.y - pad - 120 * ScanStyle.Scale(raw);
            return Rect.MinMaxRect(min.x + pad, bottom, max.x - pad, top);
        }

        private void AddTapTarget(ScanPlanetContent content)
        {
            var model = content.Model;
            var tap = model.GetComponent<PlanetTapTarget>();
            if (tap == null) tap = model.AddComponent<PlanetTapTarget>();
            tap.Initialize(this, content);
            var pinch = model.GetComponent<PlanetPinchScale>();
            if (pinch != null) pinch.Owner = this;
            // 给整个可视模型添加一个本地包围盒，土星环、太阳系组合模型也可点击。
            var bounds = new Bounds();
            bool found = false;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer) continue;
                var local = renderer.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var point = model.transform.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
            if (!found) return;
            var collider = model.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;
        }

        private Profile BuildPanel(Annotation annotation)
        {
            var profile = new Profile();
            profile.panel = NewRect("PlanetInfo_" + annotation.info.id, null);
            profile.canvas = profile.panel.gameObject.AddComponent<Canvas>();
            profile.canvas.renderMode = RenderMode.WorldSpace;
            profile.panel.gameObject.AddComponent<GraphicRaycaster>();
            var background = profile.panel.gameObject.AddComponent<Image>();
            var skin = ProfileSkin(annotation.info.id);
            if (skin != null)
            {
                background.sprite = skin;
                background.type = Image.Type.Sliced;
                background.color = Color.white;
            }
            else
            {
                background.color = new Color(0.025f, 0.055f, 0.09f, 0.97f);
                var border = profile.panel.gameObject.AddComponent<Outline>();
                border.effectColor = accent;
                border.effectDistance = new Vector2(1, -1);
            }

            profile.title = NewText("Title", profile.panel, DisplayName(annotation.info).ToUpperInvariant(), 38, Color.white);
            TopRect(profile.title.rectTransform, 22, 20, 130, 52);
            profile.title.fontStyle = FontStyle.Bold;
            profile.title.verticalOverflow = VerticalWrapMode.Truncate;
            profile.title.resizeTextForBestFit = true; profile.title.resizeTextMinSize = 18; profile.title.resizeTextMaxSize = 38;
            profile.tagline = NewText("Tagline", profile.panel, annotation.info.tagline, 24, accent);
            profile.tagline.resizeTextForBestFit = true;
            profile.tagline.resizeTextMinSize = 18;
            profile.tagline.resizeTextMaxSize = 24;
            profile.tagline.verticalOverflow = VerticalWrapMode.Truncate;
            TopRect(profile.tagline.rectTransform, 22, 78, 140, 44);
            var close = NewRect("CloseButton", profile.panel);
            profile.close = close;
            close.anchorMin = close.anchorMax = Vector2.one;
            close.pivot = Vector2.one; close.anchoredPosition = new Vector2(-8, -8); close.sizeDelta = new Vector2(100, 100);
            close.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.08f);
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => Close(annotation.content));
            var cross = NewText("Close", close, "×", 46, Color.white);
            Stretch(cross.rectTransform, 0, 0, 0, 0); cross.alignment = TextAnchor.MiddleCenter;

            profile.owner = annotation.content;
            if (cutaway.Supports(annotation.info.id))
            {
                profile.inside = NewRect("SeeInside", profile.panel);
                var insideImage = profile.inside.gameObject.AddComponent<Image>();
                insideImage.sprite = LabSkin.Solid;
                insideImage.type = Image.Type.Sliced;
                insideImage.pixelsPerUnitMultiplier = 1.4f;
                insideImage.color = accent;
                var insideButton = profile.inside.gameObject.AddComponent<Button>();
                insideButton.targetGraphic = insideImage;
                var info = annotation.info;
                insideButton.onClick.AddListener(() => cutaway.Toggle(annotation.content, info.id));
                profile.insideLabel = NewText("Label", profile.inside, "SEE INSIDE", 28, new Color(0.03f, 0.07f, 0.11f));
                Stretch(profile.insideLabel.rectTransform, 0, 0, 0, 0);
                profile.insideLabel.alignment = TextAnchor.MiddleCenter;
                profile.insideLabel.fontStyle = FontStyle.Bold;
            }

            profile.viewport = NewRect("Viewport", profile.panel);
            Stretch(profile.viewport, 22, 132, 32, 20);
            profile.viewport.gameObject.AddComponent<RectMask2D>();
            profile.viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            profile.scroll = profile.viewport.gameObject.AddComponent<ScrollRect>();
            profile.scroll.horizontal = false; profile.scroll.vertical = true; profile.scroll.viewport = profile.viewport;
            profile.scroll.movementType = ScrollRect.MovementType.Clamped;
            profile.scroll.scrollSensitivity = 28;
            profile.body = NewText("Description", profile.viewport, Description(annotation.info), 32, new Color(0.91f, 0.95f, 0.98f));
            profile.body.supportRichText = true; profile.body.lineSpacing = 1.15f;
            profile.body.rectTransform.anchorMin = new Vector2(0, 1); profile.body.rectTransform.anchorMax = Vector2.one;
            profile.body.rectTransform.pivot = new Vector2(0.5f, 1); profile.body.rectTransform.anchoredPosition = Vector2.zero;
            profile.scroll.content = profile.body.rectTransform;
            var track = NewRect("ScrollTrack", profile.panel);
            profile.track = track;
            track.anchorMin = new Vector2(1, 0); track.anchorMax = Vector2.one;
            track.offsetMin = new Vector2(-14, 20); track.offsetMax = new Vector2(-8, -132);
            track.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.08f);
            var handle = NewRect("Handle", track);
            Stretch(handle, 0, 0, 0, 0);
            var handleImage = handle.gameObject.AddComponent<Image>(); handleImage.color = accent;
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle; scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            profile.scroll.verticalScrollbar = scrollbar;
            profile.scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            profile.panel.gameObject.SetActive(false);
            return profile;
        }

        private Sprite ProfileSkin(string planetId)
        {
            if (profileSkins.TryGetValue(planetId, out var skin)) return skin;
            int index = System.Array.IndexOf(skinIds, planetId);
            if (profileAtlas == null || index < 0) return null;
            int column = index % 5;
            int row = 1 - index / 5; // Unity 的纹理坐标原点在左下。
            int left = Mathf.RoundToInt(column * profileAtlas.width / 5f);
            int right = Mathf.RoundToInt((column + 1) * profileAtlas.width / 5f);
            int bottom = Mathf.RoundToInt(row * profileAtlas.height / 2f);
            int top = Mathf.RoundToInt((row + 1) * profileAtlas.height / 2f);
            // 内缩一像素避免相邻卡片串色；九宫格保留边框和右上角天体插图。
            skin = Sprite.Create(profileAtlas, new Rect(left + 1, bottom + 1, right - left - 2, top - bottom - 2),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(20, 20, 144, 112));
            skin.name = "PlanetInfo_" + planetId;
            profileSkins.Add(planetId, skin);
            return skin;
        }

        private string Description(PlanetData.Info info)
        {
            var text = new StringBuilder();
            text.Append("<b><color=#52E0F5>ABOUT</color></b>\n").Append(info.what);
            text.Append("\n\n<b><color=#52E0F5>WHAT MAKES IT SPECIAL</color></b>\n").Append(info.special);
            var values = PlanetStats.Get(info.id);
            if (values != null)
            {
                string[] labels = { "Order", "Diameter", "Distance from Sun", "Orbit", "Rotation", "Moons" };
                text.Append("\n\n<b><color=#52E0F5>KEY FACTS</color></b>");
                for (int i = 0; i < values.Length && i < labels.Length; i++)
                    if (!string.IsNullOrEmpty(values[i])) text.Append("\n<b>").Append(labels[i]).Append(":</b> ").Append(values[i]);
            }
            text.Append("\n\n<b><color=#52E0F5>LIFE</color></b>\n").Append(info.life);
            text.Append("\n\n<b><color=#52E0F5>DID YOU KNOW?</color></b>\n").Append(info.fun);
            return text.ToString();
        }

        private static string DisplayName(PlanetData.Info info) => info.id == "solarsystem" ? "Solar System" : info.display;

        private RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private Text NewText(string name, Transform parent, string value, int size, Color color)
        {
            var text = NewRect(name, parent).gameObject.AddComponent<Text>();
            text.font = font; text.text = value; text.fontSize = size; text.color = color;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        }

        private static void TopRect(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 1); rect.offsetMin = new Vector2(left, -top - height); rect.offsetMax = new Vector2(-right, -top);
        }

        private void OnDestroy()
        {
            if (canvasRect != null) Destroy(canvasRect.gameObject);
            foreach (var annotation in annotations.Values)
                if (annotation.profile != null) Destroy(annotation.profile.panel.gameObject);
            foreach (var skin in profileSkins.Values)
                if (skin != null) Destroy(skin);
            profileSkins.Clear();
        }
    }
}
