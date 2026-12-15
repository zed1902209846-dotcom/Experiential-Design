using System.Collections.Generic;
using UnityEngine;

namespace SolarSystemAR
{
    /// Canvas 本地坐标。介绍框和名称均避开所有可见星球；没有可读空间时收起介绍框。
    public static class PlanetPanelLayout
    {
        private const float PlanetGap = 20f;
        private const float PanelGap = 12f;
        private const float SwitchPenalty = 80f;
        private const float FollowSlow = 5f, FollowFast = 28f, FollowFastDistance = 120f;

        // Reserve the entire docked edge so the layer labels and their detail box
        // cannot slip behind the drawer, even while it expands or tracking moves.
        public static Rect CutawayArea(Rect safe, Rect drawer)
        {
            if (drawer.height <= 0 || drawer.width <= 0) return safe;
            if (drawer.width > safe.width * .6f)
                safe.yMin = Mathf.Clamp(drawer.yMax + 8f, safe.yMin, safe.yMax);
            else if (drawer.center.x > safe.center.x)
                safe.xMax = Mathf.Clamp(drawer.xMin - 20f, safe.xMin, safe.xMax);
            else
                safe.xMin = Mathf.Clamp(drawer.xMax + 20f, safe.xMin, safe.xMax);
            return safe;
        }

        public static bool PlaceOverlay(Rect safe, IList<Rect> obstacles, Vector2 preferred, Vector2 minimum, out Rect rect)
        {
            return FindSpace(FreeSpace(safe, obstacles, PlanetGap), new Rect(safe.center.x, safe.yMin, 0, 0),
                preferred, minimum, out rect);
        }

        public static bool Arrange(Rect safe, IList<Rect> targets, IList<Rect> planets, List<Rect> result)
        {
            return Arrange(safe, targets, planets, null, result);
        }

        /// previousOffsets：与 targets 一一对应，上一帧介绍框中心相对星球中心的偏移（没有则为 null）。
        public static bool Arrange(Rect safe, IList<Rect> targets, IList<Rect> planets,
            IList<Vector2?> previousOffsets, List<Rect> result)
        {
            result.Clear();
            var free = FreeSpace(safe, planets, PlanetGap);
            bool allPlaced = true;
            for (int i = 0; i < targets.Count; i++)
            {
                Rect rect;
                // 新近打开的框优先；正文滚动，不再用覆盖星球的居中网格兜底。
                if (FindSpace(free, targets[i], new Vector2(320, targets.Count == 1 ? 400 : 340),
                    new Vector2(260, 180), out rect,
                    previousOffsets != null && i < previousOffsets.Count ? previousOffsets[i] : null))
                {
                    result.Add(rect);
                    Subtract(free, Expand(rect, PanelGap));
                }
                else
                {
                    result.Add(Rect.zero);
                    allPlaced = false;
                }
            }
            return allPlaced;
        }

        public static bool PlaceLabel(Rect safe, Rect target, IList<Rect> planets, IList<Rect> occupied, out Rect rect)
        {
            return PlaceLabel(safe, target, planets, occupied, null, out rect);
        }

        public static bool PlaceProfileToLeft(Rect safe, Rect target, IList<Rect> obstacles, IList<Rect> occupied,
            Vector2 preferred, out Rect rect)
        {
            var free = FreeSpace(safe, obstacles, PlanetGap);
            foreach (var profile in occupied) Subtract(free, Expand(profile, PanelGap));
            var minimum = new Vector2(212f, 190f);
            // Prefer directly beside the planet. A place above or below its left half can fit near an edge.
            return FindSpace(free, target, preferred, minimum, out rect, rightLimit: target.xMin - PanelGap)
                || FindSpace(free, target, preferred, minimum, out rect, rightLimit: target.center.x - PanelGap);
        }

        /// previousOffset：上一帧名称中心相对星球中心的偏移。上下两侧得分接近时保持原来的一侧，
        /// 避免追踪抖动让名称在星球上方和下方之间来回跳。
        public static bool PlaceLabel(Rect safe, Rect target, IList<Rect> planets, IList<Rect> occupied,
            Vector2? previousOffset, out Rect rect)
        {
            var free = FreeSpace(safe, planets, PlanetGap);
            foreach (var panel in occupied)
                if (panel.width > 0 && panel.height > 0) Subtract(free, Expand(panel, PanelGap));
            return FindSpace(free, target, new Vector2(220, 80), new Vector2(180, 64), out rect, previousOffset);
        }

