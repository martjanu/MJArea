using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // FRIENDS screen (main menu, BACKLOG 12): your friends (online first: level, what they are doing, INVITE / JOIN /
    // remove), incoming requests (ACCEPT / DECLINE) and adding by friend code. Logged-in players only (guests get a
    // LOG IN button). Invites from friends pop up anywhere in the menus (JOIN / NO).
    public partial class MenuController
    {
        class FriendRow { public RectTransform root; public Image dot; public Text name, status; public Button a, b, chat; public string id, nick; }

        readonly List<FriendRow> friendRows = new List<FriendRow>();
        readonly List<FriendRow> requestRows = new List<FriendRow>();
        RectTransform friendContent, requestContent;
        Text friendStatus, friendCode, friendNote, requestEmpty;
        InputField friendInput;
        Button friendLogIn, friendAdd;
        bool friendsDirty;
        string pendingInviteNick, pendingInviteRoom;

        const float FriendRowH = 40f;

        void BuildFriends()
        {
            var s = NewScreen(ScreenId.Friends);
            NeonUI.BackHeader(s, "FRIENDS", () => Show(ScreenId.Main));

            // the list
            var card = NeonUI.Box(s, "List", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -78), new Vector2(395, 290));
            var area = NeonUI.Node("Scroll", card);
            NeonUI.Stretch(area, 8, 8, 8, 8);
            friendContent = NeonUI.VerticalScroll(area, 6f);
            friendStatus = NeonUI.Label(card, "", NeonUI.Body, 15, NeonUI.Muted, TextAnchor.MiddleCenter);
            NeonUI.Stretch(friendStatus.rectTransform, 24, 24, 24, 70);
            friendStatus.raycastTarget = false;
            friendLogIn = NeonUI.Button(card, "LOG IN", ButtonStyle.Primary, 15, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 24), new Vector2(160, 42));
            friendLogIn.onClick.AddListener(() => Show(ScreenId.Account));

            // requests + add by code
            var side = NeonUI.Box(s, "Side", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(side, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -78), new Vector2(290, 290));
            var rt = NeonUI.Label(side, "REQUESTS", NeonUI.Display, 15, NeonUI.Magenta, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(14, -10), new Vector2(200, 22));
            NeonUI.GlowText(rt, NeonUI.Magenta);
            var ra = NeonUI.Node("Requests", side);
            NeonUI.Stretch(ra, 6, 6, 36, 128);
            requestContent = NeonUI.VerticalScroll(ra, 4f);
            requestEmpty = NeonUI.Label(ra, "No requests", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleCenter);
            NeonUI.Stretch(requestEmpty.rectTransform);
            requestEmpty.raycastTarget = false;

            var at = NeonUI.Label(side, "ADD A FRIEND", NeonUI.Display, 13, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(14, 100), new Vector2(200, 20));
            at.raycastTarget = false;
            friendInput = NeonUI.Input(side, "Nick#1234", 30, NeonUI.Body, 14, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(12, 58), new Vector2(190, 38));
            friendAdd = NeonUI.Button(side, "ADD", ButtonStyle.Secondary, 14, NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-12, 58), new Vector2(80, 38));
            friendAdd.onClick.AddListener(() =>
            {
                if (friendInput.text.Trim().Length == 0) return;
                NeonUI.SetText(friendNote, "Sending...");
                Friends.AddByCode(friendInput.text, m => { NeonUI.SetText(friendNote, m); friendInput.text = ""; });
            });
            friendCode = NeonUI.Label(side, "", NeonUI.BodyBold, 12, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(14, 30), new Vector2(276, 20));
            friendNote = NeonUI.Label(side, "", NeonUI.Body, 11, NeonUI.Yellow, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(14, 8), new Vector2(276, 20));

            BuildChat(s);
            Friends.Changed += () => friendsDirty = true;
            Friends.Invited += (nick, room) => { pendingInviteNick = nick; pendingInviteRoom = room; };
        }

        FriendRow MakeFriendRow(RectTransform content, List<FriendRow> pool, bool request)
        {
            var r = new FriendRow();
            r.root = NeonUI.Box(content, "Friend", NeonUI.Alpha(NeonUI.Bg, 0.5f), NeonUI.Alpha(NeonUI.Border, 0.7f));
            r.root.anchorMin = new Vector2(0, 1); r.root.anchorMax = new Vector2(1, 1); r.root.pivot = new Vector2(0.5f, 1);
            r.root.sizeDelta = new Vector2(-4, FriendRowH - 4);
            r.dot = NeonUI.Img(r.root, "Dot", NeonUI.Fill, NeonUI.Muted, true);
            NeonUI.Place(r.dot.rectTransform, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(10, 0), new Vector2(10, 10));
            r.name = NeonUI.Label(r.root, "", NeonUI.BodyBold, 14, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(request ? 10 : 28, request ? 0 : 7), new Vector2(request ? 170 : 140, 18));
            r.status = NeonUI.Label(r.root, "", NeonUI.Body, 10, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(28, -9), new Vector2(200, 14));
            var row = r;
            if (request)
            {
                NeonUI.SetShown(r.dot, false);
                NeonUI.SetShown(r.status, false);
                r.a = NeonUI.Button(r.root, "OK", ButtonStyle.Primary, 11, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-50, 0), new Vector2(44, 28));
                r.a.onClick.AddListener(() => Friends.Accept(row.id));
                r.b = NeonUI.Button(r.root, "X", ButtonStyle.Ghost, 11, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-4, 0), new Vector2(40, 28), Sfx.Back);
                r.b.onClick.AddListener(() => Friends.Decline(row.id));
            }
            else
            {
                r.a = NeonUI.Button(r.root, "JOIN", ButtonStyle.Primary, 11, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-48, 0), new Vector2(80, 28));
                r.b = NeonUI.Button(r.root, "X", ButtonStyle.Ghost, 11, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-4, 0), new Vector2(38, 28), Sfx.Back);
                r.chat = NeonUI.Button(r.root, "CHAT", ButtonStyle.Secondary, 11, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-132, 0), new Vector2(60, 28));
                r.chat.onClick.AddListener(() => OpenChat(row.id, row.nick));
                r.b.onClick.AddListener(() =>
                {
                    string nick = row.name.text;
                    ShowChoice("Remove " + nick + " from your friends?", "REMOVE", "KEEP", () => Friends.Remove(row.id));
                });
            }
            pool.Add(r);
            return r;
        }

        void RefreshFriends()
        {
            friendsDirty = false;
            bool guest = !CloudSync.LoggedIn;
            NeonUI.SetShown(friendLogIn, guest);
            friendInput.interactable = Friends.Status == Friends.State.Ready;
            NeonUI.SetEnabled(friendAdd, Friends.Status == Friends.State.Ready);
            string code = Friends.MyCode;
            NeonUI.SetText(friendCode, code.Length > 0 ? "Your code:  " + code : "");

            var list = Friends.List();
            var reqs = Friends.Requests();
            string status = guest ? "Log in to add friends,\nsee who is online and play together."
                : Friends.Status == Friends.State.Starting ? "Connecting..."
                : Friends.Status == Friends.State.Failed ? Friends.Message
                : Friends.Status != Friends.State.Ready ? "Connecting..."
                : list.Count == 0 ? "No friends yet.\nAdd players from the results table after a run,\nor type their code on the right." : "";
            NeonUI.SetText(friendStatus, status);

            var g = game;
            bool inRoom = g != null && g.Status == Net.MultiplayerGame.State.InRoom;
            for (int i = 0; i < Mathf.Max(list.Count, friendRows.Count); i++)
            {
                if (i >= list.Count) { friendRows[i].root.gameObject.SetActive(false); continue; }
                var r = i < friendRows.Count ? friendRows[i] : MakeFriendRow(friendContent, friendRows, false);
                var f = list[i];
                r.root.gameObject.SetActive(true);
                r.root.anchoredPosition = new Vector2(0, -i * FriendRowH);
                r.id = f.id;
                r.nick = f.nick;
                r.name.text = f.nick + (f.level > 0 ? "   LV " + f.level : "");
                int unread = FriendChat.Unread(f.id);
                NeonUI.SetText(r.chat, unread > 0 ? "CHAT " + unread : "CHAT");
                r.dot.color = f.online ? NeonUI.Lime : NeonUI.Alpha(NeonUI.Muted, 0.5f);
                r.status.text = !f.online ? "Offline" : f.doing == "ROOM" ? "In a room" : f.doing == "RACING" ? "Racing in a room"
                              : f.doing == "PLAYING" ? "Playing solo" : "In the menu";
                // JOIN a friend in a room; INVITE an online friend into yours
                bool join = f.online && f.room.Length > 0 && !(inRoom && g.RoomCode == f.room);
                bool invite = f.online && inRoom && !join;
                NeonUI.SetShown(r.a, join || invite);
                NeonUI.SetText(r.a, join ? "JOIN" : "INVITE");
                r.a.onClick.RemoveAllListeners();
                string room = f.room, id = f.id;
                if (join) r.a.onClick.AddListener(() => JoinFriendRoom(room));
                else r.a.onClick.AddListener(() => Friends.Invite(id, m => NeonUI.SetText(friendNote, m)));
            }
            friendContent.sizeDelta = new Vector2(0, list.Count * FriendRowH);

            for (int i = 0; i < Mathf.Max(reqs.Count, requestRows.Count); i++)
            {
                if (i >= reqs.Count) { requestRows[i].root.gameObject.SetActive(false); continue; }
                var r = i < requestRows.Count ? requestRows[i] : MakeFriendRow(requestContent, requestRows, true);
                r.root.gameObject.SetActive(true);
                r.root.anchoredPosition = new Vector2(0, -i * FriendRowH);
                r.id = reqs[i].id;
                r.name.text = reqs[i].nick;
            }
            requestContent.sizeDelta = new Vector2(0, reqs.Count * FriendRowH);
            NeonUI.SetShown(requestEmpty, reqs.Count == 0);
        }

        /// <summary>Every frame (any screen): redraw the friends screen when something changed, show a waiting invite in the menus.</summary>
        void UpdateFriends()
        {
            if (current == ScreenId.Friends && friendsDirty) RefreshFriends();
            UpdateChat();
            if (pendingInviteRoom == null || popup.gameObject.activeSelf) return;
            if (game.Status != Net.MultiplayerGame.State.Offline) return;   // racing / in a room: wait until you are back in the menus
            if (current == ScreenId.Nickname) return;
            string nick = pendingInviteNick, room = pendingInviteRoom;
            pendingInviteNick = null; pendingInviteRoom = null;
            ShowChoice(nick + " invites you to a room!", "JOIN", "NO", () => JoinFriendRoom(room));
        }

        /// <summary>A ranked match's rating change (in the room afterwards) and a finished season (in the main menu).</summary>
        void UpdateRankedNotes()
        {
            if (popup.gameObject.activeSelf) return;
            if (Ranked.PendingNote.Length > 0 && (current == ScreenId.Room || game.Status == Net.MultiplayerGame.State.Offline) && current != ScreenId.Match)
            {
                string n = Ranked.PendingNote;
                Ranked.PendingNote = "";
                ShowPopup(n + "\n" + Ranked.TierText);
                return;
            }
            if (Ranked.SeasonNote.Length > 0 && current == ScreenId.Main)
            {
                string n = Ranked.SeasonNote;
                Ranked.SeasonNote = "";
                ShowPopup(n);
            }
        }

        void JoinFriendRoom(string room)
        {
            if (game.Status != Net.MultiplayerGame.State.Offline) { ShowPopup("Leave your room or game first."); return; }
            game.JoinRoom(room);
        }
    }
}
