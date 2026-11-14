using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Friends;
using Unity.Services.Friends.Models;
using Unity.Services.Friends.Notifications;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Friends (BACKLOG 12) on Unity Gaming Services Friends, for logged-in players only (CloudSync accounts).
    /// - friend list with online status and what they are doing (presence activity: nick, level, MENU / ROOM / RACING,
    ///   the room code), friend requests (send from the results table or by friend code "Nick#1234", accept / decline),
    ///   remove a friend;
    /// - invites: a message to an online friend with your room code; JOIN a friend who is in a room.
    /// The service must be switched on in the Unity Dashboard (Friends). Self-booting; does nothing for guests.
    /// </summary>
    public class Friends : MonoBehaviour
    {
        public enum State { Off, Starting, Ready, Failed }
        public static State Status { get; private set; }
        public static string Message { get; private set; }

        /// <summary>Raised when the lists, presence or status change (the friends screen redraws).</summary>
        public static event Action Changed;
        /// <summary>A friend invites you: (nick, room code).</summary>
        public static event Action<string, string> Invited;

        public struct Friend
        {
            public string id, nick, doing, room;
            public int level;
            public bool online;
        }

        [Serializable]
        public class Activity
        {
            public string nick;
            public int level;
            public string doing;   // MENU, ROOM, RACING
            public string room;    // the room code while in a room
        }

        [Serializable]
        public class Note
        {
            public string kind;    // "invite" or "chat"
            public string nick;
            public string room;
            public string text;    // chat: the message
            public long t;         // chat: when it was sent (unix ms)
        }

        static Friends hub;
        static bool busy;

        /// <summary>Your UGS player id (empty for guests / before sign-in): sent with your NetPlayer so others can add you.</summary>
        public static string MyId
        {
            get
            {
                if (!CloudSync.LoggedIn || UnityServices.State != ServicesInitializationState.Initialized) return "";
                var auth = AuthenticationService.Instance;
                return auth.IsSignedIn ? (auth.PlayerId ?? "") : "";
            }
        }

        /// <summary>Your friend code (the UGS player name with its #tag), for adding by name.</summary>
        public static string MyCode
        {
            get
            {
                if (Status != State.Ready) return "";
                try { return AuthenticationService.Instance.PlayerName ?? ""; } catch (Exception) { return ""; }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (hub != null) return;
            var go = new GameObject("Friends");
            DontDestroyOnLoad(go);
            hub = go.AddComponent<Friends>();
            CloudSync.Changed -= OnAccount;
            CloudSync.Changed += OnAccount;
        }

        static void OnAccount()
        {
            if (CloudSync.LoggedIn && Status == State.Off) Start2();
            else if (!CloudSync.LoggedIn && Status != State.Off)
            {
                Status = State.Off;
                Message = "";
                FriendChat.Clear();
                Raise();
            }
        }

        static async void Start2()
        {
            if (busy) return;
            busy = true;
            Status = State.Starting;
            Raise();
            try
            {
                await NameMatchesNick();
                var f = FriendsService.Instance;
                await f.InitializeAsync();
                f.RelationshipAdded -= OnAdded; f.RelationshipAdded += OnAdded;
                f.RelationshipDeleted -= OnDeleted; f.RelationshipDeleted += OnDeleted;
                f.PresenceUpdated -= OnPresence; f.PresenceUpdated += OnPresence;
                f.MessageReceived -= OnMessage; f.MessageReceived += OnMessage;
                Status = State.Ready;
                Message = "";
                sentActivity = "";
                FriendChat.Load();
                await PushPresence();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Friends: couldn't start (" + e.Message + ")");
                Status = State.Failed;
                Message = "Friends are not available right now.";
            }
            finally { busy = false; }
            Raise();
        }

        /// <summary>Your UGS player name follows your nickname (others see it in requests; "Nick#1234" is your code).</summary>
        static async Task NameMatchesNick()
        {
            string nick = Net.MultiplayerGame.LocalNick ?? "";
            nick = nick.Replace(' ', '_');
            if (nick.Length == 0) return;
            var auth = AuthenticationService.Instance;
            string now = auth.PlayerName ?? "";
            int hash = now.LastIndexOf('#');
            if (hash >= 0) now = now.Substring(0, hash);
            if (now == nick) return;
            try { await auth.UpdatePlayerNameAsync(nick); }
            catch (Exception e) { Debug.LogWarning("Friends: couldn't set the player name (" + e.Message + ")"); }
        }

        static void Raise() { if (Changed != null) Changed(); }
        static void OnAdded(IRelationshipAddedEvent e) { Raise(); }
        static void OnDeleted(IRelationshipDeletedEvent e) { Raise(); }
        static void OnPresence(IPresenceUpdatedEvent e) { Raise(); }

        static void OnMessage(IMessageReceivedEvent e)
        {
            Note n = null;
            try { n = e.GetAs<Note>(); } catch (Exception) { }
            if (n == null || !IsFriend(e.UserId)) return;   // only friends can invite you or write to you
            if (n.kind == "chat") { FriendChat.Received(e.UserId, n.nick, n.text, n.t); return; }
            if (n.kind != "invite" || string.IsNullOrEmpty(n.room)) return;
            if (Invited != null) Invited(string.IsNullOrEmpty(n.nick) ? "A friend" : n.nick, n.room);
        }

        // ---------- lists ----------

        public static List<Friend> List()
        {
            var list = new List<Friend>();
            if (Status != State.Ready) return list;
            foreach (var r in FriendsService.Instance.Friends)
            {
                if (r == null || r.Member == null) continue;
                var fr = new Friend { id = r.Member.Id, nick = NameOf(r.Member) };
                var p = r.Member.Presence;
                if (p != null)
                {
                    fr.online = p.Availability == Availability.Online || p.Availability == Availability.Busy || p.Availability == Availability.Away;
                    Activity a = null;
                    try { a = p.GetActivity<Activity>(); } catch (Exception) { }
                    if (a != null)
                    {
                        if (!string.IsNullOrEmpty(a.nick)) fr.nick = a.nick;
                        fr.level = a.level;
                        fr.doing = a.doing ?? "";
                        fr.room = a.room ?? "";
                    }
                }
                if (!fr.online) { fr.doing = ""; fr.room = ""; }
                list.Add(fr);
            }
            // online first, then by name
            list.Sort((a, b) => a.online != b.online ? (a.online ? -1 : 1) : string.Compare(a.nick, b.nick, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public static List<Friend> Requests()
        {
            var list = new List<Friend>();
            if (Status != State.Ready) return list;
            foreach (var r in FriendsService.Instance.IncomingFriendRequests)
                if (r != null && r.Member != null) list.Add(new Friend { id = r.Member.Id, nick = NameOf(r.Member) });
            return list;
        }

        static string NameOf(Member m)
        {
            string n = m.Profile != null ? m.Profile.Name : null;
            if (string.IsNullOrEmpty(n)) return "Player";
            int hash = n.LastIndexOf('#');
            return hash > 0 ? n.Substring(0, hash) : n;
        }

        public static bool IsFriend(string id)
        {
            if (Status != State.Ready || string.IsNullOrEmpty(id)) return false;
            foreach (var r in FriendsService.Instance.Friends) if (r != null && r.Member != null && r.Member.Id == id) return true;
            return false;
        }

        public static bool RequestSent(string id)
        {
            if (Status != State.Ready || string.IsNullOrEmpty(id)) return false;
            foreach (var r in FriendsService.Instance.OutgoingFriendRequests) if (r != null && r.Member != null && r.Member.Id == id) return true;
            return false;
        }

        // ---------- actions (each reports a short text for the screen) ----------

        public static async void Add(string id, Action<string> done)
        {
            string msg = "Request sent.";
            try { if (Status == State.Ready && !string.IsNullOrEmpty(id) && id != MyId) await FriendsService.Instance.AddFriendAsync(id); }
            catch (Exception e) { msg = Friendly(e); }
            Raise();
            if (done != null) done(msg);
        }

        public static async void AddByCode(string code, Action<string> done)
        {
            code = (code ?? "").Trim().Replace(' ', '_');
            string msg = "Request sent to " + code + ".";
            if (code.IndexOf('#') < 0) msg = "Type the whole code, like Nick#1234.";
            else
            {
                try { await FriendsService.Instance.AddFriendByNameAsync(code); }
                catch (Exception e) { msg = Friendly(e); }
            }
            Raise();
            if (done != null) done(msg);
        }

        public static async void Accept(string id) { try { await FriendsService.Instance.AddFriendAsync(id); } catch (Exception e) { Debug.LogWarning("Friends: " + e.Message); } Raise(); }
        public static async void Decline(string id) { try { await FriendsService.Instance.DeleteIncomingFriendRequestAsync(id); } catch (Exception e) { Debug.LogWarning("Friends: " + e.Message); } Raise(); }
        public static async void Remove(string id) { try { await FriendsService.Instance.DeleteFriendAsync(id); } catch (Exception e) { Debug.LogWarning("Friends: " + e.Message); } Raise(); }

        /// <summary>Blocks a player (Google Play: chat needs a way to block): they stop being your friend and can't
        /// write to you, send you requests or invites any more.</summary>
        public static async void Block(string id, Action<string> done)
        {
            string msg = "Blocked.";
            try { await FriendsService.Instance.AddBlockAsync(id); }
            catch (Exception e) { msg = Friendly(e); }
            Raise();
            if (done != null) done(msg);
        }

        [Serializable] class ReportLine { public bool mine; public string text; public long t; }
        [Serializable] class Report { public string who, nick, reason; public long t; public List<ReportLine> lines = new List<ReportLine>(); }
        [Serializable] class ReportList { public List<Report> reports = new List<Report>(); }

        /// <summary>
        /// Reports a player and blocks them. The report (who, why, the last 10 messages of your chat with them) is kept in
        /// YOUR account (Cloud Save key "reports", the last 20), where the developer can read it in the Unity Dashboard
        /// (Player Management). A real moderation queue would need a server (Cloud Code) - later.
        /// </summary>
        public static async void ReportPlayer(string id, string nick, string reason, Action<string> done)
        {
            string msg = "Thanks - reported and blocked.";
            try
            {
                var store = Unity.Services.CloudSave.CloudSaveService.Instance.Data.Player;
                var list = new ReportList();
                var items = await store.LoadAsync(new HashSet<string> { "reports" });
                Unity.Services.CloudSave.Models.Item item;
                if (items != null && items.TryGetValue("reports", out item) && item != null)
                {
                    try { list = JsonUtility.FromJson<ReportList>(item.Value.GetAsString()) ?? new ReportList(); } catch (Exception) { list = new ReportList(); }
                }
                var r = new Report { who = id, nick = nick, reason = reason, t = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds };
                var th = FriendChat.Get(id);
                if (th != null)
                    for (int i = Math.Max(0, th.lines.Count - 10); i < th.lines.Count; i++)
                        r.lines.Add(new ReportLine { mine = th.lines[i].mine, text = th.lines[i].text, t = th.lines[i].t });
                list.reports.Add(r);
                while (list.reports.Count > 20) list.reports.RemoveAt(0);
                await store.SaveAsync(new Dictionary<string, object> { { "reports", JsonUtility.ToJson(list) } });
            }
            catch (Exception e) { Debug.LogWarning("Friends: report not saved (" + e.Message + ")"); msg = "Blocked (the report couldn't be sent)."; }
            Block(id, null);
            if (done != null) done(msg);
        }

        public static async void Invite(string id, Action<string> done)
        {
            var g = Net.MultiplayerGame.Instance;
            string msg = "Invite sent.";
            if (g == null || g.Status != Net.MultiplayerGame.State.InRoom || string.IsNullOrEmpty(g.RoomCode)) msg = "Make or join a room first.";
            else
            {
                try { await FriendsService.Instance.MessageAsync(id, new Note { kind = "invite", nick = Net.MultiplayerGame.LocalNick, room = g.RoomCode }); }
                catch (Exception e) { msg = Friendly(e); }
            }
            if (done != null) done(msg);
        }

        /// <summary>Sends a chat line to a friend (FriendChat.Send); "" on success, else a short reason.</summary>
        public static async Task<string> SendChat(string id, string text, long t)
        {
            if (Status != State.Ready) return "Not connected.";
            bool online = false;
            foreach (var f in List()) if (f.id == id) { online = f.online; break; }
            if (!online) return "Messages only reach friends who are online.";
            try { await FriendsService.Instance.MessageAsync(id, new Note { kind = "chat", nick = Net.MultiplayerGame.LocalNick, text = text, t = t }); return ""; }
            catch (Exception e) { return Friendly(e); }
        }

        static string Friendly(Exception e)
        {
            string m = e.Message ?? "";
            if (m.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("404", StringComparison.Ordinal) >= 0) return "No player with that code.";
            if (m.IndexOf("already", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("409", StringComparison.Ordinal) >= 0) return "Already sent.";
            Debug.LogWarning("Friends: " + m);
            return "Couldn't do that right now.";
        }

        // ---------- presence: what you are doing, sent when it changes ----------

        static string sentActivity = "";
        float checkAt;

        void Update()
        {
            if (Status == State.Ready) FriendChat.Tick();
            if (Status != State.Ready || Time.unscaledTime < checkAt) return;
            checkAt = Time.unscaledTime + 3f;
            PushPresence();
        }

        static async Task PushPresence()
        {
            var a = Current();
            string key = a.nick + "|" + a.level + "|" + a.doing + "|" + a.room;
            if (key == sentActivity) return;
            sentActivity = key;
            try { await FriendsService.Instance.SetPresenceAsync(Availability.Online, a); }
            catch (Exception e) { Debug.LogWarning("Friends: presence (" + e.Message + ")"); sentActivity = ""; }
        }

        static Activity Current()
        {
            var a = new Activity { nick = Net.MultiplayerGame.LocalNick, level = PlayerLevel.Mine, doing = "MENU", room = "" };
            var g = Net.MultiplayerGame.Instance;
            if (g != null)
            {
                if (g.Status == Net.MultiplayerGame.State.InRoom)
                {
                    var ms = Net.MatchState.Instance;
                    a.doing = ms != null && ms.Phase != Net.MatchPhase.Waiting ? "RACING" : "ROOM";
                    a.room = g.RoomCode ?? "";
                }
                else if (g.Status == Net.MultiplayerGame.State.Practice || g.Status == Net.MultiplayerGame.State.BotMatch) a.doing = "PLAYING";
            }
            return a;
        }

        void OnApplicationQuit()
        {
            if (Status == State.Ready)
            {
                try { FriendsService.Instance.SetPresenceAvailabilityAsync(Availability.Offline); } catch (Exception) { }
            }
        }
    }
}
