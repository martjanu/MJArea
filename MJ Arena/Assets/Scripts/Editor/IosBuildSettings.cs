#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace MJArena.EditorTools
{
    /// <summary>
    /// iOS builds: fixes the Xcode project Unity writes, so App Store Connect doesn't stop on it.
    /// - ITSAppUsesNonExemptEncryption = false: the game uses only standard HTTPS (no own encryption), so the export
    ///   compliance question is answered once here instead of on every upload.
    /// (Compiled only when the build target is iOS and the iOS module is installed.)
    /// </summary>
    public static class IosBuildSettings
    {
        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