        /// 让显示位置平滑地追向布局位置：几像素的追踪抖动被大幅削弱，大幅移动（换边、快速移动设备）仍然跟得紧。
        public static Vector2 Follow(Vector2 shown, Vector2 target, float deltaTime)
        {
            float distance = Vector2.Distance(shown, target);
            if (distance < 0.01f) return target;
            float rate = Mathf.Lerp(FollowSlow, FollowFast, distance / FollowFastDistance);
            return Vector2.Lerp(shown, target, 1f - Mathf.Exp(-rate * Mathf.Max(0f, deltaTime)));
        }

        /// 面板离开星球多远就该挪过去（画布单位，面板近边到星球近边）。
        public const float MaxPanelDrift = 110f;

        /// 资料面板防抖：上一帧的位置只要仍然合适（在安全区内、不压住星球和其他面板、离星球不太远）
        /// 就原地不动，手抖和识别抖动都不会带着面板晃；位置不再合适时才平滑滑到新的布局位置，
        /// 滑动过程中不中途停下。moving 记录是否正在滑动，由调用方每帧保存。
        public static Rect Steady(Rect shown, Rect target, Rect safe, Rect planet, IList<Rect> obstacles,
            IList<Rect> occupied, ref bool moving, float deltaTime)
        {
            // 尺寸变化（同时打开的面板数变了）直接采用新尺寸，保持中心不跳。
            if (Mathf.Abs(shown.width - target.width) > 0.5f || Mathf.Abs(shown.height - target.height) > 0.5f)
                shown = new Rect(shown.center - target.size * 0.5f, target.size);
            if (!moving && StillFits(shown, safe, planet, obstacles, occupied)) return shown;
            moving = true;
            var center = Follow(shown.center, target.center, deltaTime);
            if (Vector2.Distance(center, target.center) < 1f)
            {
                moving = false;
                return target;
            }
            return new Rect(center - target.size * 0.5f, target.size);
        }

        public static bool StillFits(Rect rect, Rect safe, Rect planet, IList<Rect> obstacles, IList<Rect> occupied)
        {
            const float tolerance = 1f;
            if (rect.xMin < safe.xMin - tolerance || rect.yMin < safe.yMin - tolerance
                || rect.xMax > safe.xMax + tolerance || rect.yMax > safe.yMax + tolerance) return false;
            // 比布局时的间距放宽一半，留出抖动余量。
            foreach (var obstacle in obstacles)
                if (rect.Overlaps(Expand(obstacle, PlanetGap * 0.5f))) return false;
            foreach (var other in occupied)
                if (rect.Overlaps(Expand(other, PanelGap * 0.5f))) return false;
            float dx = Mathf.Max(0f, Mathf.Max(planet.xMin - rect.xMax, rect.xMin - planet.xMax));
            float dy = Mathf.Max(0f, Mathf.Max(planet.yMin - rect.yMax, rect.yMin - planet.yMax));
            return Mathf.Sqrt(dx * dx + dy * dy) <= MaxPanelDrift;
        }

        /// 小范围抖动不跟：目标离显示位置不超过 deadZone 时保持不动；超过后平滑追上并在到位后重新静止。
        public static Vector2 Hold(Vector2 shown, Vector2 target, float deadZone, ref bool moving, float deltaTime)
        {
            if (!moving && Vector2.Distance(shown, target) <= deadZone) return shown;
            moving = true;
            var next = Follow(shown, target, deltaTime);
            if (Vector2.Distance(next, target) < 1f)
            {
                moving = false;
                return target;
            }
            return next;
        }

