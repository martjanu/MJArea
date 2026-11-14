using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.Net;
using System.Text;
#endif

namespace MJArena
{
    /// <summary>
    /// Gets a Google ID token for CloudSync.SignInWithGoogle (UGS Authentication's Google provider checks it).
    /// Unity Player Accounts can't do this on WebGL (it needs a local port), so the token comes from Google directly:
    ///   - WebGL (itch.io): Google Identity Services, the official "Sign in with Google" button shown over the game
    ///     (Plugins/WebGL/GoogleSignIn.jslib); the answer comes back through SendMessage to the receiver object.
    ///   - Windows / editor: the browser opens Google's sign-in page, which returns to http://localhost:53682/ where a
    ///     tiny listener picks the token up (OAuth implicit flow, response_type=id_token, no secret needed).
    /// Both use one OAuth client of type "Web application" made in Google Cloud Console; its client ID goes in
    /// ClientId below and in the Unity Dashboard (Authentication -> Google). It isn't a secret.
    /// </summary>
    public static class GoogleSignIn
    {
        /// <summary>The Web-application OAuth client ID from Google Cloud Console ("....apps.googleusercontent.com").
        /// Empty = Google sign-in isn't offered.</summary>
        public const string ClientId = "473325517104-99enqtbupjnagmh7tbqadetqu2u45en3.apps.googleusercontent.com";
        public const int LoopbackPort = 53682;

        public static bool Available
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return PlayGamesSignIn.Available;   // phones: Google Play Games instead of the browser
#elif UNITY_IOS && !UNITY_EDITOR
                return false;   // iPhone: the browser flow can't come back to the app (Sign in with Apple is offered there)
#else
                return ClientId.Length > 0;
#endif
            }
        }

        static TaskCompletionSource<string> pending;

        /// <summary>Asks the player to sign in with Google; the ID token, or an exception ("cancelled", network...).</summary>
        public static Task<string> GetIdTokenAsync()
        {
            if (pending != null) pending.TrySetException(new Exception("cancelled"));
            pending = new TaskCompletionSource<string>();
            Receiver.Ensure();
#if UNITY_WEBGL && !UNITY_EDITOR
            MJGoogleSignIn(ClientId, Receiver.ObjectName);
#else
            StartLoopback();
#endif
            return pending.Task;
        }

        /// <summary>The player's first name (or e-mail) from the token, for "LOGGED IN AS GOOGLE: ...".</summary>
        public static string NameFromToken(string idToken)
        {
            try
            {
                string[] parts = idToken.Split('.');
                string b64 = parts[1].Replace('-', '+').Replace('_', '/');
                while (b64.Length % 4 != 0) b64 += "=";
                var claims = JsonUtility.FromJson<Claims>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(b64)));
                if (!string.IsNullOrEmpty(claims.given_name)) return claims.given_name;
                if (!string.IsNullOrEmpty(claims.name)) return claims.name;
                return claims.email ?? "";
            }
            catch (Exception) { return ""; }
        }

        [Serializable]
        class Claims { public string name, given_name, email; }

        static void Finish(string token, string error)
        {
            var p = pending;
            pending = null;
            if (p == null) return;
            if (!string.IsNullOrEmpty(token)) p.TrySetResult(token);
            else p.TrySetException(new Exception(string.IsNullOrEmpty(error) ? "cancelled" : error));
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void MJGoogleSignIn(string clientId, string receiver);
#else
        // ---------- Windows / editor: browser + localhost listener ----------

        static HttpListener listener;
        static string expectedState;
        static readonly Queue<KeyValuePair<string, string>> results = new Queue<KeyValuePair<string, string>>();

        const string Page = "<!doctype html><html><head><meta charset='utf-8'><title>MJ Arena</title></head>"
            + "<body style='background:#0A0A14;color:#E8E8F5;font-family:sans-serif;text-align:center;padding-top:80px'>"
            + "<h2 id='t'>Signing in...</h2><script>"
            + "var h=location.hash.substring(1);"
            + "fetch('/token?'+h).then(function(){document.getElementById('t').innerText="
            + "h.indexOf('id_token=')>=0?'Signed in. You can close this tab and go back to MJ Arena.':'Sign-in cancelled. You can close this tab.';});"
            + "</script></body></html>";

        static void StartLoopback()
        {
            StopLoopback();
            try
            {
                listener = new HttpListener();
                listener.Prefixes.Add("http://localhost:" + LoopbackPort + "/");
                listener.Start();
            }
            catch (Exception e) { Finish(null, "listener: " + e.Message); return; }
            expectedState = Guid.NewGuid().ToString("N");
            string redirect = Uri.EscapeDataString("http://localhost:" + LoopbackPort + "/");
            string url = "https://accounts.google.com/o/oauth2/v2/auth?response_type=id_token"
                + "&client_id=" + Uri.EscapeDataString(ClientId)
                + "&redirect_uri=" + redirect
                + "&scope=" + Uri.EscapeDataString("openid email profile")
                + "&nonce=" + Guid.NewGuid().ToString("N")
                + "&state=" + expectedState
                + "&prompt=select_account";
            Listen(listener);
            Application.OpenURL(url);
            Receiver.TimeoutAt = Time.unscaledTime + 180f;
        }

        static async void Listen(HttpListener l)
        {
            while (l.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await l.GetContextAsync(); }
                catch (Exception) { return; }   // stopped
                string path = ctx.Request.Url.AbsolutePath;
                string reply = Page;
                if (path == "/token")
                {
                    var q = ctx.Request.QueryString;
                    string token = q["id_token"], state = q["state"], error = q["error"];
                    lock (results)
                        results.Enqueue(new KeyValuePair<string, string>(
                            state == expectedState ? token : null, token == null ? (error ?? "cancelled") : (state == expectedState ? null : "bad state")));
                    reply = "ok";
                }
                byte[] bytes = Encoding.UTF8.GetBytes(reply);
                ctx.Response.ContentType = path == "/token" ? "text/plain" : "text/html; charset=utf-8";
                ctx.Response.ContentLength64 = bytes.Length;
                try { ctx.Response.OutputStream.Write(bytes, 0, bytes.Length); ctx.Response.Close(); } catch (Exception) { }
            }
        }

        static void StopLoopback()
        {
            if (listener == null) return;
            try { listener.Stop(); listener.Close(); } catch (Exception) { }
            listener = null;
        }

        /// <summary>Main thread: hands a token from the listener to the waiting task.</summary>
        internal static void Poll()
        {
            if (listener == null) return;
            KeyValuePair<string, string> r;
            lock (results)
            {
                if (results.Count == 0)
                {
                    if (Time.unscaledTime > Receiver.TimeoutAt) { StopLoopback(); Finish(null, "timeout"); }
                    return;
                }
                r = results.Dequeue();
            }
            StopLoopback();
            Finish(r.Key, r.Value);
        }
#endif

        /// <summary>The scene object the WebGL plugin answers to (SendMessage), and the loopback's main-thread pump.</summary>
        class Receiver : MonoBehaviour
        {
            public const string ObjectName = "MJGoogleSignIn";
            public static float TimeoutAt;
            static Receiver instance;

            public static void Ensure()
            {
                if (instance != null) return;
                var go = new GameObject(ObjectName);
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Receiver>();
            }

            // called by GoogleSignIn.jslib
            void OnGoogleToken(string token) { Finish(token, null); }
            void OnGoogleError(string error) { Finish(null, error); }

#if !UNITY_WEBGL || UNITY_EDITOR
            void Update() { Poll(); }
            void OnDestroy() { StopLoopback(); }
#endif
        }
    }
}
