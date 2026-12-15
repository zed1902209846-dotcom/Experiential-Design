using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SolarSystemAR
{
    /// 拖动时锁定 Move 或 Spin。捏合结束后不恢复单指拖动。
    public class PlanetTapTarget : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField, Min(0f)] private float degreesPerScreen = 360f;
        private const float ReturnDuration = .36f;
        private Vector3 returnStart;
        private float returnTime;
        private bool returning;
        public Vector3 HomePosition => ToWorldPoint(anchorLocalPosition);
        public bool IsDragging => pressed && dragged;
        public ScanPlanetContent Planet => content;
        public float LastMoved { get; private set; }
        public bool Displaced => isActiveAndEnabled && !returning &&
            (transform.position - ToWorldPoint(anchorLocalPosition)).sqrMagnitude > .001f * .001f;

        // Keep the endpoint local: the printed card can move during the animation.
        public void ReturnToCard()
        {
            if (!Displaced) return;
            CancelRotation();
            pressed = false;
            returning = true;
            returnStart = transform.localPosition;
            returnTime = 0;
        }

        private void AdvanceReturn(float dt)
        {
            returnTime += dt;
            float t = Mathf.Clamp01(returnTime / ReturnDuration);
            transform.localPosition = Vector3.Lerp(returnStart, anchorLocalPosition, 1 - Mathf.Pow(1 - t, 3));
            if (t >= 1) returning = false;
        }
        [SerializeField, Min(0f)] private float moveRadius = 0.1f;
        private Vector3 anchorLocalPosition;
        private Vector3 planeLocalPoint;
        private Vector3 planeLocalNormal;
        private Vector3 grabLocalOffset;
        private bool moving;
        private bool movePlaneReady;
        private PlanetAnnotations annotations;
        private ScanPlanetContent content;
        private Vector2 pressPosition;
        private float pressTime;
        private int pointerId;
        private bool pressed;
        private bool dragged;
        private bool cancelled;
        private SelfRotation pausedSpin;

        private void Awake()
        {
            anchorLocalPosition = transform.localPosition;
        }

        private Vector3 ToWorldPoint(Vector3 point) => transform.parent != null
            ? transform.parent.TransformPoint(point) : point;

        private Vector3 ToLocalPoint(Vector3 point) => transform.parent != null
            ? transform.parent.InverseTransformPoint(point) : point;

        private Camera PointerCamera(PointerEventData data) => data.pressEventCamera != null
            ? data.pressEventCamera : Camera.main;

        private bool PointerOnMovePlane(PointerEventData data, out Vector3 point)
        {
            point = Vector3.zero;
            var camera = PointerCamera(data);
            if (camera == null) return false;
            var normal = transform.parent != null
                ? transform.parent.TransformDirection(planeLocalNormal) : planeLocalNormal;
            var plane = new Plane(normal, ToWorldPoint(planeLocalPoint));
            var ray = camera.ScreenPointToRay(data.position);
            if (!plane.Raycast(ray, out float distance)) return false;
            point = ray.GetPoint(distance);
            return true;
        }

        private static int TouchCount()
        {
            int count = 0;
            if (Touchscreen.current != null)
                foreach (var touch in Touchscreen.current.touches)
                    if (touch.press.isPressed) count++;
            return count;
        }

        private void Update()
        {
            // 加入第二根手指后，本次按压不再恢复单指旋转，避免缩放结束时跳动。
            if (pressed && (TouchCount() > 1 || (annotations != null && annotations.InputBlocked))) CancelRotation();
            if (returning) AdvanceReturn(Time.unscaledDeltaTime);
        }

        public void Initialize(PlanetAnnotations owner, ScanPlanetContent planet)
        {
            annotations = owner;
            content = planet;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (returning || (annotations != null && annotations.InputBlocked)) { cancelled = true; return; }
            if (annotations != null) annotations.PointerDown(eventData.pointerId);
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (pressed)
            {
                CancelRotation();
                return;
            }
            pressPosition = eventData.position;
            pressTime = Time.unscaledTime;
            pointerId = eventData.pointerId;
            pressed = true;
            dragged = false;
            moving = false;
            movePlaneReady = false;
            var camera = PointerCamera(eventData);
            if (camera != null)
            {
                planeLocalPoint = transform.localPosition;
                planeLocalNormal = transform.parent != null
                    ? transform.parent.InverseTransformDirection(camera.transform.forward)
                    : camera.transform.forward;
                if (PointerOnMovePlane(eventData, out var hit))
                {
                    grabLocalOffset = transform.localPosition - ToLocalPoint(hit);
                    movePlaneReady = true;
                }
            }
            cancelled = TouchCount() > 1;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (annotations != null) annotations.PointerUp(eventData.pointerId);
            if (eventData.pointerId != pointerId) return;
            pressed = false;
            ResumeSpin();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!pressed || eventData.pointerId != pointerId) return;
            dragged = true;
            eventData.eligibleForClick = false;
            if (TouchCount() > 1) CancelRotation();
            if (cancelled) return;
            // 手势开始时固定模式，旋转过程中停顿不会突然切换为移动。
            moving = annotations == null || !annotations.SpinMode;
            if (moving && !movePlaneReady) { CancelRotation(); return; }
            var spin = GetComponent<SelfRotation>();
            if (spin != null && spin.enabled)
            {
                pausedSpin = spin;
                spin.enabled = false;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!pressed || !dragged || eventData.pointerId != pointerId || cancelled) return;
            if (annotations != null && annotations.InputBlocked) { CancelRotation(); return; }
            if (TouchCount() > 1) { CancelRotation(); return; }
            if (moving)
            {
                if (PointerOnMovePlane(eventData, out var hit))
                {
                    var desired = ToWorldPoint(ToLocalPoint(hit) + grabLocalOffset);
                    var anchor = ToWorldPoint(anchorLocalPosition);
                    transform.position = anchor + Vector3.ClampMagnitude(desired - anchor, moveRadius);
                    LastMoved = Time.unscaledTime;
                }
                return;
            }
            var camera = eventData.pressEventCamera;
            if (camera == null) camera = Camera.main;
            if (camera == null) return;
            float sensitivity = degreesPerScreen / Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));
            transform.Rotate(camera.transform.up, -eventData.delta.x * sensitivity, Space.World);
            transform.Rotate(camera.transform.right, eventData.delta.y * sensitivity, Space.World);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == pointerId) ResumeSpin();
        }

        private void CancelRotation()
        {
            cancelled = true;
            ResumeSpin();
        }

        private void ResumeSpin()
        {
            if (pausedSpin != null) pausedSpin.enabled = true;
            pausedSpin = null;
        }

        private void OnDisable()
        {
            if (returning) transform.localPosition = anchorLocalPosition;
            returning = false;
            if (annotations != null) annotations.PointerUp(pointerId);
            pressed = false;
            cancelled = true;
            ResumeSpin();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (annotations == null || dragged || cancelled || TouchCount() > 1 ||
                eventData.button != PointerEventData.InputButton.Left ||
                eventData.pointerId != pointerId || eventData.dragging || Time.unscaledTime - pressTime >= 0.6f) return;
            float threshold = Mathf.Max(12f, Screen.dpi > 0 ? Screen.dpi * 0.08f : 12f);
            if (Vector2.Distance(pressPosition, eventData.position) > threshold) return;
            if (annotations.CanOpenFromTap) annotations.Show(content);
        }
    }
}