        /// 引出标签沿一列排开：每个标签尽量和它指向的点同一高度（引线接近水平、不交叉），
        /// 彼此至少间隔 pitch，并整体限制在 [bottom, top] 内。desired 按从上到下的顺序给出中心高度。
        public static float[] SpreadColumn(IList<float> desired, float pitch, float bottom, float top)
        {
            int n = desired.Count;
            var y = new float[n];
            if (n == 0) return y;
            // 放不下时压缩间距，保证全部在范围内。
            pitch = Mathf.Min(pitch, Mathf.Max(0f, top - bottom) / n);
            float half = pitch * 0.5f;
            for (int i = 0; i < n; i++)
            {
                // 每个位置的上下限都给后面（下面）的标签留够空间，所以一次从上往下排就不会挤出底边。
                y[i] = Mathf.Clamp(desired[i], bottom + half + pitch * (n - 1 - i), top - half - pitch * i);
                if (i > 0) y[i] = Mathf.Min(y[i], y[i - 1] - pitch);
            }
            return y;
        }

        private static List<Rect> FreeSpace(Rect safe, IList<Rect> planets, float gap)
        {
            var free = new List<Rect>();
            if (safe.width <= 0 || safe.height <= 0) return free;
            free.Add(safe);
            foreach (var planet in planets) Subtract(free, Expand(planet, gap));
            return free;
        }

        private static bool FindSpace(List<Rect> free, Rect target, Vector2 preferred, Vector2 minimum, out Rect result,
            Vector2? previousOffset = null, float rightLimit = float.PositiveInfinity)
        {
            result = Rect.zero;
            float best = float.PositiveInfinity;
            foreach (var available in free)
            {
                var space = available;
                space.xMax = Mathf.Min(space.xMax, rightLimit);
                float width = Mathf.Min(preferred.x, space.width);
                float height = Mathf.Min(preferred.y, space.height);
                if (width < minimum.x || height < minimum.y) continue;
                var candidate = new Rect(
                    Mathf.Clamp(target.center.x - width * 0.5f, space.xMin, space.xMax - width),
                    Mathf.Clamp(target.center.y - height * 0.5f, space.yMin, space.yMax - height), width, height);
                // 兼顾与所属星球的距离和可阅读面积；同一输入始终得到相同结果。
                float score = Vector2.Distance(candidate.center, target.center)
                    + (1f - width * height / (preferred.x * preferred.y)) * 240f;
                // 换边要比留在原处明显更好才值得，否则保持上一帧的位置关系。
                if (previousOffset.HasValue)
                    score += Mathf.Min(SwitchPenalty,
                        Vector2.Distance(candidate.center - target.center, previousOffset.Value));
                if (score >= best) continue;
                best = score;
                result = candidate;
            }
            return result.width > 0;
        }

        private static Rect Expand(Rect rect, float gap) => Rect.MinMaxRect(
            rect.xMin - gap, rect.yMin - gap, rect.xMax + gap, rect.yMax + gap);

        private static void Subtract(List<Rect> free, Rect obstacle)
        {
            // 保留重叠的最大空矩形，避免把星球上方/下方本来连续的空间切碎。
            for (int i = free.Count - 1; i >= 0; i--)
            {
                var space = free[i];
                if (!space.Overlaps(obstacle)) continue;
                free.RemoveAt(i);
                if (obstacle.xMin > space.xMin)
                    free.Add(Rect.MinMaxRect(space.xMin, space.yMin, obstacle.xMin, space.yMax));
                if (obstacle.xMax < space.xMax)
                    free.Add(Rect.MinMaxRect(obstacle.xMax, space.yMin, space.xMax, space.yMax));
                if (obstacle.yMin > space.yMin)
                    free.Add(Rect.MinMaxRect(space.xMin, space.yMin, space.xMax, obstacle.yMin));
                if (obstacle.yMax < space.yMax)
                    free.Add(Rect.MinMaxRect(space.xMin, obstacle.yMax, space.xMax, space.yMax));
            }
            for (int i = free.Count - 1; i >= 0; i--)
                for (int j = 0; j < free.Count; j++)
                {
                    if (i == j) continue;
                    var a = free[i]; var b = free[j];
                    if (a.xMin < b.xMin || a.yMin < b.yMin || a.xMax > b.xMax || a.yMax > b.yMax) continue;
                    free.RemoveAt(i);
                    break;
                }
        }
    }
}
