using System.Collections.Generic;
using MJArena.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Match HUD (online and bot match): distances, countdown, spectating, name tags, results card.
    public partial class MenuController
    {
        Text hudDistance, hudMine, hudRun, hudAlive, hudSpectate, countdownLabel, countdownBig;
        RectTransform countdownRoot, resultsCard, resultsList, resultsContent;
        ResultRow myRow;            // your own line, always visible under the list
        RectTransform myRowBox;
        Button resultsNext;         // bot match: go on when you're done reading
        bool resultsWasOpen;
        Text resultsTitle, resultsWinner, resultsFooter, resultsNote;
        readonly ResultRow[] resultRows = new ResultRow[MatchState.MaxPlayers];
        readonly Text[] nameTags = new Text[MatchState.MaxPlayers];

        // what the HUD shows now: texts are only rebuilt when one of these changes
        int shownBig = int.MinValue, shownMine = int.MinValue, shownRun = -1, shownAlive = -1, shownCount = -1, shownFooter = -1;
        int shownStandings;
        object shownWatched;
        int shownSpectateFlags = -1;

        class ResultRow
        {
            public RectTransform root;
            public Text place, name, pts, total;
            public Button add;     // friend request (online results only)
            public string addId;
        }

        /// <summary>One line of the standings, the same for online and bot matches.</summary>
        struct Standing
        {
            public string name, tag;   // tag: " (you)", "  ·  BOT" or ""
            public Color color;
            public int total, runPoints, runPlace;
            public bool ran, isMe;
            public string ugsId;   // another logged-in player: can be added as a friend
            public int crown;      // last ranked season's top 3
            /// <summary>MARATHON: standings by time - `time` = total over the runs, `runTime` = this run (seconds).
            /// `total` then holds minus the total's tenths, so the usual sort and ranking put the fastest first.</summary>
            public bool timed;
            public float time, runTime;
            /// <summary>Holds the match's fastest single run (the stopwatch icon after the name).</summary>
            public bool fastest;
        }
        readonly List<Standing> standings = new List<Standing>();
        // by total points; equal totals: better place in this run first
        static readonly System.Comparison<Standing> ByStanding =
            (a, b) => a.total != b.total ? b.total.CompareTo(a.total) : a.runPlace.CompareTo(b.runPlace);

        void BuildMatch()
        {
            var s = NewScreen(ScreenId.Match, false);

            // while spectating the big number is the leader's distance; yours goes underneath
            NeonUI.HudDistance(s, out hudDistance, out hudMine);
            hudRun = NeonUI.Label(s, "", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -14), new Vector2(300, 20));
            hudAlive = NeonUI.Label(s, "", NeonUI.Body, 14, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -34), new Vector2(300, 20));
            hudSpectate = NeonUI.Label(s, "SPECTATING", NeonUI.Display, 20, NeonUI.Magenta, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -62), new Vector2(400, 28));
            NeonUI.GlowText(hudSpectate, NeonUI.Magenta);

            NeonUI.LeaveButton(s, "LeaveMatch", () => game.Leave());
            AddGameMenuButton(s);
            countdownRoot = NeonUI.Countdown(s, "", out countdownLabel, out countdownBig);

            for (int i = 0; i < nameTags.Length; i++) nameTags[i] = NeonUI.NameTag(s);

            resultsCard = NeonUI.Box(s, "Results", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(resultsCard, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(520, 300));
            resultsTitle = NeonUI.Label(resultsCard, "", NeonUI.Display, 22, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -16), new Vector2(480, 28));
            resultsWinner = NeonUI.Label(resultsCard, "", NeonUI.Display, 34, NeonUI.Yellow, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -46), new Vector2(480, 42));
            NeonUI.GlowText(resultsWinner, NeonUI.Yellow);
            // what the run did for your statistics ("+1 WIN", "NEW BEST DISTANCE!"), top-right corner
            resultsNote = NeonUI.Label(resultsCard, "", NeonUI.BodyBold, 12, NeonUI.Yellow, TextAnchor.UpperRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-14, -10), new Vector2(150, 36));
            BuildResultsXp(resultsCard);
            resultsList = NeonUI.Node("RowsList", resultsCard);
            NeonUI.Stretch(resultsList, 0, 8, 62, 44);
            resultsContent = NeonUI.VerticalScroll(resultsList, 0f);
            for (int i = 0; i < resultRows.Length; i++)
                resultRows[i] = MakeResultRow(resultsContent, "Row" + i, NeonUI.TopLeft, Vector2.zero, NeonUI.Muted, NeonUI.Body);
            resultsFooter = NeonUI.Label(resultsCard, "", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 12), new Vector2(480, 20));

            // your own result, pinned under the list
            myRowBox = NeonUI.Box(resultsCard, "MyRow", NeonUI.Alpha(NeonUI.Cyan, 0.10f), NeonUI.Alpha(NeonUI.Cyan, 0.6f));
            NeonUI.Place(myRowBox, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 44), new Vector2(500, 32));
            myRow = MakeResultRow(myRowBox, "Row", NeonUI.MidLeft, new Vector2(-10, 0), NeonUI.Cyan, NeonUI.BodyBold);

            resultsNext = NeonUI.Button(resultsCard, "NEXT RUN", ButtonStyle.Primary, 16,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 8), new Vector2(200, 34));
            resultsNext.onClick.AddListener(() => { if (game.Bots != null) game.Bots.Continue(); });
        }

        static ResultRow MakeResultRow(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Color placeColor, Font totalFont)
        {
            var r = new ResultRow();
            r.root = NeonUI.Node(name, parent);
            NeonUI.Place(r.root, anchor, anchor, pos, new Vector2(520, 30));
            r.place = NeonUI.Label(r.root, "", NeonUI.Display, 18, placeColor, TextAnchor.MiddleLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(28, 0), new Vector2(40, 30));
            r.name = NeonUI.Label(r.root, "", NeonUI.BodyBold, 18, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(72, 0), new Vector2(200, 30));
            r.add = NeonUI.Button(r.root, "+", ButtonStyle.Ghost, 16, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(274, 0), new Vector2(28, 26));
            var row = r;
            r.add.onClick.AddListener(() =>
            {
                string id = row.addId;
                NeonUI.SetText(row.add, "...");
                NeonUI.SetEnabled(row.add, false);
                Friends.Add(id, m => NeonUI.SetText(row.add, m == "Request sent." || m == "Already sent." ? "OK" : "!"));
            });
            r.add.gameObject.SetActive(false);
            r.pts = NeonUI.Label(r.root, "", NeonUI.Display, 16, NeonUI.Cyan, TextAnchor.MiddleRight,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-150, 0), new Vector2(70, 30));
            r.total = NeonUI.Label(r.root, "", totalFont, 16, NeonUI.TextColor, TextAnchor.MiddleRight,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-28, 0), new Vector2(110, 30));
            return r;
        }

        static void FillRow(ResultRow r, string place, string name, Color nameColor, string pts, string total)
        {
            r.place.text = place;
            r.name.text = name;
            r.name.color = nameColor;
            r.pts.text = pts;
            r.total.text = total;
        }

        /// <summary>
        /// Sizes the results card: header (top), scrolling list, your pinned row, and the footer or NEXT button.
        /// </summary>
        void LayoutResults(float top, int rowCount, bool showMine, bool showButton)
        {
            float bottom = showButton ? 50f : 36f;           // NEXT button or the countdown text
            float rowsHeight = rowCount * 32f;
            float maxHeight = ((RectTransform)resultsCard.parent).rect.height - 16f;
            // the pinned copy of your row is only needed when the list has to scroll - otherwise you'd see yourself twice
            if (showMine && top + rowsHeight + 8f + bottom <= maxHeight) showMine = false;
            float pinned = showMine ? 38f : 0f;
            float height = Mathf.Min(top + rowsHeight + 8f + pinned + bottom, maxHeight);
            resultsCard.sizeDelta = new Vector2(520, height);
            resultsList.offsetMax = new Vector2(-8, -top);
            resultsList.offsetMin = new Vector2(0, bottom + pinned + 4f);
            resultsContent.sizeDelta = new Vector2(0, rowsHeight);
            NeonUI.SetShown(myRowBox, showMine);
            myRowBox.anchoredPosition = new Vector2(0, bottom + 2f);
            NeonUI.SetShown(resultsNext, showButton);
            NeonUI.SetShown(resultsFooter, !showButton);
        }

        /// <summary>Shows / hides the HUD pieces for this moment of the match.</summary>
        void ShowHudParts(bool running, bool alive, bool spectating, bool counting, bool resultsOpen)
        {
            NeonUI.SetShown(hudDistance, running);
            if (!running) NeonUI.SetShown(hudMine, false);
            NeonUI.SetShown(hudRun, running);
            NeonUI.SetShown(hudAlive, alive);
            NeonUI.SetShown(hudSpectate, spectating);
            NeonUI.SetShown(countdownRoot, counting);
            NeonUI.SetShown(resultsCard, resultsOpen);
            if (resultsOpen && !resultsWasOpen) resultsContent.anchoredPosition = Vector2.zero;   // start at the top
            if (!resultsOpen) shownStandings = 0;   // opening again always fills the card
            resultsWasOpen = resultsOpen;
        }

        /// <summary>"RUN 2 / 3" (or the final run, a sprint to the line) at the top and above the countdown.</summary>
        void ShowRunName(int run, int runs, bool final, bool sprintMatch, bool marathon = false, bool pursuit = false)
        {
            int key = final ? 1 : ((run * 100 + runs) * 2 + (sprintMatch ? 1 : 0) + 2) * 4 + (marathon ? 1 : 0) + (pursuit ? 2 : 0);
            if (key == shownRun) return;
            shownRun = key;
            string runName = final ? "FINAL RUN  ·  1 KM SPRINT"
                           : marathon ? (pursuit ? "GALAXY RUN  ·  PURSUIT  " : "GALAXY RUN  ·  RUN ") + run + " / " + runs
                           : (sprintMatch ? "SPRINT  ·  RUN " : "RUN ") + run + " / " + runs;
            hudRun.text = runName;
            countdownLabel.text = runName;
        }

        void ShowAlive(int alive, int of)
        {
            int key = alive * 1000 + of;
            if (key == shownAlive) return;
            shownAlive = key;
            hudAlive.text = "ALIVE " + alive + " / " + of;
        }

        void ShowCountdown(float secondsLeft)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(secondsLeft));
            if (n == shownCount) return;
            shownCount = n;
            countdownBig.text = n.ToString();
        }

        /// <summary>Big number: your distance - or, while you watch someone, theirs (and yours small below it).</summary>
        void ShowDistances(float watched, float mine)
        {
            bool watching = watched >= 0f;
            float big = watching ? watched : mine;
            int bigKey = NeonUI.DistanceKey(big) * 2 + (watching ? 1 : 0);
            if (bigKey != shownBig)
            {
                shownBig = bigKey;
                hudDistance.text = NeonUI.FormatDistance(big);
                hudDistance.color = watching ? NeonUI.Magenta : Color.white;
            }
            // last one standing: the distance to beat (the finish line on the track)
            float chase = game.ChaseTarget;
            // (not in GALAXY RUN: nobody crashes there, it's times - the line just said "BEAT 0 m")
            bool beat = !watching && chase >= 0f && !(game.level != null && game.level.IsMarathon);
            bool showMine = (watching && mine > 0.5f) || beat;
            NeonUI.SetShown(hudMine, showMine);
            if (!showMine) return;
            float small = beat ? chase + MultiplayerGame.OutrunMargin : mine;
            int mineKey = NeonUI.DistanceKey(small) * 2 + (beat ? 1 : 0);
            if (mineKey == shownMine) return;
            shownMine = mineKey;
            hudMine.text = (beat ? "BEAT  " : "YOU  ") + NeonUI.FormatDistance(small);
            hudMine.color = beat ? NeonUI.Yellow : NeonUI.Muted;
        }

        int shownPursuitWait = -1;

        /// <summary>MARATHON pursuit: "YOU START IN 12.3 s" while you wait in the queue (in the spectate line's place).</summary>
        void ShowPursuitWait(float seconds)
        {
            int tenths = seconds > 0f ? Mathf.CeilToInt(seconds * 10f) : -1;
            if (tenths >= 0) NeonUI.SetShown(hudSpectate, true);   // (ShowHudParts hides it every frame: nobody is spectating)
            if (tenths == shownPursuitWait) return;
            shownPursuitWait = tenths;
            if (tenths < 0) { shownWatched = null; shownSpectateFlags = -1; return; }   // (the spectate line takes the label back)
            NeonUI.SetShown(hudSpectate, true);
            hudSpectate.text = "PURSUIT  ·  YOU START IN " + (tenths / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
        }

        /// <summary>"WATCHING TOMAS · TAP = NEXT"; rebuilt only when who you watch (or the options) change.</summary>
        void ShowSpectating(object watched, string watchedName, bool fastForward, bool canSwitch)
        {
            int flags = (fastForward ? 1 : 0) + (canSwitch ? 2 : 0);
            if (watched == shownWatched && flags == shownSpectateFlags) return;
            shownWatched = watched;
            shownSpectateFlags = flags;
            hudSpectate.text = (watchedName == null ? "SPECTATING" : "WATCHING " + watchedName.ToUpperInvariant())
                               + (fastForward ? "   x3" : "")
                               + (canSwitch ? "   ·   TAP = NEXT" : "");
        }

        /// <summary>
        /// The results card from the standings list (filled by the caller). The rows are only rebuilt
        /// when something in them changed, not every frame.
        /// </summary>
        void ShowStandings(int run, bool finalRun, bool matchOver, string winner, bool showButton)
        {
            // outside the change check below: a new best can arrive a frame after the card opened
            NeonUI.SetText(resultsNote, matchOver ? "" : PlayerStats.LastRunNote.Replace("   ", "\n"));
            UpdateResultsXp();
            int key = (matchOver ? 1 : 0) + (finalRun ? 2 : 0) + run * 4;
            key = key * 31 + (winner != null ? winner.GetHashCode() : 0);
            foreach (var st in standings)
            {
                key = key * 31 + st.total;
                key = key * 31 + st.runPoints;
                key = key * 31 + st.runPlace;
                key = key * 31 + (st.ran ? 1 : 0) + (st.isMe ? 2 : 0);
                key = key * 31 + st.name.GetHashCode();
                key = key * 31 + st.color.GetHashCode();
                key = key * 31 + (st.ugsId ?? "").GetHashCode();
                key = key * 31 + st.crown;
                key = key * 31 + (st.fastest ? 7 : 0) + Mathf.RoundToInt(st.runTime * 10f);
            }
            if (key == shownStandings) return;
            shownStandings = key;

            standings.Sort(ByStanding);
            resultsTitle.text = matchOver ? "WINNER" : (finalRun ? "FINAL RUN" : "RUN " + run) + " RESULTS";
            resultsTitle.color = matchOver ? NeonUI.Muted : NeonUI.Cyan;
            NeonUI.SetShown(resultsWinner, matchOver);
            if (matchOver && winner != null) resultsWinner.text = winner.ToUpperInvariant();

            int count = Mathf.Min(standings.Count, resultRows.Length);
            bool mine = false;
            for (int i = 0; i < resultRows.Length; i++)
            {
                var r = resultRows[i];
                bool on = i < count;
                NeonUI.SetShown(r.root, on);
                if (!on) continue;
                var st = standings[i];
                r.root.anchoredPosition = new Vector2(0, -i * 32f);
                int rank = 1;   // equal totals share a place
                foreach (var o in standings) if (o.total > st.total) rank++;
                string placeText = rank + ".";
                string nameText = st.name + st.tag;
                string ptsText = (!matchOver && st.ran) ? "+" + st.runPoints : "";
                string totalText = st.total + " pts";
                if (st.timed)
                {
                    ptsText = !matchOver && st.ran && st.runTime > 0f ? NeonUI.FormatTime(st.runTime) : "";
                    totalText = NeonUI.FormatTime(st.time);
                }
                FillRow(r, placeText, nameText, st.color, ptsText, totalText);
                NeonUI.SetCrown(r.name, st.crown);
                NeonUI.SetFastest(r.name, st.fastest);
                // friend request: other logged-in players who aren't your friends yet (you must be logged in too)
                bool canAdd = !string.IsNullOrEmpty(st.ugsId) && Friends.Status == Friends.State.Ready && !Friends.IsFriend(st.ugsId);
                if (canAdd != r.add.gameObject.activeSelf || r.addId != st.ugsId)
                {
                    r.add.gameObject.SetActive(canAdd);
                    r.addId = st.ugsId;
                    bool sent = canAdd && Friends.RequestSent(st.ugsId);
                    NeonUI.SetText(r.add, sent ? "OK" : "+");
                    NeonUI.SetEnabled(r.add, !sent);
                }
                if (st.isMe) { FillRow(myRow, placeText, nameText, NeonUI.Cyan, ptsText, totalText); NeonUI.SetCrown(myRow.name, st.crown); NeonUI.SetFastest(myRow.name, st.fastest); mine = true; }
            }

            // Fit the card to the rows, but never taller than the screen; extra rows scroll.
            LayoutResults(matchOver ? 100f : 62f, count, mine, showButton);
        }

        // =====================================================================
        // bot match HUD (same screen as an online match)
        // =====================================================================

        void UpdateBotMatch()
        {
            var bm = game.Bots;
            if (bm == null) return;
            var phase = bm.CurrentPhase;
            bool running = phase == BotMatch.Phase.Countdown || phase == BotMatch.Phase.Running;
            bool resultsOpen = phase == BotMatch.Phase.RunResults || phase == BotMatch.Phase.MatchOver;
            ShowHudParts(running, phase == BotMatch.Phase.Running, bm.Spectating, phase == BotMatch.Phase.Countdown, resultsOpen);

            if (running)
            {
                var w = bm.Watched;
                ShowDistances(w != null ? w.Runner.Distance : -1f, game.runner.Distance);
                ShowSpectating(w, w != null ? w.Name : null, bm.FastForward, w != null && bm.AliveBots > 1);
                ShowRunName(bm.RunNumber, bm.Runs, bm.IsFinalRun, bm.Sprint, bm.Marathon, bm.Pursuit);
                ShowPursuitWait(bm.MyStartIn);
                ShowAlive(bm.AliveCount, bm.Players.Count);
            }
            if (phase == BotMatch.Phase.Countdown) ShowCountdown(bm.SecondsLeft);

            // names above everyone still running
            var cam = Camera.main;
            for (int i = 0; i < nameTags.Length; i++)
            {
                var tag = nameTags[i];
                bool visible = false;
                if (running && cam != null && i < bm.Players.Count)
                {
                    var p = bm.Players[i];
                    if (!p.Dead && NeonUI.PlaceAbove(tag, cam, p.Runner.transform.position, p.Runner.GravityDir))
                    {
                        visible = true;
                        NeonUI.SetText(tag, p.IsBot ? p.Name : PlayerLevel.WithLevel(p.Name, PlayerLevel.Mine));   // bots show no level
                        NeonUI.SetCrown(tag, p.IsBot ? 0 : Ranked.Crown);
                        NeonUI.SetColor(tag, p.IsBot ? NeonUI.Alpha(p.Color, 0.5f) : NeonUI.Cyan);   // yours stands out
                        if (!p.IsBot && tag.transform.GetSiblingIndex() != tag.transform.parent.childCount - 1)
                            tag.transform.SetAsLastSibling();                                          // and is drawn on top
                    }
                }
                NeonUI.SetShown(tag, visible);
            }

            if (resultsOpen) UpdateBotResults(bm, phase == BotMatch.Phase.MatchOver);
        }

        void UpdateBotResults(BotMatch bm, bool matchOver)
        {
            standings.Clear();
            foreach (var p in bm.Players)
                standings.Add(new Standing
                {
                    name = p.Name, tag = p.IsBot ? "  ·  BOT" : " (you)", color = p.IsBot ? p.Color : NeonUI.Cyan,
                    total = bm.Marathon ? -Mathf.RoundToInt(p.TotalTime * 10f) : p.Total, runPoints = p.RunPoints, runPlace = p.RunPlace, ran = true, isMe = !p.IsBot,
                    crown = p.IsBot ? 0 : Ranked.Crown,
                    timed = bm.Marathon, time = p.TotalTime, runTime = p.RunTime, fastest = p == bm.FastestRunner,
                });
            string winner = bm.Winner == null ? null : (bm.Winner.IsBot ? bm.Winner.Name : "YOU WIN!");
            ShowStandings(bm.RunNumber, bm.IsFinalRun, matchOver, winner, true);
            NeonUI.SetText(resultsNext, bm.ContinueLabel);
            if (EnterPressed()) bm.Continue();
        }

        void UpdateMatch()
        {
            if (game.Status == MultiplayerGame.State.BotMatch) { UpdateBotMatch(); return; }
            var ms = MatchState.Instance;
            if (ms == null) return;
            var phase = ms.Phase;
            bool running = phase == MatchPhase.Countdown || phase == MatchPhase.Running;
            bool resultsOpen = phase == MatchPhase.RunResults || phase == MatchPhase.MatchOver;
            // the countdown ends on the shared timer (the moment everyone starts), not when the host's
            // "Running" arrives over the network - otherwise you'd see yourself run while "1" is still up
            bool counting = phase == MatchPhase.Countdown && ms.SecondsLeft > 0f;
            ShowHudParts(running, phase == MatchPhase.Running, phase == MatchPhase.Running && game.IsSpectating, counting, resultsOpen);

            if (running)
            {
                var w = game.IsSpectating ? game.Watched : null;
                bool ranThisRun = ms.IsParticipant(game.LocalPlayerRef);
                ShowDistances(w != null ? game.level.DistanceOf(w.DisplayPosition.x) : -1f, ranThisRun ? game.runner.Distance : -1f);
                ShowSpectating(w, w != null ? game.DisplayName(w.Owner) : null, game.BotFastForward, game.SpectateChoices > 1);
                ShowRunName(ms.RunNumber, ms.RunsPerMatch, ms.IsFinalRun, ms.Sprint, ms.Marathon, ms.Pursuit);
                ShowPursuitWait(game.OnlineMyStartIn);
                int participants;
                int alive = game.AliveCount(ms, out participants);
                ShowAlive(alive, participants);
            }
            if (phase == MatchPhase.Countdown) ShowCountdown(ms.SecondsLeft);

            UpdateNameTags(running);

            if (resultsOpen) UpdateResults(ms, phase == MatchPhase.MatchOver);
        }

        void UpdateNameTags(bool show)
        {
            var cam = Camera.main;
            var players = game.PlayersInOrder;
            for (int i = 0; i < nameTags.Length; i++)
            {
                var tag = nameTags[i];
                bool visible = false;
                if (show && cam != null && i < players.Count)
                {
                    var np = players[i];
                    bool isMe = np == NetPlayer.Local;
                    bool hidden = (bool)np.Hidden || (isMe ? (game.runner.IsDead || game.IsSpectating) : (bool)np.Dead);
                    if (!hidden)
                    {
                        Vector3 world = isMe ? game.runner.transform.position : np.DisplayPosition;
                        float dir = isMe ? game.runner.GravityDir : ((bool)np.Flipped ? -1f : 1f);
                        if (NeonUI.PlaceAbove(tag, cam, world, dir))
                        {
                            visible = true;
                            NeonUI.SetText(tag, PlayerLevel.WithLevel(game.DisplayName(np.Owner), np.Level));
                            NeonUI.SetColor(tag, isMe ? NeonUI.Cyan : np.PlayerColor);
                            NeonUI.SetCrown(tag, np.IsBot ? 0 : np.Rank.crown);
                        }
                    }
                }
                NeonUI.SetShown(tag, visible);
            }
        }

        void UpdateResults(MatchState ms, bool matchOver)
        {
            standings.Clear();
            foreach (var kv in ms.Totals)
            {
                var np = NetPlayer.Find(kv.Key);
                bool isMe = np != null && np == NetPlayer.Local;
                int place, pts;
                bool ran = ms.RunPlaces.TryGet(kv.Key, out place);
                if (!ran) place = 99;
                ms.RunPoints.TryGet(kv.Key, out pts);
                standings.Add(new Standing
                {
                    name = np == null ? "(left)" : game.DisplayName(kv.Key), tag = isMe ? " (you)" : "",
                    ugsId = np == null || isMe || np.IsBot ? null : np.UgsId.ToString(),
                    crown = np == null || np.IsBot ? 0 : np.Rank.crown,
                    color = np == null ? NeonUI.Muted : (isMe ? NeonUI.Cyan : np.PlayerColor),
                    total = kv.Value, runPoints = pts, runPlace = place, ran = ran, isMe = isMe,
                    fastest = ms.FastestRunTime > 0f && kv.Key == ms.FastestRunner,
                });
                if (ms.Marathon)
                {
                    float tt, rt;
                    ms.TotalTimes.TryGet(kv.Key, out tt);
                    ms.RunTimes.TryGet(kv.Key, out rt);
                    var st = standings[standings.Count - 1];
                    st.timed = true; st.time = tt; st.runTime = rt; st.total = -Mathf.RoundToInt(tt * 10f);
                    standings[standings.Count - 1] = st;
                }
            }
            ShowStandings(ms.RunNumber, ms.IsFinalRun, matchOver, game.DisplayName(ms.Winner), false);

            int secs = Mathf.CeilToInt(ms.SecondsLeft);
            int footerKey = secs * 4 + (matchOver ? 1 : 0) + (ms.RunNumber >= ms.RunsPerMatch ? 2 : 0);
            if (footerKey == shownFooter) return;
            shownFooter = footerKey;
            if (matchOver) resultsFooter.text = "Back to the room in " + secs + "s";
            else if (ms.RunNumber >= ms.RunsPerMatch) resultsFooter.text = "Final standings in " + secs + "s";
            else resultsFooter.text = "Next run in " + secs + "s";
        }
    }
}
