using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SolarSystemAR
{
    /// 资料抽屉：竖屏固定在底部，横屏打开时选星球对侧，追踪抖动不会带着面板移动。
    /// 场上有几颗星球就有几张卡牌，顺序和它们在画面上从左到右一致；左右滑动切换星球，
    /// 上拉展开后上下滚动阅读当前星球的介绍。
    public class PlanetInfoDrawer : MonoBehaviour
    {
        // 抽屉内部的排版单位（未乘平板放大倍数）。
        private const float PeekHeight = 396f, FullHeight = 742f;
        private const float PhoneMaxWidth = 760f, SideWidth = 660f;
        private const float HeaderTop = 22f, ChipsTop = 128f, ChipsHeight = 154f, BodyTop = 396f;
        private const float Side = 20f;
        // 多张卡牌时，左右各露出相邻卡牌的一条，上面竖排写着那颗星球的名字。
        private const float Peek = 58f, CardGap = 12f;
        // 切换用带一点回弹的弹簧；第一次打开多张卡牌时整排轻轻晃一下，提示可以左右滑。
        private const float Spring = 170f, Damping = .72f, NudgeDelay = .55f, NudgeSeconds = .9f, NudgeAmount = .16f;
        public const float SwipeThreshold = .18f;   // 拖过一张卡宽度的 18% 就切换

        private static readonly Color Accent = ScanStyle.Teal;
        private static readonly Color SheetFill = ScanStyle.Paper;
        private static readonly Color Muted = ScanStyle.Soft;
        private static readonly Color Ink = ScanStyle.Ink;
        private static readonly Color[] Chips = { ScanStyle.Vanilla, ScanStyle.Sky, ScanStyle.Lilac };
        private static readonly string[] EarthIcons = { "Sun", "Water", "Moon" };
        private static readonly string[] EarthLabels = { "one year", "ocean", "moon" };

        private enum Axis { None, Horizontal, Vertical }

        private class Card
        {
            public ScanPlanetContent content;
            public PlanetData.Info info;
            public RectTransform root, inside, body, handle;
            public CanvasGroup bodyGroup;
            public CanvasGroup group;
            public Text insideLabel, moreLabel;
            public RectTransform more, story;
            public ScrollRect scroll;
            public readonly List<RectTransform> chips = new List<RectTransform>();
            public float x;          // 实际显示的水平位置（相对抽屉中心）
            public float appear;     // 新放上的卡牌淡入
            public bool placed;
            public RectTransform edgeLeft, edgeRight;   // 作为相邻卡牌露出时显示的竖排名字
            public CanvasGroup edgeLeftGroup, edgeRightGroup, face;
            public Image ring;
        }

        private RectTransform canvasRect, sheet, deck, dotsRow;
        private Canvas canvas;
        private Font font;
        private PlanetCutaway cutaway;
        private GravityJumpComparison gravityLab;
        private readonly List<Card> cards = new List<Card>();
        private readonly List<Image> dots = new List<Image>();
        private bool expanded, showing, dockLeft;
        private float height = PeekHeight, appear, scale = 1f, width = PhoneMaxWidth;
        private float position, target, dragStart, velocity, nudgeClock = -1f;
        private bool nudged;
        private Vector2 pressStart;
        private Axis axis;
        private bool swiping;

        public ScanPlanetContent Current { get; private set; }
        public bool Showing => showing;
        public bool Expanded => expanded;
        public int CardCount => cards.Count;
        /// 抽屉当前在画布上占的区域（720×1280 Expand 画布单位）；隐藏时为空。
        public Rect ScreenRect { get; private set; }
        public event Action CloseRequested;
        /// 游客左右滑动换到了另一颗星球（或当前星球被拿走后换到了相邻那颗）。
        public event Action<ScanPlanetContent> CurrentChanged;

        private void Awake()
        {
            font = ScanStyle.Body;
            cutaway = GetComponent<PlanetCutaway>();
            var root = new GameObject("PlanetInfoDrawer", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasRect = root.GetComponent<RectTransform>();
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 52;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            sheet = NewRect("Sheet", canvasRect);
            sheet.anchorMin = sheet.anchorMax = new Vector2(.5f, .5f);
            sheet.pivot = Vector2.zero;
            sheet.gameObject.AddComponent<RectMask2D>();
            deck = NewRect("Deck", sheet);
            Stretch(deck);
            dotsRow = NewRect("Dots", sheet);
            Top(dotsRow, 0, 14, 0, 14);
            sheet.gameObject.SetActive(false);
        }

        private void Start()
        {
            gravityLab = GetComponent<GravityJumpComparison>();
            if (gravityLab != null) gravityLab.RestoreRequested += RequestClose;
        }

        private void RequestClose() => CloseRequested?.Invoke();

        // ---------- 对外接口 ----------

        /// 打开抽屉并翻到这颗星球；已经打开时直接滑到它那张卡。
        public void Show(PlanetData.Info info, ScanPlanetContent content)
        {
            if (info == null || content == null) return;
            int index = IndexOf(content);
            if (index < 0)
            {
                cards.Add(Build(info, content));
                index = cards.Count - 1;
            }
            // Pick once at open, never move a control under a reading or swiping finger.
            if (!showing || Current != content)
            {
                var camera = Camera.main;
                dockLeft = camera != null && camera.WorldToScreenPoint(content.AnchorWorldPosition).x > Screen.safeArea.center.x;
            }
            Current = content;
            target = index;
            if (!showing)
            {
                position = index;
                velocity = 0f;
                nudgeClock = nudged ? -1f : 0f;
                expanded = false;
                height = PeekHeight;
                foreach (var card in cards) card.placed = false;
            }
            showing = true;
            sheet.gameObject.SetActive(true);
        }

        public void Hide()
        {
            showing = false;
            Current = null;
        }

        /// 场上的星球（已按画面上从左到右排好）。新放上的加一张卡，拿走的卡牌移除。
        public void Sync(IList<PlanetData.Info> infos, IList<ScanPlanetContent> contents)
        {
            bool changed = false;
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                if (contents.Contains(cards[i].content)) continue;
                Destroy(cards[i].root.gameObject);
                cards.RemoveAt(i);
                changed = true;
            }
            for (int i = 0; i < contents.Count; i++)
            {
                int at = IndexOf(contents[i]);
                if (at < 0)
                {
                    var card = Build(infos[i], contents[i]);
                    cards.Insert(Mathf.Min(i, cards.Count), card);
                    changed = true;
                }
                else if (at != i && i < cards.Count)
                {
                    var card = cards[at];
                    cards.RemoveAt(at);
                    cards.Insert(i, card);
                    changed = true;
                }
            }
            if (!changed) return;
            RebuildDots();
            if (!showing) return;
            if (cards.Count == 0)
            {
                CloseRequested?.Invoke();
                return;
            }
            int index = IndexOf(Current);
            if (index < 0)
            {
                // 当前这颗被拿走了：换到原位置附近的那张。
                index = Mathf.Clamp(Mathf.RoundToInt(target), 0, cards.Count - 1);
                Current = cards[index].content;
                CurrentChanged?.Invoke(Current);
            }
            // 顺序变了也保持停在同一颗星球上。
            float offset = position - target;
            target = index;
            position = index + offset;
        }

        public static int SnapPage(int start, float draggedPages, int count)
        {
            int next = start;
            if (draggedPages > SwipeThreshold) next++;
            else if (draggedPages < -SwipeThreshold) next--;
            return Mathf.Clamp(next, 0, Mathf.Max(0, count - 1));
        }

        // ---------- 每帧 ----------

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            appear = Mathf.MoveTowards(appear, showing ? 1f : 0f, dt / .22f);
            if (gravityLab != null) gravityLab.Minimized = showing;
            if (!showing && appear <= 0f)
            {
                if (sheet.gameObject.activeSelf) sheet.gameObject.SetActive(false);
                ScreenRect = Rect.zero;
                return;
            }

            Rect safe = SafeRect();
            bool landscape = ScanStyle.Wide(safe);
            float pad = ScanStyle.Gutter(safe);
            float bottom = safe.yMin + ScanStyle.Bottom(safe);
            float top = safe.yMax - pad - 120 * ScanStyle.Scale(safe);
            safe = Rect.MinMaxRect(safe.xMin + pad, bottom, safe.xMax - pad, top);
            scale = 1;
            if (landscape)
            {
                width = cards.Count > 1 ? SideWidth : 588f;
                scale = Mathf.Min(1.4f, safe.width * .37f / width);
            }
            else width = Mathf.Min(safe.width < 830 ? PhoneMaxWidth : 1100, safe.width);
            bool diagram = cards.Count == 1 && cards[0].story != null;
            bool beside = diagram && !landscape && width >= 830;
            float extra = diagram && landscape && !expanded ? 140 : 0;
            float maxHeight = safe.height / scale;
            float goal = Mathf.Min(expanded ? FullHeight : PeekHeight + extra, maxHeight);
            height = Mathf.Lerp(height, goal, 1f - Mathf.Exp(-14f * dt));
            if (Mathf.Abs(height - goal) < .5f) height = goal;

            float x = landscape ? (dockLeft ? safe.xMin : safe.xMax - width * scale)
                : safe.center.x - width * scale * .5f;
            if (landscape) bottom += Mathf.Max(0,(safe.height-height*scale)*.5f);
            float eased = 1f - (1f - appear) * (1f - appear);
            float slide = (1f - eased) * (height * scale + 40f);
            sheet.localScale = Vector3.one * scale;
            sheet.sizeDelta = new Vector2(width, height);
            sheet.anchoredPosition = new Vector2(x, bottom - slide);
            ScreenRect = new Rect(x, bottom, width * scale, height * scale * eased);

            LayoutDeck(dt,extra,beside);
        }

        private float CardWidth() => cards.Count > 1 ? width - 2f * (Peek + CardGap) : width;
        private float Pitch() => CardWidth() + CardGap;

        private void LayoutDeck(float dt, float extra, bool beside)
        {
            if (!swiping)
            {
                // 弹簧：略欠阻尼，翻到位时轻轻越过一点再回来，像在推一叠卡牌。
                float step = Mathf.Min(dt, 1f / 30f);
                velocity += (Spring * (target - position) - 2f * Damping * Mathf.Sqrt(Spring) * velocity) * step;
                position += velocity * step;
                if (Mathf.Abs(target - position) < .001f && Mathf.Abs(velocity) < .01f) { position = target; velocity = 0f; }
            }
            position = Mathf.Clamp(position, -.35f, cards.Count - .65f);
            float shown = position + Nudge(dt);
            float cardWidth = CardWidth(), pitch = Pitch();
            float reveal = expanded ? Mathf.InverseLerp(PeekHeight, PeekHeight+120, height) : 0;
            int active = Mathf.Clamp(Mathf.RoundToInt(position), 0, Mathf.Max(0, cards.Count - 1));

            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                float goal = (i - shown) * pitch;
                // 卡牌换位（星球在桌上换了左右）时平滑移过去；拖动和弹簧本身已经连续，直接跟随。
                card.x = card.placed ? Mathf.Lerp(card.x, goal, 1f - Mathf.Exp(-24f * dt)) : goal;
                card.placed = true;
                card.appear = Mathf.MoveTowards(card.appear, 1f, dt / .3f);
                float offset = i - shown;
                float distance = Mathf.Min(1f, Mathf.Abs(offset));
                card.root.sizeDelta = new Vector2(cardWidth, 0);
                // 两侧卡牌缩小、下沉一点、变暗，当前卡牌在最前面。
                // 缩小后边缘会往里收，补回来，让露出的那一条宽度不变。
                float inward = Mathf.Sign(offset) * cardWidth * (1f - Mathf.Lerp(1f, .9f, distance)) * .5f;
                card.root.anchoredPosition = new Vector2(card.x - inward, -(1f - card.appear) * 60f - distance * 14f);
                card.root.localScale = Vector3.one * Mathf.Lerp(1f, .9f, distance);
                card.group.alpha = Mathf.Lerp(1f, .85f, distance) * card.appear;
                // 滑到一半时两张卡的内容都还看得清；完全退到旁边才只剩名字条。
                card.face.alpha = 1f - Mathf.Clamp01((distance - .3f) / .6f);
                float edgeAlpha = Mathf.Clamp01((distance - .55f) / .4f);
                card.ring.color = Color.Lerp(ScanStyle.Vanilla, ScanStyle.Mint, distance);
                // 右边的卡牌露出左边缘，左边的卡牌露出右边缘：在露出的那一条上写名字。
                card.edgeLeftGroup.alpha = offset > 0 ? edgeAlpha : 0f;
                card.edgeRightGroup.alpha = offset < 0 ? edgeAlpha : 0f;
                if (Mathf.Abs(offset) < .5f && card.root.GetSiblingIndex() != deck.childCount - 1) card.root.SetAsLastSibling();
                // 旁边的卡牌只能点一下翻过来，里面的按钮不响应。
                card.group.interactable = i == active;

                float storyWidth = beside ? cardWidth*.36f : 0;
                if (card.story != null)
                {
                    card.story.gameObject.SetActive(beside || extra > 0);
                    if (beside) Top(card.story,Side,ChipsTop,cardWidth-storyWidth+6,ChipsHeight);
                    else Top(card.story,Side,ChipsTop,Side,126);
                }
                LayoutChips(card,cardWidth,extra,storyWidth);
                float actionY = -340-extra;
                float buttonW = (cardWidth-2*Side-14)/2;
                if (card.inside != null)
                {
                    LayoutAction(card.inside, Side+buttonW/2, actionY, buttonW);
                    LayoutAction(card.more, cardWidth-Side-buttonW/2, actionY, buttonW);
                }
                else LayoutAction(card.more,cardWidth/2,actionY,cardWidth-2*Side);
                card.moreLabel.text = expanded ? "Show less" : "More facts";
                // 收起时正文完全隐藏；多张卡牌时顶部用页码圆点代替把手。
                card.bodyGroup.alpha = reveal;
                card.bodyGroup.blocksRaycasts = reveal > .5f;
                card.handle.gameObject.SetActive(cards.Count < 2);
                if (card.insideLabel != null)
                    card.insideLabel.text = cutaway != null && cutaway.IsOpen(card.content) ? "Surface" : "See inside";
            }

            dotsRow.gameObject.SetActive(cards.Count > 1);
            for (int i = 0; i < dots.Count; i++)
            {
                dots[i].rectTransform.anchoredPosition = new Vector2((i - (dots.Count - 1) * .5f) * 22f, 0);
                dots[i].color = i == active ? Accent : ScanStyle.Lilac;
                dots[i].rectTransform.sizeDelta = Vector2.one * (i == active ? 12f : 9f);
            }
        }

        /// 第一次打开多张卡牌时整排往左晃一下再弹回（看起来像下一张被拉出来一点）。
        private float Nudge(float dt)
        {
            if (nudgeClock < 0f || cards.Count < 2 || swiping) return 0f;
            nudgeClock += dt;
            float t = (nudgeClock - NudgeDelay) / NudgeSeconds;
            if (t <= 0f) return 0f;
            if (t >= 1f) { nudgeClock = -1f; nudged = true; return 0f; }
            // 朝还有卡牌的方向晃：不在最后一张就往后晃，否则往前。
            float direction = Mathf.RoundToInt(target) < cards.Count - 1 ? 1f : -1f;
            return direction * NudgeAmount * Mathf.Sin(t * Mathf.PI) * (1f - t * .3f);
        }

        private static void LayoutAction(RectTransform button,float x,float y,float w)
        {
            button.anchorMin = button.anchorMax = new Vector2(0,1);
            ScanStyle.Place(button,x,y,w,78);
            var icon = (RectTransform)button.GetChild(0);
            var text = (RectTransform)button.GetChild(1);
            float contentWidth = Mathf.Min(266, w);
            icon.anchoredPosition = new Vector2(-contentWidth/2 + 35,0);
            text.sizeDelta = new Vector2(contentWidth-66,74);
        }

        private static void LayoutChips(Card card, float cardWidth, float extra, float indent)
        {
            int shown = card.chips.Count;
            if (shown == 0) return;
            const float gap = 12f;
            float chipWidth = (cardWidth - indent - Side * 2f - gap * (shown - 1)) / shown;
            for (int i = 0; i < shown; i++)
            {
                card.chips[i].sizeDelta = new Vector2(chipWidth, ChipsHeight);
                card.chips[i].anchoredPosition = new Vector2(indent + Side + i * (chipWidth + gap), -ChipsTop-extra);
            }
        }

        private Rect SafeRect()
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Screen.safeArea.min, null, out Vector2 min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Screen.safeArea.max, null, out Vector2 max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private int IndexOf(ScanPlanetContent content)
        {
            for (int i = 0; i < cards.Count; i++)
                if (cards[i].content == content) return i;
            return -1;
        }

        // ---------- 手势 ----------
        // 按下后先看往哪个方向拖：横向切换星球，纵向展开 / 收起。卡片里的滚动区只处理纵向，横向转交给这里。

        private void BeginDrag(PointerEventData e)
        {
            pressStart = e.position;
            Vector2 moved = e.position - e.pressPosition;
            axis = Mathf.Abs(moved.x) > Mathf.Abs(moved.y) ? Axis.Horizontal : Axis.Vertical;
            if (axis == Axis.Horizontal)
            {
                swiping = true;
                dragStart = position;
                velocity = 0f;
                nudgeClock = -1f;
                nudged = true;
            }
        }

        private void Drag(PointerEventData e)
        {
            if (axis != Axis.Horizontal) return;
            position -= e.delta.x / (canvas.scaleFactor * scale) / Pitch();
        }

        private void EndDrag(PointerEventData e)
        {
            if (axis == Axis.Horizontal)
            {
                swiping = false;
                int start = Mathf.RoundToInt(dragStart);
                Select(SnapPage(start, position - dragStart, cards.Count));
            }
            else if (axis == Axis.Vertical)
            {
                float moved = (e.position.y - e.pressPosition.y) / (canvas.scaleFactor * scale);
                if (moved > 30f) expanded = true;
                else if (moved < -30f)
                {
                    if (expanded) expanded = false;
                    else CloseRequested?.Invoke();   // 收起状态再往下拉就关掉
                }
            }
            axis = Axis.None;
        }

        private void Click(Card card, PointerEventData e)
        {
            int index = cards.IndexOf(card);
            if (index < 0) return;
            if (index != Mathf.RoundToInt(target)) { Select(index); return; }   // 点旁边露出的卡牌：翻到它
            if (!expanded) { expanded = true; return; }
            // 展开后点正文不收起（正在阅读），点标题区才收起。
            RectTransformUtility.ScreenPointToLocalPointInRectangle(card.root, e.position, e.pressEventCamera, out var local);
            if (local.y > card.root.rect.yMax - BodyTop) expanded = false;
        }

        private void Select(int index)
        {
            if (cards.Count == 0) return;
            index = Mathf.Clamp(index, 0, cards.Count - 1);
            target = index;
            var content = cards[index].content;
            if (content == Current) return;
            Current = content;
            cards[index].scroll.verticalNormalizedPosition = 1f;
            CurrentChanged?.Invoke(content);
        }

        // ---------- 搭建 ----------

        private Card Build(PlanetData.Info info, ScanPlanetContent content)
        {
            var card = new Card { content = content, info = info };
            card.root = NewRect("Card_" + info.id, deck);
            card.root.anchorMin = new Vector2(.5f, 0);
            card.root.anchorMax = new Vector2(.5f, 1);
            card.root.pivot = new Vector2(.5f, .5f);
            card.group = card.root.gameObject.AddComponent<CanvasGroup>();
            var fill = card.root.gameObject.AddComponent<Image>();
            fill.sprite = LabSkin.Solid;
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = .5f;
            fill.color = SheetFill;
            var edgeRect = NewRect("Edge", card.root);
            Stretch(edgeRect);
            var edge = edgeRect.gameObject.AddComponent<Image>();
            edge.sprite = LabSkin.Ring;
            edge.type = Image.Type.Sliced;
            edge.pixelsPerUnitMultiplier = .5f;
            edge.color = new Color(Accent.r, Accent.g, Accent.b, .55f);
            edge.raycastTarget = false;
            card.ring = edge;
            card.edgeLeft = EdgeTab(card.root, info, true, out card.edgeLeftGroup);
            card.edgeRight = EdgeTab(card.root, info, false, out card.edgeRightGroup);
            // 卡面内容放在单独一层，作为相邻卡牌时整体变淡，只留边上的名字清楚可读。
            var faceRect = NewRect("Face", card.root);
            Stretch(faceRect);
            card.face = faceRect.gameObject.AddComponent<CanvasGroup>();
            card.face.blocksRaycasts = true;
            var relay = card.root.gameObject.AddComponent<DragRelay>();
            relay.Began = BeginDrag;
            relay.Dragged = Drag;
            relay.Ended = EndDrag;
            relay.Clicked = e => Click(card, e);

            var handle = card.handle = NewRect("Handle", faceRect);
            handle.anchorMin = handle.anchorMax = new Vector2(.5f, 1);
            handle.sizeDelta = new Vector2(64, 6);
            handle.anchoredPosition = new Vector2(0, -26);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = LabSkin.Solid;
            handleImage.type = Image.Type.Sliced;
            handleImage.pixelsPerUnitMultiplier = 8f;
            handleImage.color = ScanStyle.Lilac;
            handleImage.raycastTarget = false;

            bool canSeeInside = cutaway != null && cutaway.Supports(info.id);
            var title = NewText("Title",faceRect,info.id == "solarsystem" ? "Solar System" : info.display,
                48,Ink,FontStyle.Bold);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 28;
            title.resizeTextMaxSize = 48;
            Top(title.rectTransform,26,HeaderTop,126,67);
            var tagline = NewText("Tagline",faceRect,info.tagline,26,Muted,FontStyle.Normal);
            tagline.resizeTextForBestFit = true;
            tagline.resizeTextMinSize = 19;
            tagline.resizeTextMaxSize = 26;
            Top(tagline.rectTransform,26,HeaderTop+55,116,40);
            var close = ScanStyle.Action(faceRect,"Close",null,ScanStyle.Lilac,RequestClose,84,84).rectTransform;
            close.anchorMin = close.anchorMax = Vector2.one;
            close.anchoredPosition = new Vector2(-64,-68);
            if (canSeeInside)
            {
                card.inside = ScanStyle.Action(faceRect,"Inside","See inside",ScanStyle.Mint,
                    () => cutaway.Toggle(content, info.id),252,78,28).rectTransform;
                card.insideLabel = card.inside.GetComponentInChildren<Text>();
            }
            card.more = ScanStyle.Action(faceRect,"Facts","More facts",ScanStyle.Lilac,
                () => expanded = !expanded,252,78,28).rectTransform;
            card.moreLabel = card.more.GetComponentInChildren<Text>();
            if (info.id == "earth")
            {
                card.story = NewRect("Orbit",faceRect);
                ScanStyle.Fill(card.story,new Color32(226,247,237,255),26).raycastTarget = false;
                var art = ScanStyle.Icon(card.story,"EarthOrder",70).rectTransform;
                art.sizeDelta = new Vector2(260,65);
                art.anchoredPosition = new Vector2(0,20);
                var order = ScanStyle.Copy(card.story,"3rd from the Sun",26,true);
                ScanStyle.Place(order.rectTransform,0,-34,250,42);
            }

            foreach (var highlight in PlanetHighlights.Get(info.id))
            {
                var chip = NewRect("Highlight", faceRect);
                chip.anchorMin = chip.anchorMax = new Vector2(0, 1);
                chip.pivot = new Vector2(0, 1);
                var chipImage = chip.gameObject.AddComponent<Image>();
                chipImage.sprite = LabSkin.Solid;
                chipImage.type = Image.Type.Sliced;
                chipImage.pixelsPerUnitMultiplier = .8f;
                int index = card.chips.Count;
                chipImage.color = Chips[index];
                bool earth = info.id == "earth";
                if (earth) ScanStyle.Icon(chip,EarthIcons[index],48,0,46);
                chipImage.raycastTarget = false;
                var value = NewText("Value", chip, highlight.value, 40, Ink, FontStyle.Bold);
                value.alignment = TextAnchor.MiddleCenter;
                value.resizeTextForBestFit = true;
                value.resizeTextMinSize = 22;
                value.resizeTextMaxSize = 40;
                Top(value.rectTransform, 5, earth ? 52 : 10, 5, 55);
                var label = NewText("Label", chip, earth ? EarthLabels[index] : highlight.label, 23, Muted, FontStyle.Normal);
                label.alignment = TextAnchor.UpperCenter;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 15;
                label.resizeTextMaxSize = 23;
                Top(label.rectTransform, 6, earth ? 104 : 66, 6, earth ? 43 : 80);
                card.chips.Add(chip);
            }

            BuildBody(card, relay);
            card.edgeLeft.SetAsLastSibling();
            card.edgeRight.SetAsLastSibling();
            card.appear = showing ? 0f : 1f;
            return card;
        }

        /// 展开后的正文：几段短内容上下排列，在卡片里上下滚动。
        private void BuildBody(Card card, DragRelay relay)
        {
            var viewport = NewRect("Body", card.face.transform);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(Side, 18);
            viewport.offsetMax = new Vector2(-Side, -BodyTop);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            card.bodyGroup = viewport.gameObject.AddComponent<CanvasGroup>();
            var scroll = viewport.gameObject.AddComponent<DeckScrollRect>();
            scroll.Forward = relay;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 28;
            scroll.viewport = viewport;
            card.scroll = scroll;

            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10;
            layout.padding = new RectOffset(0, 0, 0, 12);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            card.body = content;

            foreach (var section in Sections(card.info))
            {
                var heading = NewText("Heading", content, section.Key, 22, Accent, FontStyle.Bold);
                heading.verticalOverflow = VerticalWrapMode.Overflow;
                var text = NewText("Text", content, section.Value, 27, Ink, FontStyle.Normal);
                text.supportRichText = true;
                text.lineSpacing = 1.12f;
                text.alignment = TextAnchor.UpperLeft;
                text.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        private static List<KeyValuePair<string, string>> Sections(PlanetData.Info info)
        {
            var list = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("ABOUT", info.what),
                new KeyValuePair<string, string>("WHAT MAKES IT SPECIAL", info.special)
            };
            var values = PlanetStats.Get(info.id);
            if (values != null)
            {
                string[] labels = { "Order", "Diameter", "From the Sun", "One orbit", "One spin", "Moons" };
                var facts = new StringBuilder();
                for (int i = 0; i < values.Length && i < labels.Length; i++)
                {
                    if (string.IsNullOrEmpty(values[i])) continue;
                    if (facts.Length > 0) facts.Append('\n');
                    facts.Append("<color=#45556E>").Append(labels[i]).Append(":</color>  <b>").Append(values[i]).Append("</b>");
                }
                if (facts.Length > 0) list.Add(new KeyValuePair<string, string>("KEY FACTS", facts.ToString()));
            }
            list.Add(new KeyValuePair<string, string>("COULD ANYTHING LIVE THERE?", info.life));
            list.Add(new KeyValuePair<string, string>("DID YOU KNOW?", info.fun));
            return list;
        }

        /// 卡牌边缘的竖排名字条：这张卡在右边时显示左边缘那条（›），在左边时显示右边缘那条（‹）。
        private RectTransform EdgeTab(RectTransform card, PlanetData.Info info, bool left, out CanvasGroup group)
        {
            var strip = NewRect(left ? "EdgeLeft" : "EdgeRight", card);
            strip.anchorMin = new Vector2(left ? 0 : 1, 0);
            strip.anchorMax = new Vector2(left ? 0 : 1, 1);
            strip.pivot = new Vector2(left ? 0 : 1, .5f);
            strip.sizeDelta = new Vector2(Peek, 0);
            strip.anchoredPosition = Vector2.zero;
            group = strip.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var tint = strip.gameObject.AddComponent<Image>();
            tint.color = new Color(Accent.r, Accent.g, Accent.b, .12f);
            tint.raycastTarget = false;
            group.alpha = 0f;
            string name = info.id == "solarsystem" ? "SOLAR SYSTEM" : info.display.ToUpperInvariant();
            var text = NewText("Name", strip, left ? name + "   ›" : "‹   " + name, 21, Accent, FontStyle.Bold);
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(260, Peek);
            // 竖排：顶端对齐卡牌标题区，收起和展开时位置都一样。
            rect.anchoredPosition = new Vector2(0, -150);
            rect.localRotation = Quaternion.Euler(0, 0, left ? 90 : -90);
            return strip;
        }

        private void RebuildDots()
        {
            foreach (var dot in dots) Destroy(dot.gameObject);
            dots.Clear();
            for (int i = 0; i < cards.Count; i++)
            {
                var dot = NewRect("Dot" + i, dotsRow).gameObject.AddComponent<Image>();
                dot.sprite = LabSkin.Circle;
                dot.raycastTarget = false;
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(.5f, .5f);
                dots.Add(dot);
            }
        }

        // ---------- 工具 ----------

        private RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private Text NewText(string name, Transform parent, string value, int size, Color color, FontStyle style)
        {
            var text = NewRect(name, parent).gameObject.AddComponent<Text>();
            text.font = style == FontStyle.Bold ? ScanStyle.Title : font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.fontStyle = FontStyle.Normal;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Top(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private void OnDestroy()
        {
            if (gravityLab != null) gravityLab.RestoreRequested -= RequestClose;
            if (canvasRect != null) Destroy(canvasRect.gameObject);
        }
    }
}
