using System.Collections.Generic;
using UnityEngine;

namespace SolarSystemAR
{
    /// 多卡片扫描：每个目标独立显示模型、名称和点击介绍。
    public class ScanController : MonoBehaviour
    {
        [SerializeField] private ARScanUIController scanUI;
        private PlanetAnnotations annotations;
        private GravityJumpComparison gravityLab;
        private SunQuizMode quiz;
        private ARSceneLighting lighting;
        private readonly Dictionary<string, ScanPlanetContent> trackedContents = new Dictionary<string, ScanPlanetContent>();
        internal readonly CardTrackingFilter Tracking = new CardTrackingFilter();
        internal bool AllowOcclusion => gameObject.scene.name == SceneNavigator.Scan && quiz != null && !quiz.Active;
        private int previousSleepTimeout;
        private ScanPlanetContent beforeQuiz;

        private void Awake()
        {
            Tracking.Found += OnTrackingFound;
            Tracking.Lost += OnTrackingLost;
            // 展馆里访客常常只举着手机看而不触屏：扫描期间保持屏幕常亮，离开场景时恢复。
            previousSleepTimeout = Screen.sleepTimeout;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            lighting = GetComponent<ARSceneLighting>();
            if (lighting == null) lighting = gameObject.AddComponent<ARSceneLighting>();
            annotations = GetComponent<PlanetAnnotations>();
            if (annotations == null) annotations = gameObject.AddComponent<PlanetAnnotations>();
            gravityLab = GetComponent<GravityJumpComparison>();
            if (gravityLab == null) gravityLab = gameObject.AddComponent<GravityJumpComparison>();
            quiz = GetComponent<SunQuizMode>();
            if (quiz == null) quiz = gameObject.AddComponent<SunQuizMode>();
            quiz.ModeChanged += OnQuizModeChanged;
            if (scanUI == null) return;
            annotations.ProfileOpened += OnProfileOpened;
            scanUI.BeginMuseumGuide();
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            Tracking.Tick(camera != null ? camera.transform : null, Time.unscaledDeltaTime);
        }

        public void OnTrackingFound(string targetName, ScanPlanetContent content)
        {
            var info = PlanetData.Find(targetName);
            if (info == null)
            {
                Debug.LogWarning("ScanController: 未识别的目标 " + targetName);
                return;
            }
            if (content == null)
            {
                Debug.LogWarning("ScanController: 目标缺少行星模型 " + targetName);
                return;
            }
            if (trackedContents.TryGetValue(info.id, out var previous))
            {
                if (previous == content) return;
                HideContent(previous);
            }
            trackedContents[info.id] = content;
            content.Show();
            if (content.Model != null) annotations.Track(content, info);
            if (gameObject.scene.name == SceneNavigator.Scan) content.Present(info.id);
            SyncActivities();
            SyncSunlight();
            if (scanUI == null) return;
            scanUI.OnMuseumCardFound(CardName(info), gravityLab.SecondPlanetId != null);
        }

        public void OnTrackingLost(string targetName, ScanPlanetContent content)
        {
            var info = PlanetData.Find(targetName);
            if (info == null || !trackedContents.TryGetValue(info.id, out var activeContent)
                || activeContent != content) return;
            bool interrupted = gravityLab.IsJumping && (info.id == gravityLab.FirstPlanetId || info.id == gravityLab.SecondPlanetId);
            HideContent(activeContent);
            trackedContents.Remove(info.id);
            SyncActivities();
            SyncSunlight();
            if (scanUI == null) return;
            scanUI.OnMuseumCardLost(CardName(info), trackedContents.Count > 0, interrupted);
        }

        /// 手动重置；单张卡丢失使用带目标名的重载。
        public void OnTrackingLost()
        {
            Tracking.Clear();
            foreach (var content in trackedContents.Values) HideContent(content);
            trackedContents.Clear();
            SyncActivities();
            SyncSunlight();
            if (scanUI == null) return;
            scanUI.BeginMuseumGuide();
        }

        /// 谜题模式和行星实验室互斥：谜题期间实验室收起，学生不会被两套问题同时打扰。
        private void SyncActivities()
        {
            if (gravityLab.enabled) gravityLab.Sync(trackedContents);
            quiz.Sync(trackedContents);
        }

        private void OnQuizModeChanged(bool quizOn)
        {
            if (quizOn)
            {
                var drawer = GetComponent<PlanetInfoDrawer>();
                beforeQuiz = drawer != null ? drawer.Current : null;
                annotations.Close();
                // 先用空集合清掉实验室的火柴人、演示效果和面板，再停用它。
                gravityLab.Sync(new Dictionary<string, ScanPlanetContent>());
                gravityLab.enabled = false;
            }
            else
            {
                gravityLab.enabled = true;
                gravityLab.Sync(trackedContents);
                if (beforeQuiz != null && trackedContents.ContainsValue(beforeQuiz)) annotations.Show(beforeQuiz);
                beforeQuiz = null;
            }
            if (scanUI != null) scanUI.SetQuizMode(quizOn);
        }

        private void OnProfileOpened(PlanetData.Info info)
        {
            if (scanUI != null && gravityLab.SecondPlanetId == null && gameObject.scene.name == SceneNavigator.Scan)
                scanUI.OnMuseumProfileOpened(info.id);
        }

        private static string CardName(PlanetData.Info info)
        {
            return info.id == "solarsystem" ? "Solar System" : info.display;
        }

        private void SyncSunlight()
        {
            lighting.Sync(trackedContents);
            if (scanUI != null) scanUI.SetSunlight(lighting.SunActive);
        }

        public void GoBack()
        {
            SceneNavigator.GoTo(SceneNavigator.MainMenu);
        }

        private void OnDestroy()
        {
            if (quiz != null) quiz.ModeChanged -= OnQuizModeChanged;
            if (annotations != null)
            {
                annotations.ProfileOpened -= OnProfileOpened;
            }
            Screen.sleepTimeout = previousSleepTimeout;
        }

        private void HideContent(ScanPlanetContent content)
        {
            annotations.Untrack(content);
            if (content != null) content.Hide();
        }
    }
}
