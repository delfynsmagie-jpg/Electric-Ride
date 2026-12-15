using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ElectricRide.UI
{
    /// <summary>
    /// Invisible touch area over the 3D view of a shop stage: one finger (or the mouse)
    /// turns the model and tilts the view, two fingers pinch to zoom, the mouse wheel zooms.
    /// </summary>
    public sealed class StageOrbitPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler
    {
        /// <summary>Degrees to turn the turntable and to tilt the camera.</summary>
        public Action<float, float> Turn;
        /// <summary>Distance factor (&lt; 1 = closer).</summary>
        public Action<float> Zoom;

        public float degreesPerPixel = 0.28f;

        readonly Dictionary<int, Vector2> pointers = new Dictionary<int, Vector2>();
        float pinchDistance;

        public int ActivePointers => pointers.Count;

        public void OnPointerDown(PointerEventData e)
        {
            pointers[e.pointerId] = e.position;
            if (pointers.Count == 2) pinchDistance = CurrentSpread();
        }

        public void OnPointerUp(PointerEventData e)
        {
            pointers.Remove(e.pointerId);
            if (pointers.Count == 2) pinchDistance = CurrentSpread();
        }

        public void OnDrag(PointerEventData e)
        {
            if (!pointers.ContainsKey(e.pointerId)) pointers[e.pointerId] = e.position - e.delta;
            pointers[e.pointerId] = e.position;
            if (pointers.Count >= 2)
            {
                float d = CurrentSpread();
                if (pinchDistance > 10f && d > 10f) Zoom?.Invoke(pinchDistance / d);
                pinchDistance = d;
                return;
            }
            // scale with the screen so a swipe across it is about one turn whatever the phone
            float k = degreesPerPixel * 1920f / Mathf.Max(640f, Screen.width);
            Turn?.Invoke(e.delta.x * k, -e.delta.y * k * 0.6f);
        }

        public void OnScroll(PointerEventData e)
        {
            if (Mathf.Abs(e.scrollDelta.y) > 0.01f) Zoom?.Invoke(e.scrollDelta.y > 0f ? 0.9f : 1.11f);
        }

        float CurrentSpread()
        {
            Vector2 a = Vector2.zero, b = Vector2.zero;
            int i = 0;
            foreach (var p in pointers.Values)
            {
                if (i == 0) a = p;
                else if (i == 1) b = p;
                i++;
            }
            return Vector2.Distance(a, b);
        }

        void OnDisable() => pointers.Clear();
    }
}
