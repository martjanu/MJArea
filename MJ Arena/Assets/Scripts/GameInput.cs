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
        // A touch whose release was missed (seen in the Device Simulator) can't block later taps either:
        // every new touch id counts as a fresh press.
        static readonly System.Collections.Generic.HashSet<int> seenTouches = new System.Collections.Generic.HashSet<int>();
        static readonly System.Collections.Generic.List<int> liveTouches = new System.Collections.Generic.List<int>();
        static int cachedFrame = -1;
        static bool touchPressed, touchHeld;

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

            liveTouches.Clear();
            foreach (var t in UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches)
            {
                liveTouches.Add(t.touchId);
                var ph = t.phase;
                if (seenTouches.Add(t.touchId) && (continuous || ph == UnityEngine.InputSystem.TouchPhase.Began))
                    touchPressed = true;   // a touch we haven't seen yet = new press
                if (ph != UnityEngine.InputSystem.TouchPhase.Ended && ph != UnityEngine.InputSystem.TouchPhase.Canceled) touchHeld = true;
            }
            seenTouches.IntersectWith(liveTouches);   // forget finished touches (ids get reused)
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
