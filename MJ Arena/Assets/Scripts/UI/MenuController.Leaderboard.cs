using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // TOP 100 screen (main menu, BACKLOG item 11): all-time total XP of logged-in players from Leaderboard -
    // place, nickname, level, XP - and your own place pinned underneath ("YOU  #12 of 345"), or for a guest
    // a note that only logged-in players are listed, with a LOG IN button. Loaded every time the screen opens.
    public partial class MenuController
    {
        class BoardRow { public RectTransform root; public Text place, name, level, xp; }

        readonly List<BoardRow> boardRows = new List<BoardRow>();
        RectTransform boardContent;
        Text boardStatus, boardMine;
        Button boardLogIn;
        int boardRequest;
        bool boardRanked;            // the RANKED board instead of total XP
        Button boardXpTab, boardRankedTab;
        BoardRow boardHead;

        void BuildLeaderboard()
        {
            var s = NewScreen(ScreenId.Leaderboard);
            NeonUI.BackHeader(s, "TOP 100", () => Show(ScreenId.Main));

            var card = NeonUI.Box(s, "Board", NeonUI.Surface, NeonUI.Border);
            NeonUI.Stretch(card, 64, 64, 76, 64);
            // column titles
            var head = NeonUI.Node("Head", card);
            NeonUI.TopStretch(head, 8, 22, 0, 12);
            boardHead = BoardCells(head, "#", "PLAYER", "LEVEL", "TOTAL XP", NeonUI.Muted, NeonUI.Display, 13);
            boardXpTab = NeonUI.Button(s, "XP", ButtonStyle.Ghost, 13, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-180, -26), new Vector2(110, 34));
            boardXpTab.onClick.AddListener(() => { boardRanked = false; RefreshLeaderboard(); });
            boardRankedTab = NeonUI.Button(s, "RANKED", ButtonStyle.Ghost, 13, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-64, -26), new Vector2(110, 34));
            boardRankedTab.onClick.AddListener(() => { boardRanked = true; RefreshLeaderboard(); });
            var list = NeonUI.Node("List", card);
            NeonUI.Stretch(list, 0, 8, 32, 8);
            boardContent = NeonUI.VerticalScroll(list, 4f);
            boardStatus = NeonUI.Label(card, "", NeonUI.Body, 16, NeonUI.Muted, TextAnchor.MiddleCenter);
            NeonUI.Stretch(boardStatus.rectTransform, 24, 24, 40, 16);

            // your own place, under the card
            boardMine = NeonUI.Label(s, "", NeonUI.BodyBold, 15, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(64, 14), new Vector2(520, 36));
            boardLogIn = NeonUI.Button(s, "LOG IN", ButtonStyle.Secondary, 15,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-64, 12), new Vector2(150, 40));
            boardLogIn.onClick.AddListener(() => Show(ScreenId.Account));
        }

        BoardRow BoardCells(RectTransform parent, string place, string name, string level, string xp, Color color, Font font, int size)
        {
            var r = new BoardRow { root = parent };
            r.place = NeonUI.Label(parent, place, font, size, color, TextAnchor.MiddleLeft, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(20, 0), new Vector2(60, 28));
            r.name = NeonUI.Label(parent, name, font, size, color, TextAnchor.MiddleLeft, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(84, 0), new Vector2(300, 28));
            r.level = NeonUI.Label(parent, level, font, size, color, TextAnchor.MiddleRight, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-170, 0), new Vector2(90, 28));
            r.xp = NeonUI.Label(parent, xp, font, size, color, TextAnchor.MiddleRight, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-20, 0), new Vector2(130, 28));
            return r;
        }

        BoardRow BoardRowAt(int i)
        {
            while (boardRows.Count <= i)
            {
                var node = NeonUI.Node("Row" + boardRows.Count, boardContent);
                NeonUI.TopStretch(node, boardRows.Count * 30f, 30);
                boardRows.Add(BoardCells(node, "", "", "", "", NeonUI.TextColor, NeonUI.Body, 16));
            }
            return boardRows[i];
        }

        /// <summary>Opening the screen: ask the server again (rows are kept until the answer arrives).</summary>
        async void RefreshLeaderboard()
        {
            int request = ++boardRequest;
            NeonUI.SetToggle(boardXpTab, !boardRanked);
            NeonUI.SetToggle(boardRankedTab, boardRanked);
            boardHead.level.text = boardRanked ? "TIER" : "LEVEL";
            boardHead.xp.text = boardRanked ? "RATING" : "TOTAL XP";
            boardHead.name.text = "PLAYER";
            if (boardRanked) { RefreshRankedBoard(request); return; }
            bool loggedIn = CloudSync.LoggedIn;
            NeonUI.SetShown(boardLogIn, !loggedIn && CloudSync.Status == CloudSync.State.Guest);
            boardMine.color = loggedIn ? NeonUI.Cyan : NeonUI.Muted;
            boardMine.text = loggedIn ? "" : "Only logged-in players are listed. Log in to get your place!";
            if (CloudSync.Status == CloudSync.State.Unavailable) { ShowBoardStatus("The leaderboard is unavailable right now."); return; }
            if (boardRows.Count == 0) ShowBoardStatus("Loading...");

            int total = 0;
            KeyValuePair<List<Leaderboard.Entry>, Leaderboard.Entry> result;
            try { result = await Leaderboard.Load(t => total = t); }
            catch (System.Exception e)
            {
                Debug.LogWarning("Leaderboard: couldn't load (" + e.Message + ")");
                if (request == boardRequest && current == ScreenId.Leaderboard) ShowBoardStatus("Couldn't load the leaderboard. Check your connection.");
                return;
            }
            if (request != boardRequest || this == null) return;   // a newer request, or the menu is gone

            var entries = result.Key;
            for (int i = 0; i < Mathf.Max(entries.Count, boardRows.Count); i++)
            {
                var row = BoardRowAt(i);
                bool on = i < entries.Count;
                NeonUI.SetShown(row.root, on);
                if (!on) continue;
                var e = entries[i];
                Color c = e.isMe ? NeonUI.Cyan : (e.rank <= 3 ? NeonUI.Yellow : NeonUI.TextColor);
                row.place.text = e.rank + ".";
                row.name.text = e.isMe ? e.nick + " (you)" : e.nick;
                row.level.text = "LV " + e.Level;
                row.xp.text = PlayerLevel.Format(e.xp);
                row.place.color = row.name.color = row.level.color = row.xp.color = c;
                row.name.font = e.isMe ? NeonUI.BodyBold : NeonUI.Body;
            }
            boardContent.sizeDelta = new Vector2(0, entries.Count * 30f);
            ShowBoardStatus(entries.Count == 0 ? "No one here yet. Log in and play online or bot matches to be the first!" : "");

            var me = result.Value;
            if (CloudSync.LoggedIn)
                boardMine.text = me.rank > 0
                    ? "YOU   #" + me.rank + (total > 0 ? " of " + total : "") + "   ·   LV " + me.Level + "   ·   " + PlayerLevel.Format(me.xp) + " XP"
                    : "YOU   not on the board yet: win some XP in online rooms or bot matches.";
        }

        async void RefreshRankedBoard(int request)
        {
            bool loggedIn = CloudSync.LoggedIn;
            NeonUI.SetShown(boardLogIn, !loggedIn && CloudSync.Status == CloudSync.State.Guest);
            boardMine.color = loggedIn ? NeonUI.Cyan : NeonUI.Muted;
            boardMine.text = loggedIn ? "" : "Ranked is for logged-in players. Log in to play!";
            if (CloudSync.Status == CloudSync.State.Unavailable) { ShowBoardStatus("The leaderboard is unavailable right now."); return; }
            ShowBoardStatus("Loading...");
            foreach (var r in boardRows) NeonUI.SetShown(r.root, false);
            int total = 0;
            KeyValuePair<List<Ranked.Entry>, Ranked.Entry> result;
            try { result = await Ranked.Load(t => total = t); }
            catch (System.Exception e)
            {
                Debug.LogWarning("Ranked board: couldn't load (" + e.Message + ")");
                if (request == boardRequest && current == ScreenId.Leaderboard) ShowBoardStatus("Couldn't load the ranked board. Check your connection.");
                return;
            }
            if (request != boardRequest || this == null) return;
            var entries = result.Key;
            for (int i = 0; i < Mathf.Max(entries.Count, boardRows.Count); i++)
            {
                var row = BoardRowAt(i);
                bool on = i < entries.Count;
                NeonUI.SetShown(row.root, on);
                if (!on) continue;
                var e = entries[i];
                int tier, div;
                Ranked.TierFor(e.rank, total, out tier, out div);
                Color c = e.isMe ? NeonUI.Cyan : (e.rank <= 3 ? NeonUI.Yellow : NeonUI.TextColor);
                row.place.text = e.rank + ".";
                row.name.text = e.isMe ? e.nick + " (you)" : e.nick;
                row.level.text = Ranked.TierName(tier, div);
                row.xp.text = e.rating.ToString();
                row.place.color = row.name.color = row.xp.color = c;
                row.level.color = Ranked.TierColors[tier];
                row.name.font = e.isMe ? NeonUI.BodyBold : NeonUI.Body;
            }
            boardContent.sizeDelta = new Vector2(0, entries.Count * 30f);
            ShowBoardStatus(entries.Count == 0 ? "No ranked players yet this season. Be the first!" : "");
            boardHead.name.text = "PLAYER   ·   " + Ranked.SeasonDates;
            var me = result.Value;
            if (loggedIn)
                boardMine.text = me.rank > 0
                    ? "YOU   #" + me.rank + (total > 0 ? " of " + total : "") + "   ·   " + Ranked.TierText + "   ·   RATING " + me.rating
                    : "YOU   not ranked this season yet: play a RANKED match (MULTIPLAYER).";
        }

        void ShowBoardStatus(string text)
        {
            boardStatus.text = text;
            NeonUI.SetShown(boardStatus, text.Length > 0);
        }
    }
}
