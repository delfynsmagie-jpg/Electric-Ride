using ElectricRide.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// Floating virtual joystick: touching anywhere in its zone moves the base under the
    /// finger, dragging moves the knob. Value is in -1..1 on both axes.
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform baseRect;
        public RectTransform knob;
        public float radius = 130f;
        public Vector2 Value { get; private set; }
        public bool IsActive { get; private set; }

        RectTransform zone;
        Vector2 defaultPos;
        int pointerId = int.MinValue;

        void Awake()
        {
            zone = (RectTransform)transform;
        }

        void Start()
        {
            if (baseRect != null) defaultPos = baseRect.anchoredPosition;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (IsActive) return;
            pointerId = e.pointerId;
            IsActive = true;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, e.position, e.pressEventCamera, out var local))
                baseRect.anchoredPosition = LocalToAnchored(local);
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!IsActive || e.pointerId != pointerId) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(baseRect, e.position, e.pressEventCamera, out var local)) return;
            Vector2 v = Vector2.ClampMagnitude(local, radius);
            knob.anchoredPosition = v;
            Value = v / radius;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            Release();
        }

        void OnDisable() => Release();

        void Release()
        {
            IsActive = false;
            pointerId = int.MinValue;
            Value = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            if (baseRect != null) baseRect.anchoredPosition = defaultPos;
        }

        Vector2 LocalToAnchored(Vector2 local)
        {
            // zone pivot and base anchors are both bottom-left
            return local + zone.rect.size * zone.pivot;
        }
    }

    /// <summary>Button that reports whether it is held, plus a press event.</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action Pressed;
        public Image visual;
        public Color idle = new Color(0f, 0f, 0f, 0.45f);
        public Color held = new Color(0.24f, 0.86f, 0.52f, 0.75f);
        public bool IsHeld { get; private set; }
        int pointerId = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (IsHeld) return;
            pointerId = e.pointerId;
            IsHeld = true;
            if (visual != null) visual.color = held;
            Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            Release();
        }

        void OnDisable() => Release();

        void Release()
        {
            IsHeld = false;
            pointerId = int.MinValue;
            if (visual != null) visual.color = idle;
        }
    }

    /// <summary>Drag area used to orbit the camera.</summary>
    public sealed class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public float scale = 1f;
        int pointerId = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (pointerId == int.MinValue) pointerId = e.pointerId;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            // normalise to a 1080p reference so sensitivity is the same on every screen
            float k = 1080f / Mathf.Max(1f, Screen.height) * scale;
            InputHub.AddLook(e.delta * k);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointerId) pointerId = int.MinValue;
        }
    }

    /// <summary>Keeps its RectTransform inside the device safe area (notches, rounded corners).</summary>
    public sealed class SafeArea : MonoBehaviour
    {
        Rect applied;

        void Update()
        {
            Rect safe = Screen.safeArea;
            if (safe == applied || Screen.width <= 0 || Screen.height <= 0) return;
            applied = safe;
            var rt = (RectTransform)transform;
            Vector2 min = safe.position, max = safe.position + safe.size;
            min.x /= Screen.width; min.y /= Screen.height;
            max.x /= Screen.width; max.y /= Screen.height;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
