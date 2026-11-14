using System;
using System.Threading.Tasks;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Sign in with Apple on iPhone / iPad (App Store rule: a game that offers Google sign-in must offer Sign in with
    /// Apple too). Gets an Apple identity token for Unity Authentication (CloudSync.SignInWithApple).
    ///
    /// Switched off until the iOS version is made: needs the "Sign in with Apple Unity Plugin"
    /// (package com.lupidan.apple-signin-unity, github.com/lupidan/apple-signin-unity) and the scripting define
    /// symbol MJ_APPLE_SIGNIN for iOS (Player Settings), the "Sign in with Apple" capability in Xcode (the plugin's
    /// post-process adds it), and the Apple identity provider in the Unity Dashboard (Player Authentication) with the
    /// app's bundle id. Without them Available is false and no Apple button is shown.
    /// </summary>
    public static class AppleSignIn
    {
        public struct Result
        {
            public string idToken;
            public string firstName;   // only on the very first sign-in (Apple gives the name once)
        }

        public static bool Available
        {
            get
            {
#if UNITY_IOS && MJ_APPLE_SIGNIN && !UNITY_EDITOR
                return AppleAuth.AppleAuthManager.IsCurrentPlatformSupported;
#else
                return false;
#endif
            }
        }

        /// <summary>Shows Apple's sign-in sheet; the identity token (+ first name the first time), or throws
        /// ("cancelled", "unavailable", Apple's error).</summary>
        public static Task<Result> SignInAsync()
        {
            var tcs = new TaskCompletionSource<Result>();
#if UNITY_IOS && MJ_APPLE_SIGNIN && !UNITY_EDITOR
            var manager = Pump.Manager;
            var args = new AppleAuth.AppleAuthLoginArgs(AppleAuth.Enums.LoginOptions.IncludeFullName);
            manager.LoginWithAppleId(args,
                credential =>
                {
                    var c = credential as AppleAuth.Interfaces.IAppleIDCredential;
                    if (c == null || c.IdentityToken == null) { tcs.TrySetException(new Exception("no token")); return; }
                    var r = new Result { idToken = System.Text.Encoding.UTF8.GetString(c.IdentityToken), firstName = "" };
                    if (c.FullName != null && !string.IsNullOrEmpty(c.FullName.GivenName)) r.firstName = c.FullName.GivenName;
                    tcs.TrySetResult(r);
                },
                error =>
                {
                    var code = AppleAuth.Extensions.AppleErrorExtensions.GetAuthorizationErrorCode(error);
                    tcs.TrySetException(new Exception(code == AppleAuth.Enums.AuthorizationErrorCode.Canceled ? "cancelled" : code.ToString()));
                });
#else
            tcs.SetException(new Exception("unavailable"));
#endif
            return tcs.Task;
        }

#if UNITY_IOS && MJ_APPLE_SIGNIN && !UNITY_EDITOR
        /// <summary>The plugin's manager wants Update() every frame to deliver its callbacks.</summary>
        class Pump : MonoBehaviour
        {
            static AppleAuth.AppleAuthManager manager;
            public static AppleAuth.AppleAuthManager Manager
            {
                get
                {
                    if (manager == null)
                    {
                        manager = new AppleAuth.AppleAuthManager(new AppleAuth.Native.PayloadDeserializer());
                        var go = new GameObject("AppleSignIn");
                        DontDestroyOnLoad(go);
                        go.AddComponent<Pump>();
                    }
                    return manager;
                }
            }
            void Update() { if (manager != null) manager.Update(); }
        }
#endif
    }
}
