using UnityEngine;

namespace SolarSystemAR
{
    /// 剖面打开动画的时间轴（单位：秒，clock 从 0 走到 Duration；关闭时倒着走回 0）。
    /// 0.00–0.35  完整的星球转向镜头，切块还在原位
    /// 0.35–0.80  切下来的那一块沿切口方向往外推出一点，露出裂缝
    /// 0.65–1.75  切块向上抬起、微微翻转，离开星球
    /// 1.35–1.75  切块缩小消失
    /// 1.80 起    各层标签由外到内依次出现
    public static class CutawayTimeline
    {
        public const float Duration = 2.7f;
        public const float CloseSpeed = 1.7f;   // 合上比打开快一些，访客不用等太久
        public const float RevealStart = 1.8f;
        public const float RevealStep = .2f;
        public const float FadeSeconds = .25f;

        public const float PushDistance = .35f; // 以星球半径为单位
        public const float LiftDistance = 2.1f;
        public const float TiltDegrees = 28f;

        public struct Pose
        {
            public float push, lift, tilt, scale;
            public bool Visible => scale > .001f;
        }

        public static Pose Wedge(float clock)
        {
            float push = Ease((clock - .35f) / .45f);
            float lift = Ease((clock - .65f) / 1.1f);
            float shrink = Ease((clock - 1.35f) / .4f);
            return new Pose
            {
                push = push * PushDistance,
                lift = lift * LiftDistance,
                tilt = lift * TiltDegrees,
                scale = 1f - shrink
            };
        }

        /// 第 index 层标签（0 = 最外层）的透明度。
        public static float LabelAlpha(float clock, int index) =>
            Mathf.Clamp01((clock - RevealStart - index * RevealStep) / FadeSeconds);

        public static float Advance(float clock, float deltaTime, bool closing) =>
            Mathf.Clamp(clock + (closing ? -CloseSpeed : 1f) * deltaTime, 0f, Duration);

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
