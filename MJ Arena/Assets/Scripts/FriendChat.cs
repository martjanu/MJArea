using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudSave;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Chat with a friend (developer 2026-11-14): short messages to an ONLINE friend, sent as a UGS Friends message
    /// (Friends.SendChat). Both sides keep the conversation in their own account: Cloud Save key "chat", so it is the
    /// same on every device you log in on, plus a local copy per account for a quick start. Only the last
    /// <see cref="MaxPerFriend"/> messages per friend are kept. Text is cut to <see cref="MaxLength"/> and swear words
    /// are masked. Logged-in players only (like Friends).
    /// </summary>
    public static class FriendChat
    {
        public const int MaxPerFriend = 50, MaxLength = 120;
        const string CloudKey = "chat";
        const float SaveAfter = 3f;

        [Serializable]
        public class Line
        {
            public bool mine;
            public string text;
            public long t;   // unix ms of sending (the sender's clock: the same on both sides)
        }

        [Serializable]
        public class Thread
        {
            public string id;     // the friend's player id
            public string nick;   // their nick when we last heard from them
            public long read;     // their messages up to this time are read
            public List<Line> lines = new List<Line>();
        }

        [Serializable]
        class SaveData { public List<Thread> threads = new List<Thread>(); }

        static SaveData data = new SaveData();
        static string loadedFor = "";
        static float saveAt = -1f;
        static bool cloudLoaded;

        /// <summary>A conversation changed (a message came or went, or it was read).</summary>
        public static event Action Changed;
        static void Raise() { if (Changed != null) Changed(); }

        static long Now { get { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; } }
        static string LocalKey(string me) { return "MJArena.Chat." + me; }

        // ---------- reading ----------

        public static Thread Get(string friendId)
        {
            foreach (var th in data.threads) if (th.id == friendId) return th;
            return null;
        }

        /// <summary>Messages from this friend you haven't seen yet.</summary>
        public static int Unread(string friendId)
        {
            var th = Get(friendId);
            if (th == null) return 0;
            int n = 0;
            foreach (var l in th.lines) if (!l.mine && l.t > th.read) n++;
            return n;
        }

        /// <summary>Unread messages from all your friends (the FRIENDS button shows it).</summary>
        public static int UnreadTotal()
        {
            if (Friends.Status != Friends.State.Ready) return 0;
            int n = 0;
            foreach (var th in data.threads) if (Friends.IsFriend(th.id)) n += Unread(th.id);
            return n;
        }

        public static void MarkRead(string friendId)
        {
            var th = Get(friendId);
            if (th == null || th.lines.Count == 0) return;
            long last = th.lines[th.lines.Count - 1].t;
            if (th.read >= last) return;
            th.read = last;
            Dirty();
        }

        // ---------- writing ----------

        /// <summary>Cleans a message: one line, trimmed, at most MaxLength characters, swear words masked.</summary>
        public static string Clean(string text)
        {
            text = (text ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (text.Length > MaxLength) text = text.Substring(0, MaxLength);
            return Profanity.Mask(text);
        }

        /// <summary>Sends a message to an online friend; `done` gets "" on success or a short reason.</summary>
        public static async void Send(string friendId, string nick, string text, Action<string> done)
        {
            text = Clean(text);
            if (text.Length == 0) { if (done != null) done(""); return; }
            long t = Now;
            string err = await Friends.SendChat(friendId, text, t);
            if (err.Length == 0) Add(friendId, nick, new Line { mine = true, text = text, t = t });
            if (done != null) done(err);
        }

        /// <summary>A message from a friend arrived (Friends.OnMessage).</summary>
        public static void Received(string friendId, string nick, string text, long t)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            if (t <= 0) t = Now;
            Add(friendId, nick, new Line { mine = false, text = text, t = t });
        }

        static void Add(string friendId, string nick, Line line)
        {
            var th = Get(friendId);
            if (th == null) { th = new Thread { id = friendId }; data.threads.Add(th); }
            if (!string.IsNullOrEmpty(nick)) th.nick = nick;
            foreach (var l in th.lines) if (l.t == line.t && l.mine == line.mine && l.text == line.text) return;   // (already have it)
            th.lines.Add(line);
            th.lines.Sort((a, b) => a.t.CompareTo(b.t));
            while (th.lines.Count > MaxPerFriend) th.lines.RemoveAt(0);
            Dirty();
        }

        static void Dirty()
        {
            SaveLocal();
            if (saveAt < 0f) saveAt = Time.unscaledTime + SaveAfter;
            Raise();
        }

        // ---------- the account's copy: local first, then the cloud (merged) ----------

        /// <summary>Friends came up for this account: load its conversations (called from Friends).</summary>
        public static void Load()
        {
            string me = Friends.MyId;
            if (me.Length == 0 || me == loadedFor) return;
            loadedFor = me;
            cloudLoaded = false;
            data = new SaveData();
            try
            {
                string json = PlayerPrefs.GetString(LocalKey(me), "");
                if (json.Length > 0) data = JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
            }
            catch (Exception) { data = new SaveData(); }
            Raise();
            LoadCloud(me);
        }

        /// <summary>Logged out: forget this account's conversations (they stay in its cloud save).</summary>
        public static void Clear()
        {
            loadedFor = "";
            cloudLoaded = false;
            data = new SaveData();
            saveAt = -1f;
            Raise();
        }

        static async void LoadCloud(string me)
        {
            try
            {
                var items = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { CloudKey });
                if (me != loadedFor) return;   // logged out / switched meanwhile
                Unity.Services.CloudSave.Models.Item item;
                if (items != null && items.TryGetValue(CloudKey, out item) && item != null)
                {
                    var cloud = JsonUtility.FromJson<SaveData>(item.Value.GetAsString());
                    if (cloud != null && cloud.threads != null) Merge(cloud);
                }
                cloudLoaded = true;
                SaveLocal();
                saveAt = Time.unscaledTime + 0.5f;   // (send back anything only this device had)
                Raise();
            }
            catch (Exception e) { Debug.LogWarning("FriendChat: couldn't load the chat (" + e.Message + ")"); cloudLoaded = true; }
        }

        static void Merge(SaveData other)
        {
            foreach (var o in other.threads)
            {
                if (o == null || string.IsNullOrEmpty(o.id) || o.lines == null) continue;
                var th = Get(o.id);
                if (th == null) { data.threads.Add(o); continue; }
                if (string.IsNullOrEmpty(th.nick)) th.nick = o.nick;
                th.read = Math.Max(th.read, o.read);
                foreach (var l in o.lines)
                {
                    bool have = false;
                    foreach (var m in th.lines) if (m.t == l.t && m.mine == l.mine && m.text == l.text) { have = true; break; }
                    if (!have) th.lines.Add(l);
                }
                th.lines.Sort((a, b) => a.t.CompareTo(b.t));
                while (th.lines.Count > MaxPerFriend) th.lines.RemoveAt(0);
            }
        }

        static void SaveLocal()
        {
            if (loadedFor.Length == 0) return;
            PlayerPrefs.SetString(LocalKey(loadedFor), JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        /// <summary>Every frame (Friends.Update): send the conversations to the cloud a moment after a change.</summary>
        public static void Tick()
        {
            if (saveAt < 0f || Time.unscaledTime < saveAt || !cloudLoaded || loadedFor.Length == 0 || !CloudSync.LoggedIn) return;
            saveAt = -1f;
            Upload(loadedFor);
        }

        static async void Upload(string me)
        {
            try
            {
                await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { CloudKey, JsonUtility.ToJson(data) } });
            }
            catch (Exception e)
            {
                Debug.LogWarning("FriendChat: couldn't save the chat (" + e.Message + ")");
                if (me == loadedFor) saveAt = Time.unscaledTime + 15f;   // try again later (offline)
            }
        }
    }

    /// <summary>A small swear-word mask for chat (English + Lithuanian), letters replaced by '*'.</summary>
    public static class Profanity
    {
        static readonly string[] Words =
        {
            "fuck", "shit", "bitch", "cunt", "dick", "asshole", "bastard", "whore", "slut", "nigger", "nigga", "faggot", "retard",
            "pizd", "pyzd", "bybi", "kurv", "blet", "bliat", "nachui", "nahui", "pydar", "pidar", "debil",
        };

        public static string Mask(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var chars = text.ToCharArray();
            string low = text.ToLowerInvariant();
            foreach (var w in Words)
            {
                int i = low.IndexOf(w, StringComparison.Ordinal);
                while (i >= 0)
                {
                    // the whole word it sits in goes (so "fucking" isn't left as "****ing")
                    int a = i, b = i + w.Length;
                    while (a > 0 && char.IsLetter(low[a - 1])) a--;
                    while (b < low.Length && char.IsLetter(low[b])) b++;
                    for (int k = a; k < b; k++) chars[k] = '*';
                    i = low.IndexOf(w, b, StringComparison.Ordinal);
                }
            }
            return new string(chars);
        }
    }
}
