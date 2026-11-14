using System;
using System.Threading.Tasks;

namespace MJArena
{
    /// <summary>
    /// Google sign-in on Android phones: Google Play Games Services (one tap, no browser). The browser flow in
    /// GoogleSignIn (localhost redirect) only works on Windows / WebGL.
    ///
    /// Needs the Google Play Games plugin for Unity (v11+, github.com/playgameservices/play-games-plugin-for-unity),
    /// set up with the game's resources from the Play Console (Window > Google Play Games > Setup > Android setup), and
    /// the scripting define symbol MJ_GPGS for Android (Player Settings). Without them this reports "not available" and
    /// the Google button is hidden on Android. Unity Authentication then needs the Google Play Games identity provider
    /// (Dashboard > Player Authentication > Identity providers) with the web client id + secret from the Play Console.
    /// </summary>
    public static class PlayGamesSignIn
    {
        public static bool Available
        {
            get
            {
#if UNITY_ANDROID && MJ_GPGS && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Signs in to Play Games and returns a server auth code for Unity Authentication
        /// (SignInWithGooglePlayGamesAsync), or throws ("cancelled", "unavailable", a status).</summary>
        public static Task<string> GetAuthCodeAsync()
        {
#if UNITY_ANDROID && MJ_GPGS && !UNITY_EDITOR
            var tcs = new TaskCompletionSource<string>();
            GooglePlayGames.PlayGamesPlatform.Activate();
            GooglePlayGames.PlayGamesPlatform.Instance.ManuallyAuthenticate(status =>
            {
                if (status == GooglePlayGames.BasicApi.SignInStatus.Success)
                    GooglePlayGames.PlayGamesPlatform.Instance.RequestServerSideAccess(true, code =>
                    {
                        if (string.IsNullOrEmpty(code)) tcs.TrySetException(new Exception("no code"));
                        else tcs.TrySetResult(code);
                    });
                else tcs.TrySetException(new Exception(status == GooglePlayGames.BasicApi.SignInStatus.Canceled ? "cancelled" : status.ToString()));
            });
            return tcs.Task;
#else
            var tcs = new TaskCompletionSource<string>();
            tcs.SetException(new Exception("unavailable"));
            return tcs.Task;
#endif
        }
    }
}
