using MJArena.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Menu screens: nickname, main, settings, create a room, online menu, bot match setup.
    public partial class MenuController
    {
        // nickname
        InputField nickInput;
        Text nickCounter;
        Button nickContinue, nickGoogle;
        Text nickStatus;
        bool nickGoogleTried, nickPrefilled;
        // main
        Button mainNickChip;
        // settings
        InputField settingsNick;
        Text settingsCounter, settingsSaved;
        Button settingsSave;
        float savedUntil;
        // create
        InputField roomNameInput;
        Button publicBtn, privateBtn, createBtn;
        bool createPublic = true, createSprint;
        bool createModeChosen, createMapChosen;   // CREATE waits until both have been picked on this visit
        Text maxPlayersValue, runsValue;
        int createMaxPlayers = MatchState.MaxPlayers, createRuns = 3;

        /// <summary>Nickname fields take longer text, so secret codes fit (a real name is still cut to 10).</summary>
        const int CodeFieldLength = 24;

        /// <summary>A secret code typed as a nickname: unlocks its set, puts it on and says so. True if it was a code.</summary>
        bool SecretCode(InputField field)
        {
            bool fresh;
            var set = Cosmetics.TryCode(field.text, out fresh);
            if (set == Cosmetics.SecretSet.None) return false;
            if (set == Cosmetics.SecretSet.Spartan)
            {
                AudioManager.Play(AudioManager.Has(Sfx.SpUnlock) ? Sfx.SpUnlock : Sfx.SpFanfare);
                ShowPopup(fresh ? "THIS IS SPARTA!\nSpartan set unlocked" : "THIS IS SPARTA!\nThe Spartan set is on again");
            }
            else
            {
                AudioManager.Play(AudioManager.Has(Sfx.DmUnlock) ? Sfx.DmUnlock : Sfx.DmRune);
                ShowPopup(fresh ? "DARK MAGE UNLOCKED!\nYour whole look is now Dark Mage - change it any time in CUSTOMIZE."
                                : "DARK MAGE\nThe Dark Mage set is on again");
            }
            return true;
        }

        // =====================================================================
        // screens
        // =====================================================================

        void BuildNickname()
        {
            var s = NewScreen(ScreenId.Nickname);
            NeonUI.Logo(s, new Vector2(64, 10), 0.9f);

            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            // the one-tap sign-in this device offers: Apple on iPhone / iPad, Google elsewhere (Play Games on Android)
            bool apple = AppleSignIn.Available, google = GoogleSignIn.Available || apple;
            NeonUI.Place(card, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-56, 0), new Vector2(340, google ? 332 : 254));
            NeonUI.Label(card, "CHOOSE YOUR NICKNAME", NeonUI.Display, 18, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -22), new Vector2(292, 26));
            nickInput = NeonUI.Input(card, "Your name", CodeFieldLength, NeonUI.BodyBold, 20, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -58), new Vector2(292, 52));
            NeonUI.Label(card, "Shown to other players", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -118), new Vector2(220, 18));
            nickCounter = NeonUI.Label(card, "0/10", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -118), new Vector2(60, 18));
            nickContinue = NeonUI.Button(card, "CONTINUE", ButtonStyle.Primary, 18,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -146), new Vector2(292, 52));
            nickContinue.onClick.AddListener(() =>
            {
                if (MultiplayerGame.CleanNick(nickInput.text).Length == 0) return;
                if (SecretCode(nickInput)) { nickInput.text = ""; return; }   // a code is never a name: still pick one
                MultiplayerGame.SaveNick(nickInput.text);
                Show(ScreenId.Main);
            });
            float noteY = -210f;
            if (google)
            {
                // or sign in with Google: an account's progress (and name) loads; a new one just picks a name next
                NeonUI.Label(card, "OR", NeonUI.Display, 13, NeonUI.Muted, TextAnchor.MiddleCenter,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -204), new Vector2(292, 16));
                nickGoogle = NeonUI.Button(card, apple ? "SIGN IN WITH APPLE" : "SIGN IN WITH GOOGLE", ButtonStyle.Secondary, 15,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -224), new Vector2(292, 44));
                nickGoogle.onClick.AddListener(() =>
                {
                    if (CloudSync.Instance == null) return;
                    nickGoogleTried = true; nickPrefilled = false;
                    if (apple) CloudSync.Instance.SignInWithApple(); else CloudSync.Instance.SignInWithGoogle();
                });
                nickStatus = NeonUI.Label(card, "", NeonUI.BodyBold, 12, NeonUI.Yellow, TextAnchor.MiddleLeft,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -272), new Vector2(292, 18));
                noteY = -296f;
            }
            NeonUI.Label(card, "You can change it later in Settings.", NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, noteY), new Vector2(292, 18));
        }

        /// <summary>Name screen, every frame: the Google button follows CloudSync; once signed in, an account that has
        /// a name goes straight on, a new one gets its Google first name in the field.</summary>
        void UpdateNickGoogle()
        {
            if (nickGoogle == null) return;
            var st = CloudSync.Status;
            NeonUI.SetEnabled(nickGoogle, st == CloudSync.State.Guest);
            if (!nickGoogleTried) return;
            if (nickPrefilled && st == CloudSync.State.LoggedIn && !MultiplayerGame.HasNick) return;   // (keeps its "now pick a nickname")
            NeonUI.SetText(nickStatus, st == CloudSync.State.Unavailable ? "Accounts are unavailable right now." : CloudSync.Message);
            if (st != CloudSync.State.LoggedIn || (keepPopup != null && keepPopup.gameObject.activeSelf)) return;
            if (MultiplayerGame.HasNick) { nickGoogleTried = false; Show(ScreenId.Main); return; }
            if (!nickPrefilled)
            {
                nickPrefilled = true;
                string u = CloudSync.Username;
                string name = u.StartsWith("Google: ") ? u.Substring(8) : u.StartsWith("Apple: ") ? u.Substring(7) : "";
                int sp = name.IndexOf(' ');
                if (sp > 0) name = name.Substring(0, sp);
                if (nickInput.text.Length == 0) nickInput.text = MultiplayerGame.CleanNick(name);
                NeonUI.SetText(nickStatus, (u.StartsWith("Apple") ? "Signed in with Apple." : "Signed in with Google.") + " Now pick your nickname.");
            }
        }

        void BuildMain()
        {
            var s = NewScreen(ScreenId.Main);

            mainNickChip = NeonUI.Button(s, MultiplayerGame.LocalNick, ButtonStyle.Ghost, 16,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -20), new Vector2(150, 44));
            var label = NeonUI.LabelOf(mainNickChip);
            label.font = NeonUI.BodyBold;
            label.alignment = TextAnchor.MiddleLeft;
            NeonUI.Stretch(label.rectTransform, 40, 12, 0, 0);
            var person = NeonUI.Img(mainNickChip.transform, "Person", NeonUI.CircleRing, NeonUI.Cyan, false);
            NeonUI.Place(person.rectTransform, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(14, 0), new Vector2(16, 16));
            mainNickChip.onClick.AddListener(() => Show(ScreenId.Settings));
            BuildMenuLevel(s);

            var gear = NeonUI.IconButton(s, "Settings", NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -20));
            NeonUI.IconGear(gear.transform, NeonUI.TextColor);
            gear.onClick.AddListener(() => Show(ScreenId.Settings));
            var stats = NeonUI.Button(s, "STATS", ButtonStyle.Ghost, 15,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-78, -20), new Vector2(90, 48));
            stats.onClick.AddListener(() => Show(ScreenId.Stats));
            var top = NeonUI.Button(s, "TOP 100", ButtonStyle.Ghost, 15,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-174, -20), new Vector2(104, 48));
            top.onClick.AddListener(() => Show(ScreenId.Leaderboard));
            var friends = NeonUI.Button(s, "FRIENDS", ButtonStyle.Ghost, 15,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-284, -20), new Vector2(104, 48));
            friends.onClick.AddListener(() => Show(ScreenId.Friends));
            friendsMenuButton = friends;   // (shows your unread chat count: MenuController.Chat.cs)

            NeonUI.Logo(s, new Vector2(64, 10), 1f);
            var customize = NeonUI.Button(s, "CUSTOMIZE", ButtonStyle.Ghost, 18,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(64, -112), new Vector2(190, 50));
            customize.onClick.AddListener(() => Show(ScreenId.Customize));
            var shop = NeonUI.Button(s, "SHOP", ButtonStyle.Ghost, 18,
                NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(262, -112), new Vector2(120, 50));
            shop.onClick.AddListener(() => Show(ScreenId.Shop));

            var practice = NeonUI.Button(s, "PRACTICE", ButtonStyle.Ghost, 22,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-64, 72), new Vector2(280, 60));
            practice.onClick.AddListener(() => Show(ScreenId.PracticeSetup));
            var multi = NeonUI.Button(s, "MULTIPLAYER", ButtonStyle.Primary, 22,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-64, 0), new Vector2(280, 60));
            multi.onClick.AddListener(() => Show(ScreenId.Online));
            var bots = NeonUI.Button(s, "BOT MATCH", ButtonStyle.Secondary, 22,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-64, -72), new Vector2(280, 60));
            bots.onClick.AddListener(() => Show(ScreenId.BotSetup));

            NeonUI.Label(s, "UP TO 15 PLAYERS  ·  UP TO 10 RUNS  ·  LAST ONE STANDING", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 16), new Vector2(700, 20));
        }

        void BuildSettings()
        {
            var s = NewScreen(ScreenId.Settings);
            NeonUI.BackHeader(s, "SETTINGS", () => Show(ScreenId.Main));

            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, new Vector2(-156, 30), new Vector2(370, 150));
            NeonUI.Label(card, "NICKNAME", NeonUI.Display, 16, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -20), new Vector2(200, 22));
            settingsSaved = NeonUI.Label(card, "SAVED", NeonUI.Display, 14, NeonUI.Cyan, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -20), new Vector2(120, 22));
            settingsNick = NeonUI.Input(card, "Your name", CodeFieldLength, NeonUI.BodyBold, 20, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -50), new Vector2(222, 52));
            settingsSave = NeonUI.Button(card, "SAVE", ButtonStyle.Primary, 16,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -50), new Vector2(94, 52));
            settingsSave.onClick.AddListener(() =>
            {
                if (MultiplayerGame.CleanNick(settingsNick.text).Length == 0) return;
                if (!SecretCode(settingsNick)) MultiplayerGame.SaveNick(settingsNick.text);   // a code keeps your old name
                settingsNick.text = MultiplayerGame.LocalNick;
                savedUntil = Time.time + 2f;
            });
            NeonUI.Label(card, "Taken names get #2, #3...", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -112), new Vector2(250, 18));

            // sound card (right)
            var sound = NeonUI.Box(s, "SoundCard", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(sound, NeonUI.Center, NeonUI.Center, new Vector2(191, 30), new Vector2(300, 150));
            NeonUI.Label(sound, "SOUND", NeonUI.Display, 16, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -20), new Vector2(200, 22));
            musicValue = NeonUI.Stepper(sound, new Vector2(24, -44), 252, d => SetMusicVolume(AudioManager.MusicVolume + d * 0.1f));
            sfxValue = NeonUI.Stepper(sound, new Vector2(24, -96), 252, d => SetSfxVolume(AudioManager.SfxVolume + d * 0.1f));
            musicValue.fontSize = sfxValue.fontSize = 15;
            SetMusicVolume(AudioManager.MusicVolume);
            SetSfxVolume(AudioManager.SfxVolume);
            settingsCounter = NeonUI.Label(card, "0/10", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -112), new Vector2(60, 18));

            BuildAccountCard(s);
        }

        void BuildCreate()
        {
            var s = NewScreen(ScreenId.Create);
            NeonUI.BackHeader(s, "CREATE ROOM", () => Show(ScreenId.Online));

            // two columns: left = name + visibility, right = player limit + runs
            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            // hangs under the header (not centred): on a narrow phone it would reach down onto CREATE
            NeonUI.Place(card, NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -76), new Vector2(624, 194));
            const float L = 24f, R = 336f, W = 264f;

            NeonUI.Label(card, "ROOM NAME", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -18), new Vector2(200, 20));
            roomNameInput = NeonUI.Input(card, "Room name", MultiplayerGame.RoomNameMaxLength, NeonUI.BodyBold, 18, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -42), new Vector2(W, 48));
            NeonUI.Label(card, "VISIBILITY", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -104), new Vector2(200, 20));
            publicBtn = NeonUI.Button(card, "PUBLIC", ButtonStyle.Ghost, 16,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L, -128), new Vector2(127, 48));
            privateBtn = NeonUI.Button(card, "PRIVATE", ButtonStyle.Ghost, 16,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(L + 137, -128), new Vector2(127, 48));
            publicBtn.onClick.AddListener(() => SetVisibility(true));
            privateBtn.onClick.AddListener(() => SetVisibility(false));

            var divider = NeonUI.Img(card, "Divider", null, NeonUI.Alpha(NeonUI.Border, 0.8f), false);
            NeonUI.Place(divider.rectTransform, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(311, -18), new Vector2(1, 158));

            NeonUI.Label(card, "MAX PLAYERS", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(R, -18), new Vector2(200, 20));
            maxPlayersValue = NeonUI.Stepper(card, new Vector2(R, -42), W, d => SetCreateMaxPlayers(createMaxPlayers + d));
            NeonUI.Label(card, "RUNS", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(R, -104), new Vector2(200, 20));
            runsValue = NeonUI.Stepper(card, new Vector2(R, -128), W, d => SetCreateRuns(createRuns + d));

            // mode and map: a row along the bottom-left, beside CREATE - inside the card they made the card tall
            // enough to run into the button on a notched phone
            NeonUI.Label(s, "MODE", NeonUI.Display, 13, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(26, 62), new Vector2(120, 18));
            ModeButton(s, NeonUI.BottomLeft, new Vector2(24, 16), new Vector2(170, 44), () => createMode, v =>
            {
                createModeChosen = true;
                createMapChosen = EntriesOf(SprintMaps(v), IsGalaxyMode(v)).Count == 1;   // a new mode needs its map picked (unless it has one)
                SetCreateMode(v);
            }, () => createModeChosen);
            NeonUI.Label(s, "MAP", NeonUI.Display, 13, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(208, 62), new Vector2(120, 18));
            MapButton(s, NeonUI.BottomLeft, new Vector2(206, 16), new Vector2(270, 44), () => createSprint,
                () => createMapChosen, () => createMapChosen = true);

            createBtn = NeonUI.Button(s, "CREATE", ButtonStyle.Primary, 20,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 14), new Vector2(180, 48));
            createBtn.onClick.AddListener(() => { if (createModeChosen && createMapChosen) game.CreateRoom(roomNameInput.text, createPublic, createMaxPlayers, createRuns, createMode); });
        }

        /// <summary>How a track is named in the menus.</summary>
        static string TrackName(bool sprint) { return sprint ? "SPRINT 1 KM" : "FULL 2.5 KM"; }

        void SetCreateSprint(bool sprint) { SetCreateMode(sprint ? MultiplayerGame.ModeSprint : MultiplayerGame.ModeFull); }

        void SetCreateMode(int mode)
        {
            createMode = mode;
            createSprint = SprintMaps(mode);
            RefreshMapButtons();
        }
        int createMode;

        Text musicValue, sfxValue;

        /// <summary>Volumes move in 10 % steps.</summary>
        static float VolumeStep(float v) { return Mathf.Round(Mathf.Clamp01(v) * 10f) / 10f; }

        void SetMusicVolume(float v)
        {
            AudioManager.MusicVolume = VolumeStep(v);
            musicValue.text = "MUSIC  " + Mathf.RoundToInt(AudioManager.MusicVolume * 100) + "%";
        }

        void SetSfxVolume(float v)
        {
            AudioManager.SfxVolume = VolumeStep(v);
            sfxValue.text = "EFFECTS  " + Mathf.RoundToInt(AudioManager.SfxVolume * 100) + "%";
        }

        // "3/10" under the nickname fields; the texts are made once instead of every frame
        static readonly string[] CounterTexts = MakeCounterTexts();
        static string[] MakeCounterTexts()
        {
            var t = new string[MultiplayerGame.NickMaxLength + 1];
            for (int i = 0; i < t.Length; i++) t[i] = i + "/" + MultiplayerGame.NickMaxLength;
            return t;
        }

        /// <summary>Updates the length counter under a nickname field. Returns the usable length.</summary>
        static int NickCounter(InputField field, Text counter)
        {
            int n = Mathf.Min(MultiplayerGame.CleanNick(field.text).Length, MultiplayerGame.NickMaxLength);
            NeonUI.SetText(counter, CounterTexts[n]);
            return n;
        }

        void SetCreateMaxPlayers(int n)
        {
            createMaxPlayers = Mathf.Clamp(n, MatchState.MinRoomPlayers, MatchState.MaxPlayers);
            maxPlayersValue.text = createMaxPlayers.ToString();
        }

        void SetCreateRuns(int n)
        {
            createRuns = Mathf.Clamp(n, 1, MatchState.MaxRuns);
            runsValue.text = createRuns.ToString();
        }

        void SetVisibility(bool isPublic)
        {
            createPublic = isPublic;
            NeonUI.SetToggle(publicBtn, isPublic);
            NeonUI.SetToggle(privateBtn, !isPublic);
        }

        // =====================================================================
        // multiplayer menu (create / join)
        // =====================================================================

        Text onlineRankLine, onlineSeasonLine;

        void BuildOnline()
        {
            var s = NewScreen(ScreenId.Online);
            NeonUI.BackHeader(s, "MULTIPLAYER", () => Show(ScreenId.Main));
            // QUICK PLAY: straight into a public room that starts by itself (BACKLOG 6)
            var quick = NeonUI.Button(s, "QUICK PLAY", ButtonStyle.Primary, 22,
                NeonUI.Center, NeonUI.Center, new Vector2(-160, 40), new Vector2(300, 56));
            quick.onClick.AddListener(() => game.QuickPlay());
            // RANKED (BACKLOG 15): matched by rating, no bots, logged-in players only
            var ranked = NeonUI.Button(s, "RANKED", ButtonStyle.Secondary, 22,
                NeonUI.Center, NeonUI.Center, new Vector2(160, 40), new Vector2(300, 56));
            ranked.onClick.AddListener(() =>
            {
                if (!CloudSync.LoggedIn) { ShowChoice("Ranked is for logged-in players.", "LOG IN", "LATER", () => Show(ScreenId.Account)); return; }
                game.RankedPlay();
            });
            onlineRankLine = NeonUI.Label(s, "", NeonUI.Display, 12, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(160, 0), new Vector2(300, 18));
            onlineSeasonLine = NeonUI.Label(s, "", NeonUI.Body, 11, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(160, 92), new Vector2(320, 16));
            var create = NeonUI.Button(s, "CREATE ROOM", ButtonStyle.Ghost, 20,
                NeonUI.Center, NeonUI.Center, new Vector2(-160, -50), new Vector2(300, 50));
            create.onClick.AddListener(() => Show(ScreenId.Create));
            var join = NeonUI.Button(s, "JOIN ROOM", ButtonStyle.Ghost, 20,
                NeonUI.Center, NeonUI.Center, new Vector2(160, -50), new Vector2(300, 50));
            join.onClick.AddListener(() => Show(ScreenId.Join));
            NeonUI.Label(s, "QUICK PLAY: join anyone.  ·  RANKED: players of your rating, no bots.  ·  Rooms: friends with a code.", NeonUI.Body, 13, NeonUI.Muted,
                TextAnchor.MiddleCenter, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 16), new Vector2(760, 20));
        }

        // =====================================================================
        // practice: full track or the 1 km sprint
        // =====================================================================

        bool practiceSprint;
        int practiceMode;

        void BuildPracticeSetup()
        {
            var s = NewScreen(ScreenId.PracticeSetup);
            NeonUI.BackHeader(s, "PRACTICE", () => Show(ScreenId.Main));
            // pick a mode, then its map, then START
            NeonUI.Label(s, "MODE", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.Center, NeonUI.Center, new Vector2(-230, 70), new Vector2(100, 20));
            ModeButton(s, NeonUI.Center, new Vector2(0, 70), new Vector2(340, 50), () => practiceMode, v => { practiceMode = v; practiceSprint = SprintMaps(v); }, null, true);
            NeonUI.Label(s, "MAP", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.Center, NeonUI.Center, new Vector2(-230, 10), new Vector2(100, 20));
            MapButton(s, NeonUI.Center, new Vector2(0, 10), new Vector2(340, 50), () => practiceSprint, null, null, true);
            var start = NeonUI.Button(s, "START", ButtonStyle.Primary, 20,
                NeonUI.Center, NeonUI.Center, new Vector2(0, -66), new Vector2(340, 60));
            start.onClick.AddListener(() => game.StartPractice(practiceMode));
            NeonUI.Label(s, "Full track: as far as you can.  ·  Sprint / Galaxy Run: the flat straight - your best time counts.", NeonUI.Body, 13, NeonUI.Muted,
                TextAnchor.MiddleCenter, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 16), new Vector2(760, 20));
        }

        // =====================================================================
        // bot match setup
        // =====================================================================

        Text botCountValue, botRunsValue, botDiffValue;
        CanvasGroup botDiffRow;   // greyed out for a sprint: there every bot plays by the same rules
        int botCount = 5, botRuns = 3, botDiff = 1;
        bool botSprint;
        int botMode;
        static readonly string[] DiffNames = { "EASY", "NORMAL", "HARD" };
        static readonly Color[] DiffColors = { NeonUI.Lime, NeonUI.Yellow, NeonUI.Magenta };

        void BuildBotSetup()
        {
            var s = NewScreen(ScreenId.BotSetup);
            NeonUI.BackHeader(s, "BOT MATCH", () => Show(ScreenId.Main));

            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            // left, under the header: clear of START in the corner even when a notch narrows the screen
            NeonUI.Place(card, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -78), new Vector2(420, 262));
            // the difficulty row lives in its own group, so a sprint can grey it out
            var diffRow = NeonUI.Node("DifficultyRow", card);
            NeonUI.Stretch(diffRow);
            botDiffRow = diffRow.gameObject.AddComponent<CanvasGroup>();
            // MODE first, then its MAP; the difficulty last, since a sprint greys it out
            string[] labels = { "BOTS", "RUNS", "MODE", "MAP", "DIFFICULTY" };
            for (int i = 0; i < labels.Length; i++)
            {
                float y = -10 - i * 50;
                NeonUI.Label(i == 4 ? diffRow : card, labels[i], NeonUI.Display, 15, NeonUI.Muted, TextAnchor.MiddleLeft,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, y - 12), new Vector2(150, 24));
            }
            botCountValue = NeonUI.Stepper(card, new Vector2(160, -10), 236, d => SetBotCount(botCount + d));
            botRunsValue = NeonUI.Stepper(card, new Vector2(160, -60), 236, d => SetBotRuns(botRuns + d));
            ModeButton(card, NeonUI.TopLeft, new Vector2(160, -112), new Vector2(236, 44), () => botMode, SetBotMode);
            MapButton(card, NeonUI.TopLeft, new Vector2(160, -162), new Vector2(236, 44), () => botSprint);
            botDiffValue = NeonUI.Stepper(diffRow, new Vector2(160, -210), 236, d => SetBotDifficulty(botDiff + d));

            NeonUI.Label(s, "Same rules and points as multiplayer  ·  bots play offline on this device", NeonUI.Body, 13, NeonUI.Muted,
                TextAnchor.MiddleLeft, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(24, 8), new Vector2(470, 20));
            var start = NeonUI.Button(s, "START", ButtonStyle.Primary, 20,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 14), new Vector2(180, 48));
            start.onClick.AddListener(() => game.StartBotMatch(botCount, botRuns, (BotDifficulty)botDiff, botMode));

        }

        void SetBotCount(int n)
        {
            botCount = Mathf.Clamp(n, 1, BotMatch.MaxBots);
            botCountValue.text = botCount.ToString();
        }

        void SetBotRuns(int n)
        {
            botRuns = Mathf.Clamp(n, 1, MatchState.MaxRuns);
            botRunsValue.text = botRuns.ToString();
        }

        void SetBotSprint(bool sprint) { SetBotMode(sprint ? MultiplayerGame.ModeSprint : MultiplayerGame.ModeFull); }

        void SetBotMode(int mode)
        {
            botMode = mode;
            botSprint = SprintMaps(mode);
            RefreshMapButtons();
            // a sprint has no difficulty: every bot plays by the same rules (BotMatch); the marathon has one (how
            // well bots catch the boxes and time their SPEED BOOST)
            bool same = mode != MultiplayerGame.ModeFull;   // sprint + marathon: every bot alike
            botDiffRow.interactable = !same;
            botDiffRow.alpha = same ? 0.4f : 1f;
            SetBotDifficulty(botDiff);
        }

        void SetBotDifficulty(int n)
        {
            botDiff = Mathf.Clamp(n, 0, 2);
            bool same = botMode != MultiplayerGame.ModeFull;
            botDiffValue.text = same ? "SAME FOR ALL" : DiffNames[botDiff];
            botDiffValue.color = same ? NeonUI.Muted : DiffColors[botDiff];
            botDiffValue.fontSize = same ? 15 : 22;
        }
    }
}
