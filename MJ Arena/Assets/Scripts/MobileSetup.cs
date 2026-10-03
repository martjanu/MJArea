using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Phone-wide settings applied before the first scene loads:
    /// landscape only (UI is built for 844x390), auto-rotate between the two landscape sides.
    /// </summary>
    public static class MobileSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (!Application.isMobilePlatform) return;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
