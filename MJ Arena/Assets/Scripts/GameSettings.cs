using UnityEngine;

namespace MJArena
{
    /// <summary>Player options besides the volumes (those live in AudioManager): vibration and the neon glow. Saved on the device.</summary>
    public static class GameSettings
    {
        const string VibrationKey = "MJArena.Vibration", GlowKey = "MJArena.Glow";

        /// <summary>Buzz the phone when you crash.</summary>
        public static bool Vibration
        {
            get { return PlayerPrefs.GetInt(VibrationKey, 1) == 1; }
            set { PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>The neon bloom; off is lighter for weaker phones.</summary>
        public static bool Glow
        {
            get { return PlayerPrefs.GetInt(GlowKey, 1) == 1; }
            set { PlayerPrefs.SetInt(GlowKey, value ? 1 : 0); PlayerPrefs.Save(); NeonPostFx.SetGlow(value); }
        }

        /// <summary>A short buzz (phones only; respects the setting).</summary>
        public static void Buzz()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (Vibration) Handheld.Vibrate();
#endif
        }

        /// <summary>The in-game settings are open in practice / a bot match: the run waits (online it can't).</summary>
        public static bool Paused { get; set; }
    }
}
