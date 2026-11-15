using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // XP and level on screen (docs/design/XP_PLAN.md): the "+X XP" strip with a filling bar in the results card's top-left
    // corner (LEVEL UP! when it happens) and the level badge + bar next to the nickname chip on the main menu.
    public partial class MenuController
    {
        const float XpBarW = 130f, MenuBarW = 150f, XpFillSeconds = 1.2f;

        Text resultsXp;
        Image resultsXpFill;
        RectTransform resultsXpBar;
        int shownXpKey = int.MinValue;

        Text menuLevel, menuXp, menuCoins, resultsCoins;
        Image menuXpFill;

        /// <summary>A thin bar: dark track + fill anchored left, width set by SetBar.</summary>
        static Image XpBar(RectTransform parent, Vector2 anchor, Vector2 pos, float width, out RectTransform track)
        {
            var bg = NeonUI.Img(parent, "XpBar", NeonUI.Fill, NeonUI.Alpha(NeonUI.Border, 0.9f), true);
            track = bg.rectTransform;
            NeonUI.Place(track, anchor, anchor, pos, new Vector2(width, 6));
            var fill = NeonUI.Img(track, "Fill", NeonUI.Fill, NeonUI.Lime, true);
            NeonUI.Place(fill.rectTransform, NeonUI.MidLeft, NeonUI.MidLeft, Vector2.zero, new Vector2(0, 6));
            return fill;
        }

        static void SetBar(Image fill, float width, float fraction)
        {
            // a sliced sprite narrower than its corners looks broken: hide the fill until it has some length
            float w = Mathf.Clamp01(fraction) * width;
            fill.enabled = w >= 4f;
            fill.rectTransform.sizeDelta = new Vector2(w, 6);
        }

        void BuildResultsXp(RectTransform card)
        {
            // bottom-left corner, beside the NEXT button / countdown: the header has no room next to long titles
            resultsXp = NeonUI.Label(card, "", NeonUI.BodyBold, 12, NeonUI.Lime, TextAnchor.LowerLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(14, 22), new Vector2(160, 32));
            resultsXpFill = XpBar(card, NeonUI.BottomLeft, new Vector2(14, 12), XpBarW, out resultsXpBar);
            // the coins this match brought so far (Economy), right of the XP bar
            resultsCoins = NeonUI.Label(card, "", NeonUI.BodyBold, 12, NeonUI.Yellow, TextAnchor.LowerLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(XpBarW + 22, 8), new Vector2(120, 16));
        }

        /// <summary>Every frame while the results card is open: the bar fills from the old total to the new one.</summary>
        void UpdateResultsXp()
        {
            int gain = XpAward.GainQuarters;
            bool on = XpAward.Given;
            NeonUI.SetShown(resultsXp, on);
            NeonUI.SetShown(resultsXpBar, on);
            NeonUI.SetShown(resultsCoins, on && CoinAward.Gain > 0);
            if (CoinAward.Gain > 0) NeonUI.SetText(resultsCoins, "+" + CoinAward.Gain + " COINS");
            if (!on) { shownXpKey = int.MinValue; return; }

            float t = Mathf.Clamp01((Time.unscaledTime - XpAward.At) / XpFillSeconds);
            t = 1f - (1f - t) * (1f - t);   // ease out
            int shownQuarters = XpAward.FromQuarters + Mathf.RoundToInt(gain * t);
            int level = PlayerLevel.LevelOf(shownQuarters);
            bool levelUp = level > PlayerLevel.LevelOf(XpAward.FromQuarters);
            SetBar(resultsXpFill, XpBarW, PlayerLevel.Fraction(shownQuarters));

            int key = gain * 1000 + level * 2 + (levelUp ? 1 : 0);
            key = key * 31 + XpAward.Detail.GetHashCode();
            if (key == shownXpKey) return;
            shownXpKey = key;
            string plus = "+" + PlayerLevel.Format(gain / 4f) + " XP";
            // two lines over the bar: the detail ("MATCH WIN") on top, then "+3.8 XP   LV 4" or "LEVEL UP!"
            string top = XpAward.Detail.Length > 0 ? XpAward.Detail + "\n" : "";
            resultsXp.text = top + plus + (levelUp ? "   LEVEL UP! LV " : "   LV ") + level;
            resultsXp.color = levelUp ? NeonUI.Yellow : NeonUI.Lime;
        }

        void BuildMenuLevel(RectTransform s)
        {
            var node = NeonUI.Node("Level", s);
            NeonUI.Place(node, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(186, -22), new Vector2(MenuBarW, 40));
            menuLevel = NeonUI.Label(node, "LEVEL 1", NeonUI.Display, 15, NeonUI.Lime, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, Vector2.zero, new Vector2(MenuBarW, 20));
            menuXp = NeonUI.Label(node, "", NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, Vector2.zero, new Vector2(MenuBarW, 20));
            RectTransform track;
            menuXpFill = XpBar(node, NeonUI.TopLeft, new Vector2(0, -26), MenuBarW, out track);
            menuCoins = NeonUI.Label(s, "", NeonUI.Display, 14, NeonUI.Yellow, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(186, -64), new Vector2(220, 18));
        }

        void RefreshMenuLevel()
        {
            int q = PlayerStats.Mine.xpQuarters;
            int level = PlayerLevel.LevelOf(q);
            menuLevel.text = "LEVEL " + level;
            menuXp.text = PlayerLevel.Format(PlayerLevel.IntoLevel(q)) + " / " + PlayerLevel.NeedFor(level) + " XP";
            SetBar(menuXpFill, MenuBarW, PlayerLevel.Fraction(q));
            // achievements reached in the last match (or earlier, before achievements existed)
            Economy.CheckAchievements();
            var w = Economy.Mine;
            int chests = w.chests + w.epicChests;
            menuCoins.text = w.coins + " COINS" + (chests > 0 ? "   ·   " + chests + (chests == 1 ? " CHEST" : " CHESTS") : "");
            MJArena.Net.MultiplayerGame.PendingAchievements = "";
            if (Economy.UnseenCount > 0)
            {
                // one achievement by name, several summed up (the list is in the SHOP)
                string head = Economy.UnseenCount == 1 ? "ACHIEVEMENT!\n" + Economy.UnseenTitle : Economy.UnseenCount + " ACHIEVEMENTS!";
                string gain = "+" + Economy.UnseenCoins + " COINS" + (Economy.UnseenChests > 0 ? "   +" + Economy.UnseenChests + (Economy.UnseenChests == 1 ? " CHEST" : " CHESTS") : "");
                ShowPopup(head + "\n" + gain + "\nSee them in the SHOP");
                Economy.UnseenCount = 0; Economy.UnseenCoins = 0; Economy.UnseenChests = 0;
            }
        }
    }
}
