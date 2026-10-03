using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MJArena
{
    /// <summary>Single-player prototype loop: tap to start, run, crash, tap to restart.</summary>
    public class GameManager : MonoBehaviour
    {
        public RunnerController runner;
        public LevelGenerator level;

        [Header("Neon glow (bloom)")]
        public bool enableBloom = true;
        public float bloomIntensity = 1.6f;
        public float bloomThreshold = 0.9f;

        [Header("Flow")]
        [Tooltip("Seconds after a crash before a tap restarts.")]
        public float restartDelay = 0.8f;

        enum State { Ready, Running, Dead }
        State state = State.Ready;
        float deadTime;
        float lastDistance;
        float best;
        bool newBest;

        static readonly Color Cyan = new Color(0.13f, 0.9f, 1f);
        static readonly Color Magenta = new Color(1f, 0.24f, 0.66f);
        static readonly Color Muted = new Color(0.6f, 0.6f, 0.72f);

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            best = PlayerPrefs.GetFloat("MJArena.BestDistance", 0f);
            if (enableBloom) SetupBloom(bloomIntensity, bloomThreshold);
        }

        void Start()
        {
            if (runner != null) runner.Died += OnDied;
        }

        void OnDestroy()
        {
            if (runner != null) runner.Died -= OnDied;
        }

        void Update()
        {
            bool tap = GameInput.PressedThisFrame();
            if (state == State.Ready && tap)
            {
                state = State.Running;
                runner.StartRunning();
            }
            else if (state == State.Dead && tap && Time.time - deadTime > restartDelay)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        void OnDied(string reason)
        {
            state = State.Dead;
            deadTime = Time.time;
            lastDistance = Mathf.Max(0f, runner.Distance);
            newBest = lastDistance > best;
            if (newBest)
            {
                best = lastDistance;
                PlayerPrefs.SetFloat("MJArena.BestDistance", best);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Turns on the neon glow (bloom post-processing) for the main camera.</summary>
        public static void SetupBloom(float bloomIntensity, float bloomThreshold)
        {
            var cam = Camera.main;
            if (cam != null)
            {
                cam.allowHDR = true;
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = true;
            }
            var go = new GameObject("NeonGlowVolume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(bloomIntensity);
            bloom.threshold.Override(bloomThreshold);
            bloom.scatter.Override(0.7f);
            volume.profile = profile;
        }

        // ---------- prototype HUD ----------

        void OnGUI()
        {
            float unit = Screen.height / 20f;
            var big = Style(Mathf.RoundToInt(unit * 1.6f), Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            var mid = Style(Mathf.RoundToInt(unit * 0.8f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var small = Style(Mathf.RoundToInt(unit * 0.55f), Muted, TextAnchor.MiddleCenter, FontStyle.Normal);
            float w = Screen.width, h = Screen.height;
            // safe-area insets (GUI y grows downward)
            Rect sa = Screen.safeArea;
            float insetL = sa.xMin, insetR = w - sa.xMax, insetT = h - sa.yMax, insetB = sa.yMin;

            if (state == State.Ready)
            {
                GUI.Label(new Rect(0, h * 0.30f, w, unit * 2f), "TAP TO START", big);
                GUI.Label(new Rect(0, h * 0.30f + unit * 2f, w, unit), "Tap = jump  ·  hold = jump higher", small);
            }

            if (state != State.Ready)
            {
                float dist = state == State.Dead ? lastDistance : Mathf.Max(0f, runner.Distance);
                var left = Style(Mathf.RoundToInt(unit), Color.white, TextAnchor.UpperLeft, FontStyle.Bold);
                GUI.Label(new Rect(insetL + unit * 0.8f, insetT + unit * 0.5f, w * 0.5f, unit * 1.5f), Mathf.FloorToInt(dist) + " m", left);
            }

            var right = Style(Mathf.RoundToInt(unit * 0.6f), Muted, TextAnchor.UpperRight, FontStyle.Normal);
            GUI.Label(new Rect(w * 0.5f, insetT + unit * 0.6f, w * 0.5f - unit * 0.8f - insetR, unit), "BEST " + Mathf.FloorToInt(best) + " m", right);

            if (state == State.Dead)
            {
                big.normal.textColor = Magenta;
                GUI.Label(new Rect(0, h * 0.26f, w, unit * 2f), "CRASHED", big);
                GUI.Label(new Rect(0, h * 0.26f + unit * 2f, w, unit * 1.2f), Mathf.FloorToInt(lastDistance) + " m" + (newBest ? "  ·  NEW BEST!" : ""), mid);
                if (Time.time - deadTime > restartDelay)
                    GUI.Label(new Rect(0, h * 0.26f + unit * 3.4f, w, unit), "Tap to restart", small);
            }

            if (level != null)
            {
                var seedStyle = Style(Mathf.RoundToInt(unit * 0.4f), Muted, TextAnchor.LowerLeft, FontStyle.Normal);
                GUI.Label(new Rect(insetL + unit * 0.8f, h - insetB - unit * 1.2f, w * 0.5f, unit), "seed " + level.CurrentSeed, seedStyle);
            }
        }

        static GUIStyle Style(int size, Color color, TextAnchor anchor, FontStyle fontStyle)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = fontStyle };
            s.normal.textColor = color;
            return s;
        }
    }
}
