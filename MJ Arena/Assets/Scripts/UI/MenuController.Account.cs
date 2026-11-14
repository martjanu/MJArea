using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Optional account (CloudSync, BACKLOG item 1): the ACCOUNT card on the Settings screen (who is logged in,
    // SIGN UP / LOG IN or LOG OUT, a gentle note that guest progress lives only on this device), the ACCOUNT screen
    // with username + password, and the "which progress to keep" question when logging in on a device with more
    // guest progress than the account has.
    public partial class MenuController
    {
        Text accountTitle, accountNote;
        Button accountOpen, accountLogOut, accountDelete;
        InputField accountUser, accountPass;
        Button accountLogIn, accountSignUp, accountGoogle;
        Text accountMessage;
        RectTransform keepPopup;
        System.Action<bool> keepAnswer;
        int shownAccountKey = int.MinValue;

        /// <summary>The card under NICKNAME and SOUND on the Settings screen.</summary>
        void BuildAccountCard(RectTransform s)
        {
            var card = NeonUI.Box(s, "AccountCard", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, new Vector2(0, -96), new Vector2(682, 64));
            accountTitle = NeonUI.Label(card, "", NeonUI.Display, 15, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -10), new Vector2(460, 22));
            accountNote = NeonUI.Label(card, "", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -32), new Vector2(390, 20));   // (room for DELETE + LOG OUT)
            accountOpen = NeonUI.Button(card, "SIGN UP / LOG IN", ButtonStyle.Secondary, 15,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-12, 0), new Vector2(180, 44));
            accountOpen.onClick.AddListener(() => Show(ScreenId.Account));
            accountLogOut = NeonUI.Button(card, "LOG OUT", ButtonStyle.Ghost, 15,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-12, 0), new Vector2(140, 44), Sfx.Back);
            accountLogOut.onClick.AddListener(() => { if (CloudSync.Instance != null) CloudSync.Instance.LogOut(); });
            // Google Play: an account made in the game can be deleted in the game (asked twice: it can't be undone)
            accountDelete = NeonUI.Button(card, "DELETE", ButtonStyle.Ghost, 13,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-160, 0), new Vector2(100, 44), Sfx.Back);
            accountDelete.onClick.AddListener(() =>
                ShowChoice("DELETE YOUR ACCOUNT?\nIts online progress, friends and chats are deleted for good.", "DELETE", "KEEP", () =>
                    ShowChoice("ARE YOU SURE?\nThis can't be undone.", "YES, DELETE", "NO", () =>
                    {
                        if (CloudSync.Instance != null) CloudSync.Instance.DeleteAccount();
                    })));

            CloudSync.Synced += OnCloudSynced;
            CloudSync.AskWhichToKeep = AskWhichToKeep;
        }

        void BuildAccount()
        {
            var s = NewScreen(ScreenId.Account);
            NeonUI.BackHeader(s, "ACCOUNT", () => Show(ScreenId.Settings));

            var card = NeonUI.Box(s, "Card", NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -72), new Vector2(560, 228));
            NeonUI.Label(card, "USERNAME", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -16), new Vector2(240, 20));
            accountUser = NeonUI.Input(card, "Username", 20, NeonUI.BodyBold, 18, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -40), new Vector2(248, 48));
            NeonUI.Label(card, "PASSWORD", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(288, -16), new Vector2(240, 20));
            accountPass = NeonUI.Input(card, "Password", 30, NeonUI.BodyBold, 18, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(288, -40), new Vector2(248, 48));
            accountPass.contentType = InputField.ContentType.Password;
            accountPass.ForceLabelUpdate();

            NeonUI.Label(card, "New here? Pick a username and a password (8+ characters with A-Z, a-z, 0-9 and a symbol), then SIGN UP: "
                + "everything you have on this device goes into the new account.", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.UpperLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -100), new Vector2(512, 40));
            accountMessage = NeonUI.Label(card, "", NeonUI.BodyBold, 14, NeonUI.Yellow, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -144), new Vector2(512, 22));

            accountSignUp = NeonUI.Button(card, "SIGN UP", ButtonStyle.Secondary, 17,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(24, 14), new Vector2(248, 46));
            accountSignUp.onClick.AddListener(() => { if (CloudSync.Instance != null) CloudSync.Instance.SignUp(accountUser.text, accountPass.text); });
            accountLogIn = NeonUI.Button(card, "LOG IN", ButtonStyle.Primary, 17,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 14), new Vector2(248, 46));
            accountLogIn.onClick.AddListener(() => { if (CloudSync.Instance != null) CloudSync.Instance.LogIn(accountUser.text, accountPass.text); });

            // Google: no password to remember; a new Google player gets this device's progress too
            // (on iPhone / iPad the same spot is Sign in with Apple)
            bool apple = AppleSignIn.Available;
            accountGoogle = NeonUI.Button(s, apple ? "SIGN IN WITH APPLE" : "SIGN IN WITH GOOGLE", ButtonStyle.Ghost, 16,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -310), new Vector2(300, 42));
            accountGoogle.onClick.AddListener(() =>
            {
                if (CloudSync.Instance == null) return;
                if (apple) CloudSync.Instance.SignInWithApple(); else CloudSync.Instance.SignInWithGoogle();
            });
            accountGoogle.gameObject.SetActive(GoogleSignIn.Available || apple);

            NeonUI.Label(s, "Optional. Your account only stores your game progress (name, styles, records, XP).", NeonUI.Body, 13, NeonUI.Muted,
                TextAnchor.MiddleCenter, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 12), new Vector2(760, 20));

            BuildKeepPopup();
        }

        void BuildKeepPopup()
        {
            keepPopup = NeonUI.Node("KeepPopup", root);
            NeonUI.Stretch(keepPopup);
            var dim = NeonUI.Img(keepPopup, "Dim", null, NeonUI.Alpha(Color.black, 0.7f), false);
            NeonUI.FullScreen(dim.rectTransform);
            dim.raycastTarget = true;
            var card = NeonUI.Box(keepPopup, "Card", NeonUI.Surface, NeonUI.Cyan, 0.25f);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(520, 190));
            NeonUI.Label(card, "WHICH PROGRESS?", NeonUI.Display, 20, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -18), new Vector2(480, 26));
            NeonUI.Label(card, "This device has more progress than your account.\nKeep it (it replaces the account's), or load the account's?",
                NeonUI.Body, 15, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -54), new Vector2(480, 48));
            var keep = NeonUI.Button(card, "KEEP THIS DEVICE'S", ButtonStyle.Primary, 15,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(20, 18), new Vector2(230, 46));
            keep.onClick.AddListener(() => AnswerKeep(true));
            var load = NeonUI.Button(card, "LOAD ACCOUNT'S", ButtonStyle.Secondary, 15,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-20, 18), new Vector2(230, 46));
            load.onClick.AddListener(() => AnswerKeep(false));
            keepPopup.gameObject.SetActive(false);
        }

        void AskWhichToKeep(System.Action<bool> answer)
        {
            keepAnswer = answer;
            keepPopup.gameObject.SetActive(true);
            keepPopup.SetAsLastSibling();
        }

        void AnswerKeep(bool keepDevice)
        {
            keepPopup.gameObject.SetActive(false);
            var a = keepAnswer;
            keepAnswer = null;
            if (a != null) a(keepDevice);
        }

        /// <summary>A save came down from the account (or went up): show its name and level.</summary>
        void OnCloudSynced()
        {
            if (current == ScreenId.Main) Show(ScreenId.Main);
            if (current == ScreenId.Settings) settingsNick.text = MJArena.Net.MultiplayerGame.LocalNick;
        }

        /// <summary>Settings screen, every frame: the ACCOUNT card follows CloudSync.</summary>
        void UpdateAccountCard()
        {
            var st = CloudSync.Status;
            int key = (int)st * 7919 + CloudSync.Username.GetHashCode() * 31 + CloudSync.Message.GetHashCode();
            if (key == shownAccountKey) return;
            shownAccountKey = key;
            bool loggedIn = st == CloudSync.State.LoggedIn;
            NeonUI.SetShown(accountLogOut, loggedIn);
            NeonUI.SetShown(accountDelete, loggedIn);
            NeonUI.SetShown(accountOpen, st == CloudSync.State.Guest || st == CloudSync.State.Busy);
            NeonUI.SetEnabled(accountOpen, st == CloudSync.State.Guest);
            if (loggedIn)
            {
                accountTitle.text = "LOGGED IN AS " + CloudSync.Username.ToUpperInvariant();
                accountNote.text = CloudSync.Message.Length > 0 ? CloudSync.Message : "Your progress is saved online and follows you to any device.";
            }
            else if (st == CloudSync.State.Unavailable)
            {
                accountTitle.text = "ACCOUNT";
                accountNote.text = "Accounts are unavailable right now. Your progress is saved on this device.";
            }
            else
            {
                accountTitle.text = st == CloudSync.State.Starting || st == CloudSync.State.Busy ? "ACCOUNT  ·  ONE MOMENT..." : "PLAYING AS A GUEST";
                accountNote.text = CloudSync.Message.Length > 0 ? CloudSync.Message
                    : "Progress lives only on this device. An account keeps it safe (optional).";
            }
        }

        /// <summary>ACCOUNT screen, every frame: the message line, buttons while busy, back to Settings once logged in.</summary>
        void UpdateAccount()
        {
            var st = CloudSync.Status;
            if (st == CloudSync.State.LoggedIn && !keepPopup.gameObject.activeSelf)
            {
                accountPass.text = "";
                Show(ScreenId.Settings);
                return;
            }
            NeonUI.SetText(accountMessage, st == CloudSync.State.Unavailable ? "Accounts are unavailable right now." : CloudSync.Message);
            bool idle = st == CloudSync.State.Guest;
            NeonUI.SetEnabled(accountLogIn, idle);
            NeonUI.SetEnabled(accountSignUp, idle);
            NeonUI.SetEnabled(accountGoogle, idle);
            if (idle && EnterPressed()) accountLogIn.onClick.Invoke();
        }
    }
}
