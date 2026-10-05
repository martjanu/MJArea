#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MJArena.Dev
{
    /// <summary>Editor-only check that GameInput sees every tap (quick taps, a stuck finger, a held finger).</summary>
    public class InputCheck : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";

        public static void Begin()
        {
            Done = false; Report = "running...";
            new GameObject("InputCheck").AddComponent<InputCheck>().StartCoroutine2();
        }

        void StartCoroutine2() { StartCoroutine(Run()); }

        Touchscreen ts;
        readonly StringBuilder log = new StringBuilder();
        int passed, total;

        void Touch(int id, UnityEngine.InputSystem.TouchPhase phase)
        {
            InputSystem.QueueStateEvent(ts, new TouchState { touchId = id, phase = phase, position = new Vector2(200, 200) });
        }

        IEnumerator CountPresses(int frames, System.Action<int, bool> result)
        {
            int presses = 0; bool held = false;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                if (GameInput.PressedThisFrame()) presses++;
                held |= GameInput.IsHeld();
            }
            result(presses, held);
        }

        void Check(string name, bool ok, string info)
        {
            total++; if (ok) passed++;
            log.AppendLine((ok ? "OK   " : "FAIL ") + name + " " + info);
        }

        IEnumerator Run()
        {
            ts = Touchscreen.current;
            bool added = false;
            if (ts == null) { ts = InputSystem.AddDevice<Touchscreen>(); added = true; }
            int p = 0; bool h = false;
            System.Action<int, bool> grab = (a, b) => { p = a; h = b; };

            // 1. normal tap over several frames
            Touch(1, UnityEngine.InputSystem.TouchPhase.Began);
            yield return CountPresses(3, grab);
            Touch(1, UnityEngine.InputSystem.TouchPhase.Ended);
            int p1 = p; bool h1 = h;
            yield return CountPresses(3, grab);
            Check("normal tap", p1 == 1 && h1 && p == 0, "presses=" + p1 + " held=" + h1 + " after=" + p);

            // 2. very quick tap: began + ended before the game reads input
            Touch(2, UnityEngine.InputSystem.TouchPhase.Began);
            Touch(2, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return CountPresses(3, grab);
            Check("quick tap (same frame)", p == 1, "presses=" + p);

            // 3. stuck finger (release never arrives), then two new taps
            Touch(3, UnityEngine.InputSystem.TouchPhase.Began);
            yield return CountPresses(3, grab);
            int p3 = p;
            Touch(4, UnityEngine.InputSystem.TouchPhase.Began);
            yield return CountPresses(2, grab);
            int p4 = p;
            Touch(4, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return CountPresses(2, grab);
            int a = p;
            Touch(5, UnityEngine.InputSystem.TouchPhase.Began);
            yield return CountPresses(2, grab);
            int b = p;
            Touch(5, UnityEngine.InputSystem.TouchPhase.Ended);
            Touch(3, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return CountPresses(3, grab);
            // a counts after tap 4's release (0 expected); presses happened in the windows right after Began
            Check("stuck finger + new taps", p3 == 1 && p4 == 1 && a == 0 && b == 1, "first=" + p3 + " second=" + p4 + " afterRelease=" + a + " third=" + b);

            // 4. finger already down while nobody polled (e.g. from tapping RETRY) is not a jump
            Touch(6, UnityEngine.InputSystem.TouchPhase.Began);
            for (int i = 0; i < 4; i++) yield return null;   // nobody reads input
            yield return CountPresses(3, grab);
            Check("finger already down is not a new press", p == 0 && h, "presses=" + p + " held=" + h);
            Touch(6, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return CountPresses(2, grab);

            // 5. the same touch id used again for the next tap (Device Simulator does this) still counts
            Touch(1, UnityEngine.InputSystem.TouchPhase.Began);
            yield return CountPresses(2, grab);
            int r1 = p;
            Touch(1, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return CountPresses(2, grab);
            Touch(1, UnityEngine.InputSystem.TouchPhase.Began);
            yield return CountPresses(2, grab);
            int r2 = p;
            Touch(1, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return CountPresses(2, grab);
            Check("same id reused for every tap", r1 == 1 && r2 == 1, "first=" + r1 + " second=" + r2);

            // 6. a stuck touch (release lost) stops counting as "held" and doesn't block new taps
            Touch(7, UnityEngine.InputSystem.TouchPhase.Began);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return CountPresses(2, grab);
            bool stuckHeld = h;
            Touch(8, UnityEngine.InputSystem.TouchPhase.Began);
            yield return CountPresses(2, grab);
            int afterStuck = p;
            Touch(8, UnityEngine.InputSystem.TouchPhase.Ended);
            Touch(7, UnityEngine.InputSystem.TouchPhase.Ended);
            yield return CountPresses(2, grab);
            Check("stuck touch ignored", !stuckHeld && afterStuck == 1, "stuckHeld=" + stuckHeld + " newTap=" + afterStuck);

            if (added) InputSystem.RemoveDevice(ts);
            Report = passed + "/" + total + "\n" + log;
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
