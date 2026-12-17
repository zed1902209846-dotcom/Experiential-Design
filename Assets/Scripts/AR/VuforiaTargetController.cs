using UnityEngine;

namespace SolarSystemAR
{
    /// Vuforia 目标追踪桥接（Image Target）。
    /// 真机（VUFORIA_ENABLED）：监听 ObserverBehaviour 状态并转发 targetName；
    /// 编辑器测试：组件右上角菜单 Simulate Found/Lost，用 simulateTargetName 指定模拟目标名。
    public class VuforiaTargetController : MonoBehaviour
    {
        [SerializeField] private string simulateTargetName = "earth";

#if VUFORIA_ENABLED
        private Vuforia.ObserverBehaviour observer;
        private string trackedTargetName;

        private void Awake()
        {
            // ScanScene creates its own models. The stock handler otherwise switches
            // off renderers and colliders before our brief occlusion grace can run.
            if (gameObject.scene.name == SceneNavigator.Scan &&
                GetComponent("DefaultObserverEventHandler") is Behaviour handler)
                handler.enabled = false;
        }

        private void OnEnable()
        {
            observer = GetComponent<Vuforia.ObserverBehaviour>();
            if (observer == null) return;
            observer.OnTargetStatusChanged += OnStatusChanged;
            OnStatusChanged(observer, observer.TargetStatus);
        }

        private void OnDisable()
        {
            if (observer != null) observer.OnTargetStatusChanged -= OnStatusChanged;
            SetTrackedTarget(null);
        }

        private void OnStatusChanged(Vuforia.ObserverBehaviour behaviour, Vuforia.TargetStatus status)
        {
            // Extended tracking can retain a pose after the physical card leaves the camera view.
            Debug.Log($"Target status: {behaviour.TargetName} {status.Status} -- {status.StatusInfo}");
            SetTrackedTarget(status.Status == Vuforia.Status.TRACKED ? behaviour.TargetName : null, true);
        }

        private void SetTrackedTarget(string targetName, bool allowGrace = false)
        {
            if (trackedTargetName == targetName) return;
            string previousTargetName = trackedTargetName;
            trackedTargetName = targetName;
            if (!string.IsNullOrEmpty(previousTargetName)) Notify(false, previousTargetName, true, allowGrace);
            if (!string.IsNullOrEmpty(targetName)) Notify(true, targetName, true);
        }
#endif

        private void Notify(bool found, string targetName, bool fromCamera = false, bool allowGrace = false)
        {
            var scan = FindFirstObjectByType<ScanController>(FindObjectsInactive.Include);
            if (scan != null)
            {
                var content = GetComponentInChildren<ScanPlanetContent>(true);
                // Editor menu simulations have no camera pose and share the scene origin.
                if (fromCamera)
                {
                    if (found) scan.Tracking.Begin(targetName, transform, content);
                    else scan.Tracking.End(targetName, transform, allowGrace && scan.AllowOcclusion);
                }
                else if (found) scan.OnTrackingFound(targetName, content);
                else scan.OnTrackingLost(targetName, content);
            }
            var legacy = FindFirstObjectByType<PlanetScanController>(FindObjectsInactive.Include);
            if (legacy != null)
            {
                if (found) legacy.OnTrackingFound(targetName);
                else legacy.OnTrackingLost();
            }
        }

        [ContextMenu("Simulate Found")]
        public void SimulateFound()
        {
            Notify(true, simulateTargetName);
        }

        [ContextMenu("Simulate Lost")]
        public void SimulateLost()
        {
            Notify(false, simulateTargetName);
        }
    }
}
