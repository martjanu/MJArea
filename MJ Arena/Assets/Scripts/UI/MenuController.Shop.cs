using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // SHOP screen (BACKLOG 3 + 14): CHEST (buy 150 / open), COIN PACKS (real money: Google Play Billing, CoinStore),
    // ACHIEVEMENTS with progress. Styles themselves are bought in CUSTOMIZE (tap a locked style's box).
    public partial class MenuController
    {
        Text shopCoins, shopChestInfo, shopAchievements;
        Button shopBuyChest, shopOpenChest;
        readonly List<Button> shopPackButtons = new List<Button>();
        string pendingShopNote;

        const float ShopCardW = 236f, ShopCardH = 268f;

        void BuildShop()
        {
            var s = NewScreen(ScreenId.Shop);
            NeonUI.BackHeader(s, "SHOP", () => Show(ScreenId.Main));
            shopCoins = NeonUI.Label(s, "", NeonUI.Display, 18, NeonUI.Yellow, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -22), new Vector2(180, 26));
            // every style, as icons, with the locked ones first: buying happens there
            var browse = NeonUI.Button(s, "BROWSE STYLES", ButtonStyle.Primary, 14, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-214, -16), new Vector2(170, 38));
            browse.onClick.AddListener(OpenCustomizeLocked);
            NeonUI.GlowText(shopCoins, NeonUI.Yellow);

            // CHEST
            var chest = StatCard(s, "CHEST", NeonUI.Magenta, -(ShopCardW + 10f));
            string odds = "";
            for (int i = 0; i < Economy.ChestOdds.Length; i++)
                odds += Rarities.Name((Rarity)i) + "  " + (Economy.ChestOdds[i] / 10f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " %\n";
            NeonUI.Label(chest, "A random style:\n" + odds + "Duplicate = half its price back", NeonUI.Body, 12, NeonUI.Muted, TextAnchor.UpperLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(20, -48), new Vector2(ShopCardW - 40, 120));
            shopChestInfo = NeonUI.Label(chest, "", NeonUI.BodyBold, 14, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(20, -168), new Vector2(ShopCardW - 40, 20));
            shopBuyChest = NeonUI.Button(chest, "BUY  " + Economy.ChestPrice, ButtonStyle.Secondary, 14,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(16, 14), new Vector2(98, 40));
            shopBuyChest.onClick.AddListener(() =>
            {
                if (!Economy.BuyChest()) ShowPopup("NOT ENOUGH COINS\nA CHEST costs " + Economy.ChestPrice + " coins.");
                RefreshShop();
            });
            shopOpenChest = NeonUI.Button(chest, "OPEN", ButtonStyle.Primary, 14,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-16, 14), new Vector2(98, 40));
            shopOpenChest.onClick.AddListener(OpenChest);

            // COIN PACKS: Google Play Billing (CoinStore); the price is the store's own, in the player's currency
            var packs = StatCard(s, "COINS", NeonUI.Yellow, 0f);
            for (int i = 0; i < CoinStore.Packs.Length; i++)
            {
                float y = -58f - i * 62f;
                NeonUI.Label(packs, CoinStore.Packs[i].coins + " COINS", NeonUI.Display, 15, NeonUI.Yellow, TextAnchor.MiddleLeft,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(20, y), new Vector2(110, 40));
                var buy = NeonUI.Button(packs, CoinStore.PriceOf(i), ButtonStyle.Ghost, 13,
                    NeonUI.TopRight, NeonUI.TopRight, new Vector2(-16, y), new Vector2(96, 40));
                int pack = i;
                buy.onClick.AddListener(() =>
                {
                    string why;
                    if (!CoinStore.Buy(pack, out why)) ShowPopup(why);
                });
                shopPackButtons.Add(buy);
            }
            CoinStore.Changed += () => { if (current == ScreenId.Shop) RefreshShop(); };
            CoinStore.Finished += (coins, note) => { if (note.Length > 0) pendingShopNote = note; if (current == ScreenId.Shop) RefreshShop(); };

            // ACHIEVEMENTS
            var ach = StatCard(s, "ACHIEVEMENTS", NeonUI.Lime, ShopCardW + 10f);
            shopAchievements = NeonUI.Label(ach, "", NeonUI.Body, 11, NeonUI.TextColor, TextAnchor.UpperLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(16, -46), new Vector2(ShopCardW - 28, 214));
            shopAchievements.supportRichText = true;

            NeonUI.Label(s, "Coins: race places, match wins, level-ups and achievements. Styles are bought in CUSTOMIZE.", NeonUI.Body, 13, NeonUI.Muted,
                TextAnchor.MiddleCenter, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 12), new Vector2(780, 20));
        }

        void RefreshShop()
        {
            for (int i = 0; i < shopPackButtons.Count; i++)
            {
                NeonUI.SetText(shopPackButtons[i], CoinStore.Busy ? "..." : CoinStore.PriceOf(i));
                NeonUI.SetEnabled(shopPackButtons[i], !CoinStore.Busy);
            }
            if (pendingShopNote != null && !popup.gameObject.activeSelf) { string n = pendingShopNote; pendingShopNote = null; ShowPopup(n); }
            var w = Economy.Mine;
            NeonUI.SetText(shopCoins, w.coins + " COINS");
            int all = w.chests + w.epicChests;
            NeonUI.SetText(shopChestInfo, all > 0 ? "Unopened: " + all + (w.epicChests > 0 ? "  (" + w.epicChests + " EPIC+)" : "") : "No chests yet");
            NeonUI.SetEnabled(shopOpenChest, all > 0);
            NeonUI.SetText(shopOpenChest, all > 0 ? "OPEN (" + all + ")" : "OPEN");
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var p = PlayerStats.Mine;
            var sb = new System.Text.StringBuilder();
            foreach (var a in Economy.Achievements)
            {
                bool done = Economy.Done(a.id);
                float have = Mathf.Min(a.progress(p), a.goal);
                string reward = "+" + a.coins + (a.chests > 0 ? " +" + a.chests + "C" : "");
                if (done) sb.Append("<color=#8CFF4D>DONE  ").Append(a.title).Append("</color>\n");
                else sb.Append(a.title).Append("  <color=#8A93B8>").Append(Mathf.FloorToInt(have).ToString(inv)).Append("/")
                       .Append(a.goal.ToString("0", inv)).Append("  ").Append(reward).Append("</color>\n");
            }
            NeonUI.SetText(shopAchievements, sb.ToString());
        }

        void OpenChest()
        {
            ChestPrize prize;
            if (!Economy.OpenChest(out prize)) { RefreshShop(); return; }
            string name = Cosmetics.StyleName(prize.slot, prize.style);
            string col = ColorUtility.ToHtmlStringRGB(Rarities.ColorOf(prize.rarity, Time.unscaledTime));
            string msg = "<color=#" + col + ">" + Rarities.Name(prize.rarity) + "</color>\n<color=#" + col + ">" + name + "</color>  ("
                       + Cosmetics.SlotTitle(prize.slot) + ")\n"
                       + (prize.duplicate ? "DUPLICATE  +" + prize.refund + " COINS" : "NEW! Wear it in CUSTOMIZE");
            AudioManager.Play(prize.duplicate ? Sfx.Click : Sfx.Winner);
            ShowPopup(msg);
            RefreshShop();
        }
    }
}
