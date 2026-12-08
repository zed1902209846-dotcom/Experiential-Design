using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SolarSystemAR
{
    /// 谜题模式：屏幕出题（如「哪颗行星离太阳最近？」），访客先放太阳卡，再放一张行星卡作答。
    /// 只有「出题之后新放上来、并稳定识别一小段时间」的卡才算答案，避免手持卡片划过镜头时误判。
    public class SunQuizMode : MonoBehaviour
    {
        /// 进入 / 退出谜题模式时通知 ScanController 关闭或恢复行星实验室。
        public event Action<bool> ModeChanged;
        public bool Active { get; private set; }
        public IReadOnlyList<Rect> ScreenExclusions => exclusions;
        /// 模式切换按钮在 720×1280 画布中的位置；其他浮层以它的下沿作为可用区域的顶部。
        public Rect ToggleRect { get; private set; }

        // 新卡需要连续识别这么久才判题；卡片离开超过 ForgetSeconds 后，重新放上来会再算一次。
        private const float HoldSeconds = .8f;
        private const float ForgetSeconds = 1.2f;
        private const float WrongFeedbackSeconds = 2.6f;
        private const float BadgeSeconds = 1.6f;
        // 场景顶栏（返回键底边）在 720×1280 画布中距顶部约 85 个单位。
        private const float TopBarHeight = 96f;

        private static readonly Color Cyan = new Color(.3f, .9f, 1f);
        private static readonly Color Gold = new Color(1f, .8f, .25f);
        private static readonly Color Green = new Color(.35f, .9f, .5f);
        private static readonly Color Red = new Color(1f, .36f, .33f);
        private static readonly Color Ink = new Color(.03f, .07f, .11f);
        private static readonly Color PanelFill = new Color(.035f, .065f, .105f, .95f);
        private static readonly Color Muted = new Color(.13f, .2f, .27f);
        private static readonly Color SoftText = new Color(.72f, .83f, .9f);

        private readonly SunQuizGame game = new SunQuizGame();
        private readonly System.Random random = new System.Random();
        private readonly HashSet<string> onTable = new HashSet<string>();
        private readonly Dictionary<string, float> seenSince = new Dictionary<string, float>();
        private readonly Dictionary<string, float> lostAt = new Dictionary<string, float>();
        private readonly HashSet<string> spent = new HashSet<string>();
        private readonly List<string> scratch = new List<string>();
        private readonly List<Rect> exclusions = new List<Rect>();
        private readonly Vector3[] corners = new Vector3[4];
        private RectTransform backButton;
        private bool backButtonMissing;
        private bool sunOnTable;
        private float wrongUntil, badgeStarted = -1f;
        private string holding;

        private Font font;
        private Sprite circle;
        private RectTransform canvasRect, toggle, panel, badge, panelMark, buttonRow;
        private Image exploreFill, quizFill, badgeFill, panelMarkFill, nextFill;
        private Text exploreLabel, quizLabel, progress, question, verdict, body, nextLabel;
        private Button leave;

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            circle = BuildCircle();
            BuildUI();
            Refresh();
        }

        /// 卡片集合变化时由 ScanController 调用（键为 PlanetData id）。
        public void Sync(IReadOnlyDictionary<string, ScanPlanetContent> tracked)
        {
            float now = Time.unscaledTime;
            onTable.Clear();
            sunOnTable = false;
            foreach (var pair in tracked)
            {
                if (pair.Value == null) continue;
                if (pair.Key == "sun") sunOnTable = true;
                else if (SunQuiz.Position(pair.Key) > 0) onTable.Add(pair.Key);
            }
            foreach (var id in onTable)
            {
                if (!seenSince.ContainsKey(id)) seenSince[id] = now;
                lostAt.Remove(id);
            }
            scratch.Clear();
            foreach (var id in seenSince.Keys) if (!onTable.Contains(id)) scratch.Add(id);
            foreach (var id in scratch)
            {
                seenSince.Remove(id);
                lostAt[id] = now;
            }
            game.SetSun(sunOnTable);
            Refresh();
        }

        public void SetActive(bool on)
        {
            if (Active == on) return;
            Active = on;
            if (on) StartGame();
            else badgeStarted = -1f;
            Refresh();
            ModeChanged?.Invoke(on);
        }

        private void StartGame()
        {
            game.Start(SunQuiz.NewGame(random), sunOnTable);
            BeginQuestion();
        }

        /// 出题时已经在桌上的卡不算作答，访客需要把答案卡新放上来。
        private void BeginQuestion()
        {
            spent.Clear();
            spent.UnionWith(onTable);
            holding = null;
            badgeStarted = -1f;
        }

        private void NextQuestion()
        {
            if (game.Phase == SunQuizPhase.Finished) StartGame();
            else
            {
                game.Next();
                BeginQuestion();
            }
            Refresh();
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            scratch.Clear();
            foreach (var pair in lostAt) if (now - pair.Value >= ForgetSeconds) scratch.Add(pair.Key);
            foreach (var id in scratch)
            {
                lostAt.Remove(id);
                spent.Remove(id);
            }
            if (!Active) return;

            if (game.Phase == SunQuizPhase.Wrong && now >= wrongUntil)
            {
                game.Retry();
                Refresh();
            }

            bool answering = sunOnTable && (game.Phase == SunQuizPhase.Asking || game.Phase == SunQuizPhase.Wrong);
            string candidate = null;
            float earliest = float.MaxValue;
            if (answering)
            {
                foreach (var pair in seenSince)
                {
                    if (spent.Contains(pair.Key) || pair.Value >= earliest) continue;
                    candidate = pair.Key;
                    earliest = pair.Value;
                }
            }
            if (candidate != null && now - earliest >= HoldSeconds)
            {
                spent.Add(candidate);
                holding = null;
                var result = game.Answer(candidate);
                if (result == SunQuizVerdict.Correct || result == SunQuizVerdict.TooClose || result == SunQuizVerdict.TooFar)
                {
                    wrongUntil = now + WrongFeedbackSeconds;
                    badgeStarted = now;
                }
                Refresh();
            }
            else if (candidate != holding)
            {
                holding = candidate;
                Refresh();
            }
            AnimateBadge(now);
        }

        private void LateUpdate()
        {
            exclusions.Clear();
            Rect safe = SafeRect();
            float scale = LabSkin.TouchScale(safe);
            toggle.localScale = Vector3.one * scale;
            // 顶部一行被返回键和「SCAN PLANET CARDS」标题占用（手机竖屏时切换按钮会压到标题），放到下一行右侧。
            toggle.anchoredPosition = new Vector2(safe.xMax, TopBarBottom(safe, scale) - 12f * scale);
            ToggleRect = ScaledRect(toggle, scale, 1f, 1f);
            exclusions.Add(ToggleRect);
            if (!Active) return;

            float width = Mathf.Min((safe.width - 32f) / scale, 700f);
            panel.sizeDelta = new Vector2(width, panel.sizeDelta.y);
            panel.localScale = Vector3.one * scale;
            panel.anchoredPosition = new Vector2(safe.center.x, safe.yMin);
            exclusions.Add(ScaledRect(panel, scale, .5f, 0f));
        }

        /// 场景顶栏的下边缘（本画布坐标）。场景画布按 1080×1920 适配，在很长的手机上顶栏并不贴着屏幕顶部，
        /// 所以直接读返回键的实际位置；找不到时按约 96 个单位估算。
        private float TopBarBottom(Rect safe, float scale)
        {
            if (backButton == null && !backButtonMissing)
            {
                var found = GameObject.Find("BackButton");
                backButton = found != null ? found.transform as RectTransform : null;
                backButtonMissing = backButton == null;
            }
            if (backButton == null || !backButton.gameObject.activeInHierarchy) return safe.yMax - TopBarHeight * scale;
            var canvas = backButton.GetComponentInParent<Canvas>();
            var eye = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera : null;
            backButton.GetWorldCorners(corners);
            var screen = RectTransformUtility.WorldToScreenPoint(eye, corners[0]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 bottom);
            return Mathf.Min(bottom.y, safe.yMax);
        }

        private static Rect ScaledRect(RectTransform rect, float scale, float pivotX, float pivotY)
        {
            Vector2 size = rect.rect.size * scale;
            Vector2 at = rect.anchoredPosition;
            return new Rect(at.x - size.x * pivotX, at.y - size.y * pivotY, size.x, size.y);
        }

        private Rect SafeRect()
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Screen.safeArea.min, null, out Vector2 min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Screen.safeArea.max, null, out Vector2 max);
            return Rect.MinMaxRect(min.x + 16, min.y + 16, max.x - 16, max.y - 16);
        }

        private void AnimateBadge(float now)
        {
            float t = badgeStarted < 0 ? BadgeSeconds : now - badgeStarted;
            bool show = t < BadgeSeconds;
            badge.gameObject.SetActive(show);
            if (!show) return;
            // 先弹出放大，再停留，最后淡出。
            float pop = t < .25f ? Mathf.SmoothStep(.4f, 1.12f, t / .25f) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((t - .25f) / .15f));
            badge.localScale = Vector3.one * pop;
            float alpha = 1f - Mathf.Clamp01((t - (BadgeSeconds - .4f)) / .4f);
            foreach (var image in badge.GetComponentsInChildren<Image>()) SetAlpha(image, alpha);
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            var color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        private void Refresh()
        {
            exploreFill.color = Active ? Muted : Cyan;
            exploreLabel.color = Active ? SoftText : Ink;
            quizFill.color = Active ? Gold : Muted;
            quizLabel.color = Active ? Ink : SoftText;
            panel.gameObject.SetActive(Active);
            if (!Active) return;

            var phase = game.Phase;
            bool finished = phase == SunQuizPhase.Finished;
            progress.text = finished ? "QUIZ COMPLETE" : $"QUESTION {game.Index + 1} / {game.Count}     SCORE {game.Score}";
            question.text = finished ? $"You got {game.Score} / {game.Count}!" : SunQuiz.Question(game.Current);
            question.color = finished ? Gold : Cyan;

            string answerName = finished ? "" : Display(game.Current.AnswerId);
            string guessName = Display(game.LastGuessId);
            bool showMark = phase == SunQuizPhase.Correct || phase == SunQuizPhase.Wrong || phase == SunQuizPhase.Revealed;
            bool correct = phase == SunQuizPhase.Correct;
            panelMark.gameObject.SetActive(showMark);
            SetMark(panelMark, correct);
            SetMark(badge, correct);
            panelMarkFill.color = badgeFill.color = correct ? Green : Red;

            switch (phase)
            {
                case SunQuizPhase.NeedSun:
                    verdict.text = "";
                    body.text = "Place the SUN card on the table first.";
                    break;
                case SunQuizPhase.Asking:
                    verdict.text = "";
                    body.text = holding != null ? $"Checking {Display(holding)}… hold it still."
                        : "Place your answer card next to the Sun.";
                    break;
                case SunQuizPhase.Wrong:
                    verdict.text = "Not quite!";
                    verdict.color = Red;
                    body.text = SunQuiz.Hint(game.LastVerdict, guessName) + "\nYou have one more try.";
                    break;
                case SunQuizPhase.Correct:
                    verdict.text = $"Correct! It's {answerName}.";
                    verdict.color = Green;
                    body.text = SunQuiz.Explanation(game.Current.AnswerId);
                    break;
                case SunQuizPhase.Revealed:
                    verdict.text = $"The answer is {answerName}.";
                    verdict.color = Gold;
                    body.text = SunQuiz.Explanation(game.Current.AnswerId);
                    break;
                default:
                    verdict.text = game.Score == game.Count ? "Perfect score, space explorer!" : "Great exploring!";
                    verdict.color = Green;
                    body.text = "Play again, or switch back to EXPLORE to look around.";
                    break;
            }
            verdict.gameObject.SetActive(verdict.text.Length > 0);

            bool canAdvance = phase == SunQuizPhase.Correct || phase == SunQuizPhase.Revealed || finished;
            buttonRow.gameObject.SetActive(canAdvance);
            nextLabel.text = finished ? "Play again" : game.Index + 1 >= game.Count ? "See score" : "Next question";
            leave.gameObject.SetActive(finished);
            LayoutRebuilder.MarkLayoutForRebuild(panel);
        }

        private static string Display(string id)
        {
            var info = PlanetData.Find(id);
            return info != null ? info.display : "";
        }

        // ---------- UI ----------

        private void BuildUI()
        {
            // 与 GravityJumpComparison / PlanetAnnotations 相同的 720 宽屏幕坐标系，遮挡区域可以直接共用。
            canvasRect = NewRect("SunQuizCanvas", null);
            var canvas = canvasRect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 56;
            var scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasRect.gameObject.AddComponent<GraphicRaycaster>();

            // 右上角的模式切换：EXPLORE | QUIZ
            toggle = NewRect("ModeToggle", canvasRect);
            toggle.pivot = Vector2.one;
            toggle.sizeDelta = new Vector2(300, 72);
            Rounded(toggle, LabSkin.Solid, PanelFill, 1.2f, true);
            var explore = Button("Explore", toggle, "EXPLORE", 24, () => SetActive(false), out exploreFill, out exploreLabel);
            Place(explore, new Vector2(0, 0), new Vector2(.5f, 1), new Vector2(6, 6), new Vector2(-3, -6));
            var quiz = Button("Quiz", toggle, "QUIZ", 24, () => SetActive(true), out quizFill, out quizLabel);
            Place(quiz, new Vector2(.5f, 0), new Vector2(1, 1), new Vector2(3, 6), new Vector2(-6, -6));

            // 底部题目面板：高度随内容自动伸缩。
            panel = NewRect("QuizPanel", canvasRect);
            panel.pivot = new Vector2(.5f, 0);
            panel.sizeDelta = new Vector2(700, 0);
            Rounded(panel, LabSkin.Solid, PanelFill, 1f, true);
            var edge = NewRect("Edge", panel);
            Stretch(edge);
            Rounded(edge, LabSkin.Ring, new Color(Gold.r, Gold.g, Gold.b, .5f), 1f, false).gameObject
                .AddComponent<LayoutElement>().ignoreLayout = true;
            var column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(26, 26, 22, 24);
            column.spacing = 10;
            column.childAlignment = TextAnchor.UpperCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            progress = Label("Progress", panel, "", 20, SoftText);
            question = Label("Question", panel, "", 34, Cyan);

            var verdictRow = NewRect("VerdictRow", panel);
            var row = verdictRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 12;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            panelMark = Mark("Mark", verdictRow, 46, out panelMarkFill);
            var markSize = panelMark.gameObject.AddComponent<LayoutElement>();
            markSize.preferredWidth = markSize.preferredHeight = 46;
            verdict = Label("Verdict", verdictRow, "", 30, Green);

            body = Label("Body", panel, "", 24, Color.white);
            body.fontStyle = FontStyle.Normal;

            buttonRow = NewRect("Buttons", panel);
            var buttons = buttonRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            buttons.spacing = 12;
            buttons.childControlWidth = buttons.childControlHeight = true;
            buttons.childForceExpandWidth = true;
            buttons.childForceExpandHeight = false;
            var nextRect = Button("Next", buttonRow, "Next question", 28, NextQuestion, out nextFill, out nextLabel);
            nextFill.color = Gold;
            nextLabel.color = Ink;
            nextRect.gameObject.AddComponent<LayoutElement>().preferredHeight = 84;
            var leaveRect = Button("Explore", buttonRow, "Back to explore", 26, () => SetActive(false), out _, out _);
            leaveRect.gameObject.AddComponent<LayoutElement>().preferredHeight = 84;
            leave = leaveRect.GetComponent<Button>();

            // 屏幕中央的大号 ✓ / ✗，弹出后淡出。
            badge = Mark("Badge", canvasRect, 260, out badgeFill);
            badge.anchoredPosition = new Vector2(0, 120);
            badge.gameObject.SetActive(false);
        }

        /// 圆形底 + 对勾 / 叉号两组线条，按需切换显示。
        private RectTransform Mark(string name, Transform parent, float size, out Image fill)
        {
            var rect = NewRect(name, parent);
            rect.sizeDelta = new Vector2(size, size);
            fill = rect.gameObject.AddComponent<Image>();
            fill.sprite = circle;
            fill.raycastTarget = false;
            float s = size / 260f, thick = 30f * s;
            var check = NewRect("Check", rect);
            Stroke(check, new Vector2(-62, 4) * s, new Vector2(-18, -40) * s, thick);
            Stroke(check, new Vector2(-18, -40) * s, new Vector2(66, 50) * s, thick);
            var cross = NewRect("Cross", rect);
            Stroke(cross, new Vector2(-52, -52) * s, new Vector2(52, 52) * s, thick);
            Stroke(cross, new Vector2(-52, 52) * s, new Vector2(52, -52) * s, thick);
            return rect;
        }

        private static void SetMark(RectTransform mark, bool correct)
        {
            mark.Find("Check").gameObject.SetActive(correct);
            mark.Find("Cross").gameObject.SetActive(!correct);
        }

        private void Stroke(RectTransform parent, Vector2 from, Vector2 to, float thickness)
        {
            var rect = NewRect("Stroke", parent);
            Vector2 delta = to - from;
            rect.anchoredPosition = (from + to) * .5f;
            rect.sizeDelta = new Vector2(delta.magnitude + thickness, thickness);
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            // 九宫格边框 24px：倍率取 48/粗细，让圆角刚好等于线宽的一半，线头是圆的。
            Rounded(rect, LabSkin.Solid, Color.white, 48f / thickness, false);
        }

        private RectTransform Button(string name, Transform parent, string text, int size, UnityEngine.Events.UnityAction onClick,
            out Image fill, out Text label)
        {
            var rect = NewRect(name, parent);
            fill = Rounded(rect, LabSkin.Solid, Muted, 1.3f, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            var colors = button.colors;
            colors.pressedColor = new Color(.78f, .78f, .78f);
            button.colors = colors;
            button.onClick.AddListener(onClick);
            label = Label("Label", rect, text, size, SoftText);
            Stretch(label.rectTransform, 4);
            return rect;
        }

        private RectTransform NewRect(string name, Transform parent)
        {
            var host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);
            return host.GetComponent<RectTransform>();
        }

        private static void Place(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void Stretch(RectTransform rect, float margin = 0) =>
            Place(rect, Vector2.zero, Vector2.one, new Vector2(margin, margin), new Vector2(-margin, -margin));

        private static Image Rounded(RectTransform rect, Sprite sprite, Color color, float cornerScale, bool raycast)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = cornerScale;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private Text Label(string name, Transform parent, string value, int size, Color color)
        {
            var text = NewRect(name, parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.raycastTarget = false;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static Sprite BuildCircle()
        {
            const int size = 128;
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

        private void OnDestroy()
        {
            if (canvasRect != null) Destroy(canvasRect.gameObject);
        }
    }
}
