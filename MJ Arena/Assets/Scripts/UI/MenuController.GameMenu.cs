using MJArena.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Settings during a run (the gear next to the X in the match / practice HUD): volumes, vibration, glow,
    // RESUME and LEAVE. Practice and bot matches wait while it's open; an online run carries on.
    public partial class MenuController
    {
        RectTransform gameMenu;
        Text gmMusic, gmSfx, gmPausedNote;
        Button gmVibration, gmGlow;

        /// <summary>The gear button in a HUD, just left of the X.</summary>
        void AddGameMenuButton(RectTransform hud)
        {
            var gear = NeonUI.IconButton(hud, "GameSettings", NeonUI.TopRight, NeonUI.TopRight, new Vector2(-68, -14), 40);
            NeonUI.IconGear(gear.transform, NeonUI.Muted);
            gear.onClick.AddListener(OpenGameMenu);
        }

        void BuildGameMenu()
        {
            gameMenu = NeonUI.Node("GameMenu", root);
            NeonUI.Stretch(gameMenu);
            var dim = NeonUI.Img(gameMenu, "Dim", null, NeonUI.Alpha(Color.black, 0.7f), false);
            NeonUI.FullScreen(dim.rectTransform);
            dim.raycastTarget = true;

            var card = NeonUI.Box(gameMenu, "Card", NeonUI.Surface, NeonUI.Cyan, 0.2f);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(420, 330));
            NeonUI.Label(card, "SETTINGS", NeonUI.Display, 22, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -16), new Vector2(200, 30));
            gmPausedNote = NeonUI.Label(card, "", NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -20), new Vector2(180, 20));

            gmMusic = NeonUI.Stepper(card, new Vector2(24, -56), 372, d => { AudioManager.MusicVolume = VolumeStep(AudioManager.MusicVolume + d * 0.1f); RefreshGameMenu(); });
            gmSfx = NeonUI.Stepper(card, new Vector2(24, -110), 372, d => { AudioManager.SfxVolume = VolumeStep(AudioManager.SfxVolume + d * 0.1f); RefreshGameMenu(); });
            gmMusic.fontSize = gmSfx.fontSize = 15;

            gmVibration = NeonUI.Button(card, "VIBRATION", ButtonStyle.Ghost, 14, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(24, -166), new Vector2(182, 44));
            gmVibration.onClick.AddListener(() => { GameSettings.Vibration = !GameSettings.Vibration; RefreshGameMenu(); });
            gmGlow = NeonUI.Button(card, "GLOW", ButtonStyle.Ghost, 14, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(214, -166), new Vector2(182, 44));
            gmGlow.onClick.AddListener(() => { GameSettings.Glow = !GameSettings.Glow; RefreshGameMenu(); });

            var leave = NeonUI.Button(card, "LEAVE", ButtonStyle.Ghost, 17, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(24, 22), new Vector2(150, 50), Sfx.Back);
            leave.onClick.AddListener(() => { CloseGameMenu(); game.Leave(); });
            var resume = NeonUI.Button(card, "RESUME", ButtonStyle.Primary, 18, NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 22), new Vector2(214, 50));
            resume.onClick.AddListener(CloseGameMenu);

            gameMenu.gameObject.SetActive(false);
        }

        /// <summary>Practice and bot matches can wait; an online run can't stop for one player.</summary>
        bool CanPause { get { return game.Status == MultiplayerGame.State.Practice || game.Status == MultiplayerGame.State.BotMatch; } }

        void OpenGameMenu()
        {
            gameMenu.gameObject.SetActive(true);
            gameMenu.SetAsLastSibling();
            GameSettings.Paused = CanPause;
            if (GameSettings.Paused) Time.timeScale = 0f;
            RefreshGameMenu();
        }

        void CloseGameMenu()
        {
            if (gameMenu == null || !gameMenu.gameObject.activeSelf) return;
            gameMenu.gameObject.SetActive(false);
            if (GameSettings.Paused)
            {
                GameSettings.Paused = false;
                Time.timeScale = 1f;   // a bot match sets its own speed again next frame
                if (game.runner != null) game.runner.ClearJumpBuffer();   // keys pressed while paused don't jump
            }
        }

        void RefreshGameMenu()
        {
            gmMusic.text = "MUSIC  " + Mathf.RoundToInt(AudioManager.MusicVolume * 100) + "%";
            gmSfx.text = "EFFECTS  " + Mathf.RoundToInt(AudioManager.SfxVolume * 100) + "%";
            NeonUI.SetText(gmVibration, "VIBRATION  " + (GameSettings.Vibration ? "ON" : "OFF"));
            NeonUI.SetToggle(gmVibration, GameSettings.Vibration);
            NeonUI.SetText(gmGlow, "GLOW  " + (GameSettings.Glow ? "ON" : "OFF"));
            NeonUI.SetToggle(gmGlow, GameSettings.Glow);
            NeonUI.SetText(gmPausedNote, GameSettings.Paused ? "PAUSED" : "Online: the run goes on");
        }

        /// <summary>The run ended or we left: never leave the game menu (or the pause) behind.</summary>
        void UpdateGameMenu()
        {
            if (gameMenu == null || !gameMenu.gameObject.activeSelf) return;
            bool inRun = current == ScreenId.Match || current == ScreenId.Practice;
            if (!inRun) CloseGameMenu();
        }
    }
}
