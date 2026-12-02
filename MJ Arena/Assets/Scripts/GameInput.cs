using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MJArena
{
    /// <summary>One-button input: touch, mouse, or Space / Up arrow.</summary>
    public static class GameInput
    {
#if UNITY_EDITOR
        // Editor-only: lets automated play tests press the button.
        static bool simPending;
        static float simHoldUntil = -1f;
        public static void SimulatePress(float holdSeconds) { simPending = true; simHoldUntil = Time.time + holdSeconds; }
#endif

#if ENABLE_INPUT_SYSTEM
        // Touches are read through EnhancedTouch: unlike Touchscreen.primaryTouch it reports every finger
        // and keeps a touch that began and ended within one frame (a very quick tap), so no tap is lost.
        // A touch is identified by its id AND start time: the Device Simulator (and some phones)
        // reuse the same id, and a touch whose release got lost can stay "active" forever.
        static readonly System.Collections.Generic.HashSet<double> seenTouches = new System.Collections.Generic.HashSet<double>();
        static readonly System.Collections.Generic.HashSet<double> liveTouches = new System.Collections.Generic.HashSet<double>();
        static int cachedFrame = -1;
        static bool touchPressed, touchHeld;
        static Vector2 touchPressPos;   // where this frame's new touch began (GALAXY RUN: top half = up, bottom = down)
        /// <summary>Nobody holds a jump this long: an older "held" touch is a stuck one and is ignored.</summary>
        const double MaxHoldSeconds = 1.5;

        static void PollTouches()
        {
            if (cachedFrame == Time.frameCount) return;
            // Not polled last frame (menus, a dead runner): a finger that is already down, e.g. from
            // tapping RETRY, is not a new jump press unless it really began this frame.
            bool continuous = cachedFrame == Time.frameCount - 1;
            cachedFrame = Time.frameCount;
            touchPressed = false;
            touchHeld = false;
            if (!UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.enabled)
                UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Enable();

            double now = UnityEngine.InputSystem.LowLevel.InputState.currentTime;   // same clock as touch.startTime
            liveTouches.Clear();
            foreach (var t in UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches)
            {
                double key = t.startTime * 1000.0 + t.touchId;   // unique per touch, even with reused ids
                liveTouches.Add(key);
                var ph = t.phase;
                if (seenTouches.Add(key) && (continuous || ph == UnityEngine.InputSystem.TouchPhase.Began))
                {
                    touchPressed = true;   // a touch we haven't seen yet = new press
                    touchPressPos = t.startScreenPosition;
                }
                bool down = ph != UnityEngine.InputSystem.TouchPhase.Ended && ph != UnityEngine.InputSystem.TouchPhase.Canceled;
                if (down && now - t.startTime < MaxHoldSeconds) touchHeld = true;
            }
            seenTouches.IntersectWith(liveTouches);   // forget finished touches
        }
#endif

        public static bool PressedThisFrame()
        {
#if UNITY_EDITOR
            if (simPending) { simPending = false; return true; }
#endif
#if ENABLE_INPUT_SYSTEM
            PollTouches();
            if (touchPressed) return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame)) return true;
            return false;
#else
            return Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow);
#endif
        }

        /// <summary>GALAXY RUN lanes: Up / W = +1 (up), Down / S = -1 (down), a tap / click / Space = 2 (switch to the
        /// other lane - developer: every press changes the lane, no matter where), none = 0. Presses on `IgnoreAt`
        /// (the BOOST button) don't count.</summary>
        public const int LaneToggle = 2;
        public static int LanePressThisFrame()
        {
#if UNITY_EDITOR
            if (simPending) { simPending = false; return LaneToggle; }
#endif
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) return LaneToggle;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) return 1;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) return -1;
            }
            PollTouches();
            if (touchPressed) return LaneAt(touchPressPos);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return LaneAt(Mouse.current.position.ReadValue());
            return 0;
#else
            if (Input.GetKeyDown(KeyCode.Space)) return LaneToggle;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) return 1;
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) return -1;
            if (Input.GetMouseButtonDown(0)) return LaneAt(Input.mousePosition);
            return 0;
#endif
        }

        /// <summary>A screen spot a lane press must ignore (set by the HUD: the BOOST button).</summary>
        public static System.Func<Vector2, bool> IgnoreAt;

        static int LaneAt(Vector2 screen)
        {
            if (IgnoreAt != null && IgnoreAt(screen)) return 0;
            return LaneToggle;
        }

        /// <summary>A tap/click while spectating (not on a UI button): switch who the camera follows.</summary>
        public static bool SpectateTapThisFrame()
        {
            if (!PressedThisFrame()) return false;
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && es.IsPointerOverGameObject()) return false;
            return true;
        }

        public static bool IsHeld()
        {
#if UNITY_EDITOR
            if (Time.time < simHoldUntil) return true;
#endif
#if ENABLE_INPUT_SYSTEM
            PollTouches();
            if (touchHeld) return true;
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return true;
            if (Keyboard.current != null && (Keyboard.current.spaceKey.isPressed || Keyboard.current.upArrowKey.isPressed)) return true;
            return false;
#else
            return Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.UpArrow);
#endif
        }
    }
}
