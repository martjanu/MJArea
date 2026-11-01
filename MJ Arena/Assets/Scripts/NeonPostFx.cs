using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MJArena
{
    /// <summary>Post-processing for the neon look.</summary>
    public static class NeonPostFx
    {
        static Volume glowVolume;

        /// <summary>Switches the glow on / off (GameSettings.Glow).</summary>
        public static void SetGlow(bool on)
        {
            if (glowVolume != null) glowVolume.enabled = on;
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
            glowVolume = volume;
            volume.enabled = GameSettings.Glow;
        }
    }
}
