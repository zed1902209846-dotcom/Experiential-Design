using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SolarSystemAR
{
    /// 太阳 / 地球剖面图：把星球换成切掉四分之一的模型，切口始终对着镜头，并用引线标出每一层。
    /// 切面贴图按 PlanetLayers 的真实比例在运行时绘制。
    public class PlanetCutaway : MonoBehaviour
    {
        private class Label
        {
            public RectTransform holder, leader, root, line, dot;
            public CanvasGroup group, leaderGroup;
            public Image fill, lineImage;
            public Text title, size;
            public Vector2? shown;   // 实际显示的标签中心：小幅抖动不跟
            public bool moving;
        }

        private enum Side { Right, Left, Below, Above }

        private class Open
        {
            public Side side;
            public bool visible;
            public Rect planet;
            public ScanPlanetContent content;
            public PlanetLayer[] layers;
            public GameObject model;
            public Transform visual;
            public Renderer[] reference;
            public Renderer[] renderers;
            public Transform wedge;
            public float clock;
            public bool closing;
            public bool oriented;
            public int selected = -1;
            public readonly List<Label> labels = new List<Label>();
            public RectTransform factBox;
            public Text fact;
        }

        // 素材网格的切口：去掉的是 y > 0 且 z < 0 的四分之一（沿 x 轴的楔形）。
        private static readonly Vector3 OpenDirection = new Vector3(0, .7071f, -.7071f);
        private static readonly Vector3 OpenUp = new Vector3(0, .7071f, .7071f);
        // 编号圆点放在 z = 0 那个半圆切面上；切口对着镜头时，屏幕右侧对应模型的 +x。
        // 各层的点沿不同角度排开（外层偏上、内层靠近水平中线），在屏幕上上下错开，不会挤在一条线上。
        private const float OuterAngle = 62f, InnerAngle = 8f;
        // 正对楔形时两个切面会拼成一个平面圆，看不出立体感；偏转一点能同时看到切面和球壳。
        private const float ViewYaw = 32f, ViewPitch = 12f;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        private const float LabelWidth = 290f, LabelHeight = 64f, LabelGap = 12f, Gutter = 34f;
        private const float MarkerSize = 34f, HoldDistance = 14f;
        // 遮挡面积的单位是画布单位²（一个标签约 18,000）：排在星球上下方要多付一点代价，换边也要明显更好才换。
        private const float SidePenalty = 4000f, KeepSideBonus = 1500f;
        private static Mesh wedgeShell;

        private static readonly Color Accent = ScanStyle.Teal;
        private static readonly Color PanelFill = ScanStyle.Paper;
        private static readonly Color Selected = ScanStyle.Mint;

        private readonly Dictionary<ScanPlanetContent, Open> open = new Dictionary<ScanPlanetContent, Open>();
        private readonly Dictionary<string, Material> faces = new Dictionary<string, Material>();
        private readonly List<ScanPlanetContent> stale = new List<ScanPlanetContent>();
        private readonly List<Rect> exclusions = new List<Rect>();
        private readonly List<Rect> obstacles = new List<Rect>();
        private static readonly Side[] Sides = { Side.Right, Side.Left, Side.Below, Side.Above };
        private PlanetCutawayLibrary library;
        private RectTransform canvasRect, lineLayer;
        private SunQuizMode quiz;
        private PlanetInfoDrawer drawer;
        private Font font;
        private MaterialPropertyBlock block;

        public IReadOnlyList<Rect> ScreenExclusions => exclusions;
        public bool HasCutaway => open.Count > 0;

        private void Awake()
        {
            library = Resources.Load<PlanetCutawayLibrary>(PlanetCutawayLibrary.ResourcePath);
            font = ScanStyle.Body;
            var root = new GameObject("PlanetCutawayLabels", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasRect = root.GetComponent<RectTransform>();
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 51;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            lineLayer = NewRect("LeaderLines", canvasRect); // 第一个子物体，始终画在标签下面
        }

        public bool Supports(string id) =>
            PlanetLayers.Supports(id) && library != null && library.Find(id) != null && library.faceMaterial != null;

        /// 正在合上的剖面算作已关闭：按钮马上显示「SEE INSIDE」，再点一次会重新打开。
        public bool IsOpen(ScanPlanetContent content) =>
            content != null && open.TryGetValue(content, out var entry) && !entry.closing;

        public void Toggle(ScanPlanetContent content, string id)
        {
            if (IsOpen(content)) Close(content);
            else Show(content, id);
        }

        public void Show(ScanPlanetContent content, string id)
        {
            if (content == null || content.Model == null || content.Visual == null || !Supports(id)) return;
            if (open.TryGetValue(content, out var existing))
            {
                existing.closing = false;
                return;
            }
            PlanetLayers.TryGet(id, out var layers);
            content.FinishEntrance();
            var visual = content.Visual;
            var model = Instantiate(library.Find(id), visual.parent);
            model.name = "Cutaway " + id;
            model.transform.localPosition = visual.localPosition;
            model.transform.localRotation = visual.localRotation;
            model.transform.localScale = visual.localScale;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) Destroy(collider);

            Material shellMaterial = null;
            Mesh faceMesh = null;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                string mesh = filter != null && filter.sharedMesh != null ? filter.sharedMesh.name : "";
                // 切面换成按真实比例绘制的贴图；中心的发光小球缩放到最内层的真实半径。
                if (mesh == "PlanetInside")
                {
                    renderer.sharedMaterial = Face(id, layers);
                    faceMesh = filter.sharedMesh;
                }
                else if (mesh == "Earth") renderer.transform.localScale = Vector3.one * layers[layers.Length - 1].outer;
                else if (mesh == "PlanetNucleus") shellMaterial = renderer.sharedMaterial;
            }
            var wedge = BuildWedge(model.transform, shellMaterial, faceMesh, Face(id, layers));

            var entry = new Open
            {
                content = content, layers = layers, model = model, visual = visual, wedge = wedge,
                reference = visual.GetComponentsInChildren<Renderer>(true),
                renderers = model.GetComponentsInChildren<Renderer>(true)
            };
            for (int i = 0; i < layers.Length; i++) entry.labels.Add(BuildLabel(entry, i));
            BuildFactBox(entry);
            visual.gameObject.SetActive(false);
            open.Add(content, entry);
        }

        /// 星球还在画面里时播放合上动画（切块飞回原位），否则立即复原。
        public void Close(ScanPlanetContent content)
        {
            if (content == null || !open.TryGetValue(content, out var entry)) return;
            if (entry.model != null && entry.content.Model != null && entry.content.Model.activeInHierarchy)
            {
                entry.closing = true;
                entry.selected = -1;
            }
            else Finish(content);
        }

        private void Finish(ScanPlanetContent content)
        {
            if (content == null || !open.TryGetValue(content, out var entry)) return;
            open.Remove(content);
            if (entry.visual != null) entry.visual.gameObject.SetActive(true);
            if (entry.model != null) Destroy(entry.model);
            foreach (var label in entry.labels)
            {
                Destroy(label.holder.gameObject);
                Destroy(label.leader.gameObject);
            }
            if (entry.factBox != null) Destroy(entry.factBox.gameObject);
        }

        private void LateUpdate()
        {
            exclusions.Clear();
            var camera = Camera.main;
            stale.Clear();
            foreach (var pair in open)
            {
                var entry = pair.Value;
                entry.clock = CutawayTimeline.Advance(entry.clock, Time.unscaledDeltaTime, entry.closing);
                bool gone = pair.Key == null || entry.model == null || entry.content.Model == null
                    || !entry.content.Model.activeInHierarchy;
                if (gone || (entry.closing && entry.clock <= 0f)) stale.Add(pair.Key);
            }
            foreach (var content in stale) Finish(content);
            if (camera == null) return;

            Rect safe = SafeRect();
            var full = ScanStyle.Safe(canvasRect);
            safe.yMin = full.yMin + ScanStyle.Bottom(full);
            // 标签不进入顶栏和模式切换按钮所在的那一条。
            if (quiz == null) quiz = GetComponent<SunQuizMode>();
            if (quiz != null && quiz.ToggleRect.height > 0)
                safe.yMax = Mathf.Max(safe.yMin, Mathf.Min(safe.yMax, quiz.ToggleRect.yMin - 8f));
            foreach (var entry in open.Values)
            {
                SyncLighting(entry);
                entry.visible = entry.content.Model.activeInHierarchy
                    && entry.content.TryGetScreenBounds(camera, canvasRect, out entry.planet);
                PoseWedge(entry);
                if (!entry.visible) SetLabelsActive(entry, false);
                else Orient(entry, camera);
            }
            // 多张剖面同时打开时，后排版的标签要避开前面的标签和所有剖开的星球。
            // Scale from the full canvas before reserving the side drawer.
            if (drawer == null) drawer = GetComponent<PlanetInfoDrawer>();
            var sheet = drawer != null ? drawer.ScreenRect : Rect.zero;
            float scale = LabSkin.TouchScale(safe);
            if (sheet.height > 0 && sheet.width <= safe.width * .6f) scale = Mathf.Min(scale, 1.24f);
            safe = PlanetPanelLayout.CutawayArea(safe, sheet);
            foreach (var entry in open.Values)
            {
                if (!entry.visible) continue;
                obstacles.Clear();
                obstacles.AddRange(exclusions);
                foreach (var other in open.Values)
                    if (other.visible) obstacles.Add(other.planet);
                LayoutLabels(entry, camera, entry.planet, safe, scale);
            }
        }

        private static Rect Column(Side side, Rect planet, Rect safe, float width, float height, float gutter)
        {
            float x, top;
            switch (side)
            {
                case Side.Right: x = planet.xMax + gutter; top = planet.center.y + height * .5f; break;
                case Side.Left: x = planet.xMin - gutter - width; top = planet.center.y + height * .5f; break;
                case Side.Below: x = planet.center.x - width * .5f; top = planet.yMin - gutter; break;
                default: x = planet.center.x - width * .5f; top = planet.yMax + gutter + height; break;
            }
            x = Mathf.Clamp(x, safe.xMin, Mathf.Max(safe.xMin, safe.xMax - width));
            top = Mathf.Clamp(top, Mathf.Min(safe.yMax, safe.yMin + height), safe.yMax);
            return new Rect(x, top - height, width, height);
        }

        private static float Overlap(Rect a, List<Rect> others)
        {
            float area = 0;
            foreach (var b in others)
            {
                float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                if (w > 0 && h > 0) area += w * h;
            }
            return area;
        }

        /// 让楔形切口对着镜头：模型自转照常进行，这里每帧覆盖剖开模型的世界朝向。
        private void Orient(Open entry, Camera camera)
        {
            var model = entry.model.transform;
            Vector3 toCamera = camera.transform.position - model.position;
            if (toCamera.sqrMagnitude < 1e-8f) return;
            var up = camera.transform.up;
            var facing = Quaternion.AngleAxis(-ViewYaw, up) * Quaternion.AngleAxis(ViewPitch, camera.transform.right)
                * toCamera.normalized;
            var target = Quaternion.LookRotation(facing, up)
                * Quaternion.Inverse(Quaternion.LookRotation(OpenDirection, OpenUp));
            model.rotation = entry.oriented
                ? Quaternion.Slerp(model.rotation, target, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime))
                : target;
            entry.oriented = true;
        }

        /// 切下来的那一块：先沿切口方向推出，再向上抬起翻转，最后缩小消失。
        /// 位移在剖开模型的局部坐标里计算，所以无论卡片怎么摆，都是朝屏幕上方离开。
        private static void PoseWedge(Open entry)
        {
            var pose = CutawayTimeline.Wedge(entry.clock);
            entry.wedge.gameObject.SetActive(pose.Visible);
            if (!pose.Visible) return;
            entry.wedge.localPosition = OpenDirection * pose.push + OpenUp * pose.lift;
            entry.wedge.localRotation = Quaternion.AngleAxis(-pose.tilt, Vector3.right);
            entry.wedge.localScale = Vector3.one * pose.scale;
        }

        /// 切块 = 四分之一球面（沿用星球材质，UV 与原球体一致）+ 两个半圆切面（与球壳切面共用网格和贴图）。
        private static Transform BuildWedge(Transform model, Material shell, Mesh faceMesh, Material face)
        {
            var wedge = new GameObject("Wedge").transform;
            wedge.SetParent(model, false);
            if (shell != null)
            {
                var surface = new GameObject("Surface", typeof(MeshFilter), typeof(MeshRenderer));
                surface.transform.SetParent(wedge, false);
                surface.GetComponent<MeshFilter>().sharedMesh = WedgeShell();
                surface.GetComponent<MeshRenderer>().sharedMaterial = shell;
            }
            if (faceMesh != null)
            {
                var faces = new GameObject("Faces", typeof(MeshFilter), typeof(MeshRenderer));
                faces.transform.SetParent(wedge, false);
                faces.GetComponent<MeshFilter>().sharedMesh = faceMesh;
                faces.GetComponent<MeshRenderer>().sharedMaterial = face; // 双面材质，切块背面同样显示分层
            }
            return wedge;
        }

        /// 被切掉的四分之一球面：y > 0 且 z < 0。UV 沿用素材球体的映射：
        /// u = atan2(z, x) / 2π（取 0.5–1 段），v = 0.5 + asin(y) / π。
        private static Mesh WedgeShell()
        {
            if (wedgeShell != null) return wedgeShell;
            const int around = 32, across = 16; // around：沿 x 轴的经线方向；across：楔形张开的 90°
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= around; i++)
            {
                float a = Mathf.PI * i / around;              // 0..π，x = cos a
                for (int j = 0; j <= across; j++)
                {
                    float b = Mathf.PI * .5f * j / across;    // 0..π/2，从 +y 转到 -z
                    var p = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * Mathf.Cos(b), -Mathf.Sin(a) * Mathf.Sin(b));
                    vertices.Add(p);
                    float u = 1f - Mathf.Atan2(-p.z, p.x) / (2f * Mathf.PI);
                    uvs.Add(new Vector2(u, .5f + Mathf.Asin(Mathf.Clamp(p.y, -1f, 1f)) / Mathf.PI));
                }
            }
            for (int i = 0; i < around; i++)
            {
                for (int j = 0; j < across; j++)
                {
                    int k = i * (across + 1) + j;
                    int n = k + across + 1;
                    triangles.AddRange(new[] { k, k + 1, n, n, k + 1, n + 1 });
                }
            }
            wedgeShell = new Mesh { name = "CutawayWedgeShell" };
            wedgeShell.SetVertices(vertices);
            wedgeShell.SetUVs(0, uvs);
            wedgeShell.SetTriangles(triangles, 0);
            wedgeShell.SetNormals(vertices);
            wedgeShell.RecalculateTangents();
            wedgeShell.RecalculateBounds();
            // 法线朝外：若三角形绕序朝里则翻转。
            var t = wedgeShell.triangles;
            var v0 = vertices[t[0]];
            var faceNormal = Vector3.Cross(vertices[t[1]] - v0, vertices[t[2]] - v0);
            if (Vector3.Dot(faceNormal, v0) < 0)
            {
                for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                wedgeShell.triangles = t;
            }
            return wedgeShell;
        }

        /// 太阳卡光源会给每颗星球分配独立的渲染层并去掉烘焙夜面，剖开模型跟随原模型的设置。
        private void SyncLighting(Open entry)
        {
            if (entry.reference.Length == 0) return;
            var source = entry.reference[0];
            if (block == null) block = new MaterialPropertyBlock();
            source.GetPropertyBlock(block);
            foreach (var renderer in entry.renderers)
            {
                if (renderer == null) continue;
                renderer.renderingLayerMask = source.renderingLayerMask;
                if (renderer.sharedMaterial == source.sharedMaterial) renderer.SetPropertyBlock(block);
            }
        }

        /// 某一侧的完整排版：各层编号圆点的屏幕位置和对应标签的位置，返回被遮挡的面积作为得分（越小越好）。
        private float Plan(Open entry, Camera camera, Side side, Rect planet, Rect safe, float scale,
            Vector2[] anchors, Rect[] rects)
        {
            int count = entry.labels.Count;
            float width = LabelWidth * scale, height = LabelHeight * scale, pitch = (LabelHeight + LabelGap) * scale;
            float column = count * pitch - LabelGap * scale;
            var placed = Column(side, planet, safe, width, column, Gutter * scale);
            bool beside = side == Side.Right || side == Side.Left;
            float sign = side == Side.Left ? -1f : 1f;
            var desired = new float[count];
            for (int i = 0; i < count; i++)
            {
                var layer = entry.layers[i];
                float angle = Mathf.Lerp(OuterAngle, InnerAngle, count > 1 ? i / (count - 1f) : 0f) * Mathf.Deg2Rad;
                // 圆点放在这一层偏外的位置，最内层放在球心，相邻两层的点在屏幕上拉得更开。
                float radius = i == count - 1 ? 0f : Mathf.Lerp(layer.inner, layer.outer, .65f);
                var local = new Vector3(sign * Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
                var screen = camera.WorldToScreenPoint(entry.model.transform.TransformPoint(local));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out anchors[i]);
                // 标签在左右两侧时和自己的圆点对齐高度，引线几乎水平、互不交叉。
                desired[i] = beside ? anchors[i].y : placed.yMax - height * .5f - i * pitch;
            }
            var centers = PlanetPanelLayout.SpreadColumn(desired, pitch, safe.yMin, safe.yMax);
            float score = beside ? 0f : SidePenalty;
            for (int i = 0; i < count; i++)
            {
                rects[i] = new Rect(placed.xMin, centers[i] - height * .5f, width, height);
                score += Overlap(rects[i], obstacles);
            }
            return score;
        }

        private void LayoutLabels(Open entry, Camera camera, Rect planet, Rect safe, float scale)
        {
            int count = entry.labels.Count;
            float width = LabelWidth * scale, height = LabelHeight * scale, gap = LabelGap * scale;
            var anchors = new Vector2[count];
            var rects = new Rect[count];
            // 依次试右、左、下、上，取遮挡最少的一侧；排在星球旁边优先，当前一侧有少量优势，避免标签来回跳。
            float best = Plan(entry, camera, entry.side, planet, safe, scale, anchors, rects) - KeepSideBonus;
            Side pick = entry.side;
            foreach (var side in Sides)
            {
                if (side == entry.side) continue;
                float score = Plan(entry, camera, side, planet, safe, scale, anchors, rects);
                if (score < best) { best = score; pick = side; }
            }
            entry.side = pick;
            Plan(entry, camera, pick, planet, safe, scale, anchors, rects);

            float lowest = float.MaxValue, highest = float.MinValue;
            bool revealed = false;
            for (int i = 0; i < count; i++)
            {
                var label = entry.labels[i];
                label.holder.gameObject.SetActive(true);
                label.leader.gameObject.SetActive(true);
                // 切块离开后，标签由外到内依次出现；合上时按相反顺序淡出。
                label.group.alpha = label.leaderGroup.alpha = CutawayTimeline.LabelAlpha(entry.clock, i);
                label.group.blocksRaycasts = !entry.closing && label.group.alpha > .5f;
                bool chosen = entry.selected == i;
                label.fill.color = chosen ? Selected : PanelFill;

                var target = rects[i].center;
                label.shown = label.shown.HasValue
                    ? PlanetPanelLayout.Hold(label.shown.Value, target, HoldDistance * scale, ref label.moving,
                        Time.unscaledDeltaTime)
                    : target;
                // Clamp after smoothing as well, including the first frame after a rotation.
                var center = label.shown.Value;
                center.x = Mathf.Clamp(center.x, safe.xMin + width * .5f, safe.xMax - width * .5f);
                label.shown = center;
                var rect = new Rect(center - new Vector2(width, height) * .5f, new Vector2(width, height));
                label.root.anchoredPosition = rect.center;
                label.root.sizeDelta = new Vector2(LabelWidth, LabelHeight);
                label.root.localScale = Vector3.one * scale;
                label.dot.localScale = Vector3.one * (chosen ? 1.25f : 1f) * scale;
                lowest = Mathf.Min(lowest, rect.yMin);
                highest = Mathf.Max(highest, rect.yMax);
                if (label.group.alpha > 0f)
                {
                    exclusions.Add(rect);
                    revealed = true;
                }

                var anchor = anchors[i];
                var end = new Vector2(anchor.x <= rect.center.x ? rect.xMin : rect.xMax, rect.center.y);
                Line(label.line, anchor, end, (chosen ? 5f : 3f) * scale);
                label.dot.anchoredPosition = anchor;
            }

            bool showFact = revealed && entry.selected >= 0;
            entry.factBox.gameObject.SetActive(showFact);
            if (!showFact) return;
            entry.fact.text = entry.layers[entry.selected].fact;
            float boxHeight = entry.fact.preferredHeight + 24f;
            float scaledHeight = boxHeight * scale;
            float y = lowest - gap - scaledHeight >= safe.yMin ? lowest - gap - scaledHeight
                : Mathf.Min(highest + gap, safe.yMax - scaledHeight);
            var box = new Rect(rects[0].xMin, y, width, scaledHeight);
            entry.factBox.anchoredPosition = box.center;
            entry.factBox.sizeDelta = new Vector2(LabelWidth, boxHeight);
            entry.factBox.localScale = Vector3.one * scale;
            exclusions.Add(box);
        }

        private static void Line(RectTransform line, Vector2 from, Vector2 to, float thickness)
        {
            Vector2 delta = to - from;
            line.anchoredPosition = (from + to) * .5f;
            line.sizeDelta = new Vector2(delta.magnitude, thickness);
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        private static void SetLabelsActive(Open entry, bool active)
        {
            foreach (var label in entry.labels)
            {
                label.holder.gameObject.SetActive(active);
                label.leader.gameObject.SetActive(active);
                if (!active) { label.shown = null; label.moving = false; }
            }
            entry.factBox.gameObject.SetActive(active && entry.selected >= 0);
        }

        private Rect SafeRect()
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Screen.safeArea.min, null, out Vector2 min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Screen.safeArea.max, null, out Vector2 max);
            Rect safe = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return LabSkin.TouchScale(safe) > 1f ? LabSkin.LandscapeContent(safe)
                : Rect.MinMaxRect(min.x + 16, min.y + 16, max.x - 16, max.y - 16);
        }

        // ---------- 切面贴图 ----------

        /// 切面网格的 UV：圆心 (0.5, 0.5)，表面半径 0.4。
        private Material Face(string id, PlanetLayer[] layers)
        {
            if (faces.TryGetValue(id, out var material)) return material;
            const int size = 512;
            const float center = size * .5f, radius = size * .4f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                name = "CutawayFace_" + id
            };
            var pixels = new Color32[size * size];
            float grain = id == "sun" ? 24f : 40f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x + .5f - center, y + .5f - center).magnitude / radius;
                    var color = PlanetLayers.ColorAt(layers, r);
                    // 细微的颗粒让切面不像纯色塑料；层与层之间画一条暗线，分层一眼可辨。
                    float noise = Mathf.PerlinNoise(x / grain + 13.1f, y / grain + 7.7f) - .5f;
                    color *= 1f + noise * .18f;
                    float edge = float.MaxValue;
                    foreach (var layer in layers)
                        edge = Mathf.Min(edge, Mathf.Abs(r - layer.outer) * radius);
                    color = Color.Lerp(color * .45f, color, Mathf.Clamp01(edge - .6f));
                    color.a = 1f;
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            material = new Material(library.faceMaterial) { name = "CutawayFace_" + id };
            material.SetTexture(BaseMap, texture);
            material.mainTexture = texture;
            faces.Add(id, material);
            return material;
        }

        // ---------- 标签 UI ----------

        /// 每层的代表色（切面上这一层中间的颜色），编号圆点、标签徽章和引线都用它，一眼对上号。
        private static Color LayerTint(PlanetLayer layer) => Color.Lerp(layer.color, layer.deep, .5f);

        private static Color Ink(Color background) =>
            background.r * .299f + background.g * .587f + background.b * .114f > .55f
                ? new Color(.04f, .06f, .1f) : Color.white;

        private Label BuildLabel(Open entry, int index)
        {
            var layer = entry.layers[index];
            var tint = LayerTint(layer);
            string number = (index + 1).ToString();
            var label = new Label();
            // 引线和编号圆点放在所有标签下面的独立图层：标签排在星球下方时，长引线从其他标签背后穿过，不会压住文字。
            label.leader = NewRect("Leader_" + layer.name, lineLayer);
            label.leaderGroup = label.leader.gameObject.AddComponent<CanvasGroup>();
            label.leaderGroup.blocksRaycasts = false;
            label.holder = NewRect("Layer_" + layer.name, canvasRect);
            label.group = label.holder.gameObject.AddComponent<CanvasGroup>();
            label.line = NewRect("Line", label.leader);
            label.lineImage = label.line.gameObject.AddComponent<Image>();
            label.lineImage.color = Color.Lerp(tint, Color.white, .25f);
            label.lineImage.raycastTarget = false;
            // 切面上的编号圆点：白色外圈保证它在同色的那一层上也看得清。
            label.dot = Badge("Marker", label.leader, number, tint, MarkerSize, 18);

            label.root = NewRect("Label", label.holder);
            label.fill = label.root.gameObject.AddComponent<Image>();
            label.fill.sprite = LabSkin.Solid;
            label.fill.type = Image.Type.Sliced;
            label.fill.pixelsPerUnitMultiplier = 1.6f;
            label.fill.color = PanelFill;
            // 左侧色条 + 编号徽章，与切面上的圆点同色同号。
            var stripe = NewRect("Stripe", label.root);
            stripe.anchorMin = Vector2.zero;
            stripe.anchorMax = new Vector2(0, 1);
            stripe.pivot = new Vector2(0, .5f);
            stripe.offsetMin = new Vector2(0, 6);
            stripe.offsetMax = new Vector2(6, -6);
            var stripeImage = stripe.gameObject.AddComponent<Image>();
            stripeImage.color = tint;
            stripeImage.raycastTarget = false;
            var badge = Badge("Number", label.root, number, tint, 36, 20);
            badge.anchorMin = badge.anchorMax = new Vector2(0, .5f);
            badge.anchoredPosition = new Vector2(32, 0);

            label.title = NewText("Name", label.root, layer.name, 26, ScanStyle.Ink);
            label.title.fontStyle = FontStyle.Bold;
            // 名称较长（如 Convective zone）时缩小字号而不是被截断。
            label.title.resizeTextForBestFit = true;
            label.title.resizeTextMinSize = 18;
            label.title.resizeTextMaxSize = 26;
            Region(label.title.rectTransform, 60, 6, 10, 30);
            label.size = NewText("Size", label.root, layer.size, 19, Accent);
            Region(label.size.rectTransform, 60, 31, 10, 31);
            label.size.resizeTextForBestFit = true;
            label.size.resizeTextMinSize = 14;
            label.size.resizeTextMaxSize = 19;

            var button = label.root.gameObject.AddComponent<Button>();
            button.targetGraphic = label.fill;
            int captured = index;
            button.onClick.AddListener(() => entry.selected = entry.selected == captured ? -1 : captured);
            label.holder.gameObject.SetActive(false);
            label.leader.gameObject.SetActive(false);
            return label;
        }

        /// 带白边的彩色编号圆。
        private RectTransform Badge(string name, Transform parent, string number, Color color, float size, int fontSize)
        {
            var rim = NewRect(name, parent);
            rim.sizeDelta = new Vector2(size, size);
            var rimImage = rim.gameObject.AddComponent<Image>();
            rimImage.sprite = LabSkin.Circle;
            rimImage.color = Color.white;
            rimImage.raycastTarget = false;
            var fill = NewRect("Fill", rim);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(3, 3);
            fill.offsetMax = new Vector2(-3, -3);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = LabSkin.Circle;
            fillImage.color = color;
            fillImage.raycastTarget = false;
            var text = NewText("Digit", fill, number, fontSize, Ink(color));
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var digit = text.rectTransform;
            digit.anchorMin = Vector2.zero;
            digit.anchorMax = Vector2.one;
            digit.offsetMin = digit.offsetMax = Vector2.zero;
            return rim;
        }

        private void BuildFactBox(Open entry)
        {
            entry.factBox = NewRect("LayerFact", canvasRect);
            var image = entry.factBox.gameObject.AddComponent<Image>();
            image.sprite = LabSkin.Solid;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1.6f;
            image.color = Selected;
            image.raycastTarget = false;
            entry.fact = NewText("Fact", entry.factBox, "", 21, ScanStyle.Ink);
            entry.fact.verticalOverflow = VerticalWrapMode.Overflow;
            var rect = entry.fact.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(14, 10);
            rect.offsetMax = new Vector2(-14, -10);
            entry.factBox.gameObject.SetActive(false);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private Text NewText(string name, Transform parent, string value, int size, Color color)
        {
            var text = NewRect(name, parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static void Region(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private void OnDestroy()
        {
            foreach (var entry in new List<Open>(open.Values)) Finish(entry.content);
            foreach (var material in faces.Values)
            {
                if (material == null) continue;
                Destroy(material.mainTexture);
                Destroy(material);
            }
            if (canvasRect != null) Destroy(canvasRect.gameObject);
        }
    }
}
