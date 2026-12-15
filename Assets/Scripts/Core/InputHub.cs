using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// Single place where every input source (touch HUD, keyboard, tests) writes the
    /// player's intent. Gameplay code only reads from here.
    /// </summary>
    public static class InputHub
    {
        /// <summary>Left joystick, x = right, y = forward, magnitude 0..1.</summary>
        public static Vector2 Move;
        /// <summary>Keyboard/test throttle; on the phone the joystick's forward axis accelerates.</summary>
        public static bool Throttle;
        /// <summary>True when Move comes from the touch joystick: it then points where to go, relative to the camera.</summary>
        public static bool MoveCameraRelative;
        public static bool Brake;
        public static bool Wheelie;
        /// <summary>On foot: the action button held (or Shift, pad LB): sprint.</summary>
        public static bool Sprint;
        static int jumpRequests;
        public static void RequestJump() => jumpRequests++;
        public static bool ConsumeJump()
        {
            if (jumpRequests <= 0) return false;
            jumpRequests = 0;
            return true;
        }

        /// <summary>Camera look delta in screen pixels accumulated since last read.</summary>
        static Vector2 lookDelta;
        static int interactRequests;

        public static void AddLook(Vector2 delta) => lookDelta += delta;

        public static Vector2 ConsumeLook()
        {
            var d = lookDelta;
            lookDelta = Vector2.zero;
            return d;
        }

        public static void RequestInteract() => interactRequests++;

        public static bool ConsumeInteract()
        {
            if (interactRequests <= 0) return false;
            interactRequests = 0;
            return true;
        }

        public static void ResetAll()
        {
            Move = Vector2.zero;
            Throttle = Brake = Wheelie = MoveCameraRelative = Sprint = false;
            jumpRequests = 0;
            lookDelta = Vector2.zero;
            interactRequests = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnLoad() => ResetAll();
    }
}
