using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Optional account + cloud save (BACKLOG item 1; the game ships on itch.io only, so no store accounts).
    ///
    /// Guests never touch the network here: everything lives in PlayerPrefs (the browser's storage on WebGL).
    /// Logging in uses Unity Gaming Services Authentication with a username + password and keeps one Cloud Save
    /// key, "save", holding a JSON copy of the progress (SaveData: nickname, outfit/effect styles, unlocked secret
    /// sets, practice bests, the PlayerStats blob with XP). The device's PlayerPrefs stay the working copy:
    /// every few seconds the progress is compared with the last copy; a change stamps the local save time and,
    /// while logged in, is uploaded a little later. Between devices the newest save wins.
    ///
    /// UGS needs the editor linked to a Unity Dashboard project (Project Settings -> Services); without it
    /// Initialize fails and the account buttons say accounts are unavailable - the game itself is unaffected.
    /// </summary>
    public class CloudSync : MonoBehaviour
    {
        public enum State { Starting, Unavailable, Guest, Busy, LoggedIn }

        public static CloudSync Instance { get; private set; }
        public static State Status { get; private set; }
        /// <summary>Who is logged in ("" for a guest).</summary>
        public static string Username { get { return PlayerPrefs.GetString(AccountKey, ""); } }
        /// <summary>The last thing worth telling the player ("Wrong username or password."), or "".</summary>
        public static string Message { get; private set; }
        public static bool LoggedIn { get { return Status == State.LoggedIn; } }
        /// <summary>Raised on the main thread whenever Status or Message change (the Settings screen redraws).</summary>
        public static event Action Changed;
        /// <summary>A save was loaded or uploaded (leaderboard submits, menus refresh).</summary>
        public static event Action Synced;

        /// <summary>The UI's question when logging in on a device whose guest progress is bigger than the account's:
        /// call the answer with true = keep this device's progress, false = load the account's.
        /// Without a handler the account wins.</summary>
        public static Action<Action<bool>> AskWhichToKeep;

        const string AccountKey = "MJArena.Account";      // username while logged in
        const string SaveTimeKey = "MJArena.SaveTime";    // unix ms of the last local change
        const string CloudKey = "save";
        const float CheckEvery = 3f, UploadAfter = 15f;

        // the PlayerPrefs keys of the synced progress (owned by their classes; listed here so the save is one place)
        const string NickKey = "MJArena.Nick", DarkMageKey = "MJArena.DarkMage", SpartanKey = "MJArena.Spartan",
            PracticeBestKey = "MJArena.PracticeBest", PracticeSprintBestKey = "MJArena.PracticeSprintBest", PracticeFullTimeKey = "MJArena.PracticeFullBestTime", PracticeMarathonKey = "MJArena.PracticeMarathonBest";

        /// <summary>Everything that follows the player between devices. Adding a field is safe; renaming loses it.</summary>
        [Serializable]
        public class SaveData
        {
            public int version = 1;
            public long savedAt;
            public string nick = "";
            public string look = "0", look2 = "0";
            public int darkMage, spartan;
            public float practiceBest, practiceSprintBest;
            /// <summary>Practice's best full-track time (seconds, 0 = none; BACKLOG 16).</summary>
            public float practiceFullTime;
            public float practiceMarathonTime;   // MARATHON 10 KM practice best (seconds, 0 = none)
            public PlayerStats stats;
            /// <summary>Coins, owned styles, chests and achievements (BACKLOG 3 / 14).</summary>
            public Wallet wallet;
        }

        string lastPrint;
        float nextCheck, uploadAt = -1f;
        bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("CloudSync");
            DontDestroyOnLoad(go);
            go.AddComponent<CloudSync>();
        }

        void Awake()
        {
            Instance = this;
            Message = "";
            Status = State.Starting;
            lastPrint = Fingerprint(Snapshot());
            Start2();
        }

        async void Start2()
        {
            try
            {
                await UnityServices.InitializeAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("CloudSync: Unity Gaming Services unavailable (" + e.Message + ")");
                SetStatus(State.Unavailable, "");
                return;
            }
            // logged in last time: the cached session signs straight back in, then the newest save wins
            if (Username.Length > 0 && AuthenticationService.Instance.SessionTokenExists)
            {
                try
                {
                    SetStatus(State.Busy, "");
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();   // restores the cached player
                    SetStatus(State.LoggedIn, "");
                    await PullNewest();
                }
                catch (Exception e)
                {
                    // offline at start: keep playing on the device's copy, still logged in as far as the player knows
                    Debug.LogWarning("CloudSync: couldn't restore the session (" + e.Message + ")");
                    SetStatus(AuthenticationService.Instance.IsSignedIn ? State.LoggedIn : State.Guest,
                        AuthenticationService.Instance.IsSignedIn ? "" : "Couldn't reach the server - playing on this device's save.");
                }
            }
            else
            {
                if (Username.Length > 0) PlayerPrefs.DeleteKey(AccountKey);   // the session is gone (cleared storage)
                SetStatus(State.Guest, "");
            }
        }

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckEvery;
            string print = Fingerprint(Snapshot());
            if (print != lastPrint)
            {
                lastPrint = print;
                PlayerPrefs.SetString(SaveTimeKey, NowMs().ToString());
                PlayerPrefs.Save();
                if (uploadAt < 0f) uploadAt = Time.unscaledTime + UploadAfter;
            }
            if (uploadAt >= 0f && Time.unscaledTime >= uploadAt && LoggedIn && !busy) Upload();
        }

        // a closing tab / app going to the background: send what's waiting right away
        void OnApplicationPause(bool paused) { if (paused) FlushSoon(); }
        void OnApplicationFocus(bool focus) { if (!focus) FlushSoon(); }

        void FlushSoon()
        {
            nextCheck = 0f;
            Update();
            if (uploadAt >= 0f && LoggedIn && !busy) Upload();
        }

        // ---------- account actions (Settings screen) ----------

        /// <summary>Why a username can't be used, or null. UGS rules: 3-20 characters, letters, digits and . - @ _</summary>
        public static string CheckUsername(string u)
        {
            u = u ?? "";
            if (u.Length < 3 || u.Length > 20) return "Username: 3-20 characters.";
            foreach (char c in u)
                if (!(char.IsLetterOrDigit(c) && c < 128) && c != '.' && c != '-' && c != '@' && c != '_')
                    return "Username: letters, digits and . - @ _ only.";
            return null;
        }

        /// <summary>UGS rules: 8-30 characters with an upper-case letter, a lower-case letter, a digit and a symbol.</summary>
        public static string CheckPassword(string p)
        {
            p = p ?? "";
            bool up = false, low = false, digit = false, symbol = false;
            foreach (char c in p)
            {
                if (char.IsUpper(c)) up = true;
                else if (char.IsLower(c)) low = true;
                else if (char.IsDigit(c)) digit = true;
                else symbol = true;
            }
            if (p.Length < 8 || p.Length > 30 || !up || !low || !digit || !symbol)
                return "Password: 8-30 characters with A-Z, a-z, 0-9 and a symbol.";
            return null;
        }

        /// <summary>A new account: this device's (guest) progress goes up into it, nothing is lost.</summary>
        public async void SignUp(string username, string password)
        {
            username = (username ?? "").Trim();
            string bad = CheckUsername(username) ?? CheckPassword(password);
            if (bad != null) { SetStatus(Status, bad); return; }
            if (!CanAct()) return;
            busy = true;
            SetStatus(State.Busy, "Creating your account...");
            try
            {
                var auth = AuthenticationService.Instance;
                // signed in anonymously (the leaderboard can do that for guests): give that player the login,
                // otherwise make a fresh one
                if (auth.IsSignedIn) await auth.AddUsernamePasswordAsync(username, password);
                else await auth.SignUpWithUsernamePasswordAsync(username, password);
                PlayerPrefs.SetString(AccountKey, username);
                PlayerPrefs.Save();
                SetStatus(State.LoggedIn, "Account created. Your progress is saved online.");
                busy = false;
                await UploadNow();
            }
            catch (Exception e)
            {
                busy = false;
                SetStatus(State.Guest, Friendly(e, true));
            }
        }

        /// <summary>An existing account: its save wins, unless this device has more guest progress - then ask.</summary>
        public async void LogIn(string username, string password)
        {
            username = (username ?? "").Trim();
            if (username.Length == 0 || string.IsNullOrEmpty(password)) { SetStatus(Status, "Type your username and password."); return; }
            if (!CanAct()) return;
            busy = true;
            SetStatus(State.Busy, "Logging in...");
            try
            {
                var auth = AuthenticationService.Instance;
                if (auth.IsSignedIn) auth.SignOut(true);
                await auth.SignInWithUsernamePasswordAsync(username, password);
                await AfterSignIn(username);
            }
            catch (Exception e)
            {
                busy = false;
                SetStatus(AuthenticationService.Instance.IsSignedIn ? State.LoggedIn : State.Guest, Friendly(e, false));
            }
        }

        /// <summary>Sign in with Google (GoogleSignIn: the official button on WebGL, the browser on Windows).
        /// A new Google player gets this device's progress; an existing one is handled like LogIn.</summary>
        /// <summary>iPhone / iPad: Sign in with Apple (AppleSignIn) into Unity Authentication.</summary>
        public async void SignInWithApple()
        {
            if (!AppleSignIn.Available) { SetStatus(Status, "Sign in with Apple isn't set up."); return; }
            if (!CanAct()) return;
            busy = true;
            SetStatus(State.Busy, "Waiting for Apple...");
            AppleSignIn.Result r;
            try { r = await AppleSignIn.SignInAsync(); }
            catch (Exception e)
            {
                busy = false;
                bool cancelled = e.Message == "cancelled";
                if (!cancelled) Debug.LogWarning("CloudSync: Apple sign-in failed (" + e.Message + ")");
                SetStatus(State.Guest, cancelled ? "" : "Sign in with Apple didn't work. Try again.");
                return;
            }
            try
            {
                SetStatus(State.Busy, "Logging in...");
                var auth = AuthenticationService.Instance;
                if (auth.IsSignedIn) auth.SignOut(true);
                await auth.SignInWithAppleAsync(r.idToken);
                await AfterSignIn(r.firstName.Length > 0 ? "Apple: " + r.firstName : "Apple");
            }
            catch (Exception e)
            {
                busy = false;
                SetStatus(AuthenticationService.Instance.IsSignedIn ? State.LoggedIn : State.Guest, Friendly(e, false, true));
            }
        }

        /// <summary>Android: Google Play Games (PlayGamesSignIn) into Unity Authentication.</summary>
        async Task SignInWithPlayGames()
        {
            busy = true;
            SetStatus(State.Busy, "Waiting for Google Play Games...");
            string code;
            try { code = await PlayGamesSignIn.GetAuthCodeAsync(); }
            catch (Exception e)
            {
                busy = false;
                bool cancelled = e.Message == "cancelled";
                if (!cancelled) Debug.LogWarning("CloudSync: Play Games sign-in failed (" + e.Message + ")");
                SetStatus(State.Guest, cancelled ? "" : "Google sign-in didn't work. Try again.");
                return;
            }
            try
            {
                SetStatus(State.Busy, "Logging in...");
                var auth = AuthenticationService.Instance;
                if (auth.IsSignedIn) auth.SignOut(true);
                await auth.SignInWithGooglePlayGamesAsync(code);
                await AfterSignIn("Google");
            }
            catch (Exception e)
            {
                busy = false;
                SetStatus(AuthenticationService.Instance.IsSignedIn ? State.LoggedIn : State.Guest, Friendly(e, false, true));
            }
        }

        public async void SignInWithGoogle()
        {
            if (!GoogleSignIn.Available) { SetStatus(Status, "Google sign-in isn't set up."); return; }
            if (!CanAct()) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            await SignInWithPlayGames();
            return;
#endif
            busy = true;
            SetStatus(State.Busy, "Waiting for Google...");
            string token;
            try { token = await GoogleSignIn.GetIdTokenAsync(); }
            catch (Exception e)
            {
                busy = false;
                bool cancelled = e.Message == "cancelled";
                if (!cancelled) Debug.LogWarning("CloudSync: Google sign-in failed (" + e.Message + ")");
                SetStatus(State.Guest, cancelled ? "" : e.Message == "timeout" ? "Google sign-in timed out." : "Google sign-in didn't work. Try again.");
                return;
            }
            try
            {
                SetStatus(State.Busy, "Logging in...");
                var auth = AuthenticationService.Instance;
                if (auth.IsSignedIn) auth.SignOut(true);
                await auth.SignInWithGoogleAsync(token);
                string name = GoogleSignIn.NameFromToken(token);
                await AfterSignIn(name.Length > 0 ? "Google: " + name : "Google");
            }
            catch (Exception e)
            {
                busy = false;
                SetStatus(AuthenticationService.Instance.IsSignedIn ? State.LoggedIn : State.Guest, Friendly(e, false, true));
            }
        }

        /// <summary>Signed in to an account: no cloud save yet = this device's progress goes up (a new account);
        /// otherwise the account's save wins, unless this device has more progress - then the player chooses.</summary>
        async Task AfterSignIn(string account)
        {
            PlayerPrefs.SetString(AccountKey, account);
            PlayerPrefs.Save();
            SetStatus(State.LoggedIn, "");
            var cloud = await Download();
            busy = false;
            if (cloud == null) { await UploadNow(); SetStatus(State.LoggedIn, "Logged in. Your progress is saved online."); return; }
            var local = Snapshot();
            if (Fingerprint(local) != Fingerprint(cloud) && Bigger(local, cloud) && AskWhichToKeep != null)
            {
                AskWhichToKeep(keepDevice =>
                {
                    if (keepDevice) { PlayerPrefs.SetString(SaveTimeKey, NowMs().ToString()); Upload(); }
                    else Apply(cloud);
                    SetStatus(State.LoggedIn, keepDevice ? "Kept this device's progress." : "Loaded your account's progress.");
                });
                return;
            }
            Apply(cloud);
            SetStatus(State.LoggedIn, "Logged in. Loaded your account's progress.");
        }

        /// <summary>Back to guest. The progress stays on this device (it was the account's too).</summary>
        public void LogOut()
        {
            if (busy || Status == State.Unavailable) return;
            if (LoggedIn && uploadAt >= 0f) Upload();   // last changes first (fire and forget)
            try { AuthenticationService.Instance.SignOut(true); } catch (Exception) { }
            PlayerPrefs.DeleteKey(AccountKey);
            PlayerPrefs.Save();
            SetStatus(State.Guest, "Logged out. Progress from now on stays on this device.");
        }

        /// <summary>
        /// Deletes the account for good (Google Play requires that players can do this in the game): its online save
        /// and chat history, then the account itself (Unity Authentication; the player's data in the other Unity
        /// services goes with it). This device keeps playing as a guest with what it has.
        /// </summary>
        public async void DeleteAccount()
        {
            if (busy || !LoggedIn) return;
            busy = true;
            SetStatus(State.Busy, "Deleting your account...");
            try
            {
                var opts = new Unity.Services.CloudSave.Models.Data.Player.DeleteOptions();
                foreach (var key in new[] { CloudKey, "chat" })
                {
                    try { await CloudSaveService.Instance.Data.Player.DeleteAsync(key, opts); }
                    catch (Exception e) { Debug.LogWarning("CloudSync: couldn't delete " + key + " (" + e.Message + ")"); }
                }
                await AuthenticationService.Instance.DeleteAccountAsync();
                try { AuthenticationService.Instance.SignOut(true); } catch (Exception) { }
                PlayerPrefs.DeleteKey(AccountKey);
                PlayerPrefs.Save();
                uploadAt = -1f;
                busy = false;
                SetStatus(State.Guest, "Account deleted. Progress from now on stays on this device.");
            }
            catch (Exception e)
            {
                busy = false;
                Debug.LogWarning("CloudSync: delete account failed (" + e.Message + ")");
                SetStatus(State.LoggedIn, "Couldn't delete the account right now - try again later.");
            }
        }

        bool CanAct()
        {
            if (Status == State.Unavailable) { SetStatus(Status, "Accounts are unavailable right now."); return false; }
            if (busy || Status == State.Starting) { SetStatus(Status, "One moment..."); return false; }
            return true;
        }

        // ---------- the save ----------

        /// <summary>This device's progress as one object (what is uploaded).</summary>
        public static SaveData Snapshot()
        {
            var d = new SaveData();
            long t;
            d.savedAt = long.TryParse(PlayerPrefs.GetString(SaveTimeKey, "0"), out t) ? t : 0;
            d.nick = PlayerPrefs.GetString(NickKey, "");
            var look = Cosmetics.Mine;
            d.look = look.code.ToString();
            d.look2 = look.code2.ToString();
            d.darkMage = PlayerPrefs.GetInt(DarkMageKey, 0);
            d.spartan = PlayerPrefs.GetInt(SpartanKey, 0);
            d.practiceBest = PlayerPrefs.GetFloat(PracticeBestKey, 0f);
            d.practiceSprintBest = PlayerPrefs.GetFloat(PracticeSprintBestKey, 0f);
            d.practiceFullTime = PlayerPrefs.GetFloat(PracticeFullTimeKey, 0f);
            d.practiceMarathonTime = PlayerPrefs.GetFloat(PracticeMarathonKey, 0f);
            d.stats = PlayerStats.Mine;
            d.wallet = Economy.Mine;
            return d;
        }

        /// <summary>The save without its time stamp: equal prints = nothing changed.</summary>
        static string Fingerprint(SaveData d)
        {
            long t = d.savedAt;
            d.savedAt = 0;
            string s = JsonUtility.ToJson(d);
            d.savedAt = t;
            return s;
        }

        /// <summary>Has `a` more progress than `b`? (XP first, then runs played.)</summary>
        static bool Bigger(SaveData a, SaveData b)
        {
            var sa = a.stats ?? new PlayerStats();
            var sb = b.stats ?? new PlayerStats();
            if (sa.xpQuarters != sb.xpQuarters) return sa.xpQuarters > sb.xpQuarters;
            return sa.runs > sb.runs;
        }

        /// <summary>Makes a downloaded save this device's progress.</summary>
        void Apply(SaveData d)
        {
            if (d.darkMage == 1) PlayerPrefs.SetInt(DarkMageKey, 1);   // unlocked sets are never locked again
            if (d.spartan == 1) PlayerPrefs.SetInt(SpartanKey, 1);
            long code, code2;
            if (long.TryParse(d.look, out code) && long.TryParse(d.look2, out code2))
            {
                var look = new Look(code, code2);
                for (int i = 0; i < Cosmetics.Slots; i++) Cosmetics.SetMine((CosmeticSlot)i, look[(CosmeticSlot)i]);
            }
            PlayerPrefs.SetFloat(PracticeBestKey, d.practiceBest);
            PlayerPrefs.SetFloat(PracticeSprintBestKey, d.practiceSprintBest);
            PlayerPrefs.SetFloat(PracticeFullTimeKey, d.practiceFullTime);
            PlayerPrefs.SetFloat(PracticeMarathonKey, d.practiceMarathonTime);
            if (d.stats != null) PlayerStats.Replace(d.stats);
            if (d.wallet != null) Economy.Replace(d.wallet);
            if (!string.IsNullOrEmpty(d.nick)) Net.MultiplayerGame.SaveNick(d.nick);
            PlayerPrefs.SetString(SaveTimeKey, d.savedAt.ToString());
            PlayerPrefs.Save();
            lastPrint = Fingerprint(Snapshot());   // applying isn't a new local change
            uploadAt = -1f;
            if (Synced != null) Synced();
        }

        /// <summary>Logged in at start: whichever copy is newer wins.</summary>
        async Task PullNewest()
        {
            busy = true;
            SaveData cloud;
            try { cloud = await Download(); }
            finally { busy = false; }
            var local = Snapshot();
            if (cloud != null && cloud.savedAt > local.savedAt) Apply(cloud);
            else if (cloud == null || Fingerprint(cloud) != Fingerprint(local)) await UploadNow();
        }

        static async Task<SaveData> Download()
        {
            var items = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { CloudKey });
            Unity.Services.CloudSave.Models.Item item;
            if (items == null || !items.TryGetValue(CloudKey, out item) || item == null) return null;
            try { return JsonUtility.FromJson<SaveData>(item.Value.GetAsString()); }
            catch (Exception e) { Debug.LogWarning("CloudSync: unreadable cloud save (" + e.Message + ")"); return null; }
        }

        async void Upload()
        {
            try { await UploadNow(); }
            catch (Exception e) { Debug.LogWarning("CloudSync: upload failed (" + e.Message + ")"); }
        }

        async Task UploadNow()
        {
            if (!LoggedIn || busy) return;
            busy = true;
            uploadAt = -1f;
            try
            {
                var d = Snapshot();
                if (d.savedAt <= 0) { d.savedAt = NowMs(); PlayerPrefs.SetString(SaveTimeKey, d.savedAt.ToString()); }
                await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { CloudKey, JsonUtility.ToJson(d) } });
            }
            catch (Exception)
            {
                uploadAt = Time.unscaledTime + UploadAfter * 2f;   // try again later (offline)
                throw;
            }
            finally { busy = false; }
            if (Synced != null) Synced();
        }

        // ---------- helpers ----------

        static long NowMs() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }

        static void SetStatus(State s, string message)
        {
            Status = s;
            Message = message ?? "";
            if (Changed != null) Changed();
        }

        /// <summary>A short, plain sentence for a failed sign up / log in.</summary>
        static string Friendly(Exception e, bool signUp, bool google = false)
        {
            if (google)
            {
                Debug.LogWarning("CloudSync: Google log in failed (" + e.Message + ")");
                var g = e as RequestFailedException;
                if (g != null && (g.ErrorCode == CommonErrorCodes.TransportError || g.ErrorCode == CommonErrorCodes.Timeout))
                    return "No connection to the server. Try again.";
                return "Google sign-in didn't work. Try again.";
            }
            Debug.LogWarning("CloudSync: " + (signUp ? "sign up" : "log in") + " failed (" + e.Message + ")");
            var rf = e as RequestFailedException;
            if (rf != null)
            {
                int c = rf.ErrorCode;
                if (c == CommonErrorCodes.TransportError || c == CommonErrorCodes.Timeout || c == CommonErrorCodes.ServiceUnavailable)
                    return "No connection to the server. Try again.";
                if (c == CommonErrorCodes.TooManyRequests) return "Too many tries. Wait a moment.";
                if (signUp && (c == CommonErrorCodes.Conflict || c == AuthenticationErrorCodes.AccountAlreadyLinked))
                    return "That username is taken.";
                if (c == AuthenticationErrorCodes.InvalidParameters) return signUp ? "That username or password isn't allowed." : "Wrong username or password.";
            }
            return signUp ? "Couldn't create the account. Try another username." : "Wrong username or password.";
        }
    }
}
