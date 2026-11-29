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

            // ACHIEVEMENTS: one icon tile each (lime = done; a bar shows how far you are); tap one for its details
            var ach = StatCard(s, "ACHIEVEMENTS", NeonUI.Lime, ShopCardW + 10f);
            for (int i = 0; i < Economy.Achievements.Length; i++)
            {
                int col = i % AchCols, row = i / AchCols;
                var tile = NeonUI.Button(ach, "", ButtonStyle.Ghost, 10, NeonUI.TopLeft, NeonUI.TopLeft,
                    new Vector2(16 + col * (AchTile + AchGap), -46 - row * (AchTile + AchGap)), new Vector2(AchTile, AchTile));
                var gNode = NeonUI.Node("Glyph", tile.transform);
                NeonUI.Stretch(gNode, 9, 9, 7, 11);
                gNode.gameObject.AddComponent<CanvasRenderer>();   // code-made graphics draw nothing without it
                var glyph = gNode.gameObject.AddComponent<UIGlyph>();
                glyph.raycastTarget = false;
                var goal = NeonUI.Label(tile.transform, "", NeonUI.BodyBold, 9, NeonUI.Muted, TextAnchor.LowerRight,
                    NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-4, 5), new Vector2(40, 12));
                goal.raycastTarget = false;
                var barBack = NeonUI.Img(tile.transform, "BarBack", null, NeonUI.Alpha(NeonUI.Border, 0.9f), false);
                NeonUI.Place(barBack.rectTransform, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(6, 3), new Vector2(AchTile - 12, 3));
                var bar = NeonUI.Img(tile.transform, "Bar", null, NeonUI.Cyan, false);
                NeonUI.Place(bar.rectTransform, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(6, 3), new Vector2(0, 3));
                int index = i;
                tile.onClick.AddListener(() => { achSelected = index; RefreshShop(); });
                achTiles.Add(new AchTileUI { box = tile.GetComponent<NeonBox>(), rt = (RectTransform)tile.transform, glyph = glyph, goal = goal, bar = bar });
            }
            int rows = (Economy.Achievements.Length + AchCols - 1) / AchCols;
            shopAchievements = NeonUI.Label(ach, "", NeonUI.Body, 12, NeonUI.TextColor, TextAnchor.UpperLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(16, -46 - rows * (AchTile + AchGap) - 2), new Vector2(ShopCardW - 28, 48));
            shopAchievements.supportRichText = true;

            BuildChestReel(s);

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
            // nothing picked yet: the first one not done (or the last one)
            if (achSelected < 0)
            {
                achSelected = Economy.Achievements.Length - 1;
                for (int i = 0; i < Economy.Achievements.Length; i++) if (!Economy.Done(Economy.Achievements[i].id)) { achSelected = i; break; }
            }
            for (int i = 0; i < Economy.Achievements.Length && i < achTiles.Count; i++)
            {
                var a = Economy.Achievements[i];
                var t = achTiles[i];
                bool done = Economy.Done(a.id), picked = i == achSelected;
                float frac = done ? 1f : Mathf.Clamp01(a.progress(p) / a.goal);
                Color c = done ? NeonUI.Lime : (frac > 0f ? NeonUI.TextColor : NeonUI.Muted);
                t.glyph.Set(a.icon, done ? NeonUI.Lime : NeonUI.Alpha(c, frac > 0f ? 0.9f : 0.55f));
                NeonUI.SetBoxColors(t.rt, done ? NeonUI.Alpha(NeonUI.Lime, 0.12f) : NeonUI.Chip,
                    picked ? NeonUI.Cyan : (done ? NeonUI.Alpha(NeonUI.Lime, 0.8f) : NeonUI.Border), picked || done ? 0.35f : 0f);
                NeonUI.SetText(t.goal, done ? "" : ShortGoal(a.goal));
                t.bar.rectTransform.sizeDelta = new Vector2((AchTile - 12) * frac, 3);
                t.bar.color = done ? NeonUI.Lime : NeonUI.Cyan;
            }
            var sel = Economy.Achievements[Mathf.Clamp(achSelected, 0, Economy.Achievements.Length - 1)];
            bool selDone = Economy.Done(sel.id);
            float selHave = Mathf.Min(sel.progress(p), sel.goal);
            string reward = "+" + sel.coins + " coins" + (sel.chests > 0 ? "  +" + sel.chests + (sel.chests == 1 ? " chest" : " chests") : "");
            NeonUI.SetText(shopAchievements, "<b>" + sel.title.ToUpperInvariant() + "</b>\n"
                + (selDone ? "<color=#8CFF4D>DONE</color>  <color=#8A93B8>" + reward + "</color>"
                           : "<color=#22E5FF>" + Mathf.FloorToInt(selHave).ToString(inv) + " / " + sel.goal.ToString("0", inv) + "</color>  <color=#8A93B8>" + reward + "</color>"));
        }

        // ---------- achievement tiles ----------

        class AchTileUI { public NeonBox box; public RectTransform rt; public UIGlyph glyph; public Text goal; public Image bar; }
        readonly List<AchTileUI> achTiles = new List<AchTileUI>();
        int achSelected = -1;
        const int AchCols = 4;
        const float AchTile = 48f, AchGap = 5f;

        /// <summary>The goal in the tile's corner: 10, 100, 1K.</summary>
        static string ShortGoal(float goal) { return goal >= 1000f ? (goal / 1000f).ToString("0") + "K" : goal.ToString("0"); }

        // ---------- CHEST opening reel ----------
        // A strip of style tiles slides past a centre marker, slows down and stops on the prize (the prize is already
        // yours when it starts: the reel is only a show; tap to skip it). Fillers are drawn by the real chest odds.

        RectTransform chestOverlay, chestStrip;
        Text chestReelTitle, chestReelResult;
        readonly List<RectTransform> chestTiles = new List<RectTransform>();
        readonly List<UIItemIcon> chestIcons = new List<UIItemIcon>();
        readonly List<Image> chestStrips = new List<Image>();
        float chestAge = -1f, chestTarget, chestLanded = -1f;
        int chestTick = -1;
        ChestPrize chestPrize;
        const int ChestTiles = 44, ChestWinner = 37;
        const float ChestTileW = 92f, ChestTileH = 108f, ChestStep = 100f, ChestView = 700f, ChestSpinSeconds = 4.6f, ChestHoldSeconds = 1.1f;

        void BuildChestReel(RectTransform shop)
        {
            chestOverlay = NeonUI.Node("ChestReel", shop);
            NeonUI.Stretch(chestOverlay, -NeonUI.Bleed, -NeonUI.Bleed, -NeonUI.Bleed, -NeonUI.Bleed);
            var dim = NeonUI.Img(chestOverlay, "Dim", null, NeonUI.Alpha(NeonUI.Bg, 0.94f), false);
            NeonUI.Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var skip = dim.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(SkipChestReel);

            chestReelTitle = NeonUI.Label(chestOverlay, "OPENING CHEST", NeonUI.Display, 22, NeonUI.Magenta, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, 104), new Vector2(600, 30));
            NeonUI.GlowText(chestReelTitle, NeonUI.Magenta);

            var frame = NeonUI.Box(chestOverlay, "Window", NeonUI.Alpha(NeonUI.Surface, 0.95f), NeonUI.Border, 0.25f, NeonUI.Magenta);
            NeonUI.Place(frame, NeonUI.Center, NeonUI.Center, new Vector2(0, 6), new Vector2(ChestView + 16, ChestTileH + 24));
            foreach (var g in frame.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            var view = NeonUI.Node("View", frame);
            NeonUI.Stretch(view, 8, 8, 12, 12);
            view.gameObject.AddComponent<RectMask2D>();
            chestStrip = NeonUI.Node("Strip", view);
            chestStrip.anchorMin = chestStrip.anchorMax = new Vector2(0f, 0.5f);
            chestStrip.pivot = new Vector2(0f, 0.5f);
            chestStrip.sizeDelta = new Vector2(ChestTiles * ChestStep, ChestTileH);
            for (int i = 0; i < ChestTiles; i++)
            {
                var tile = NeonUI.Box(chestStrip, "Item", NeonUI.Chip, NeonUI.Border);
                NeonUI.Place(tile, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(ChestStep * 0.5f + i * ChestStep, 0f), new Vector2(ChestTileW, ChestTileH));
                foreach (var g in tile.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
                var icon = ItemIcon(tile, 10f);
                var strip = NeonUI.Img(tile, "Rarity", null, NeonUI.Muted, false);
                NeonUI.Place(strip.rectTransform, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 4), new Vector2(ChestTileW - 14, 4));
                strip.raycastTarget = false;
                chestTiles.Add(tile); chestIcons.Add(icon); chestStrips.Add(strip);
            }
            // the centre marker: a yellow line through the window with a notch above and below
            var marker = NeonUI.Img(frame, "Marker", null, NeonUI.Alpha(NeonUI.Yellow, 0.9f), false);
            NeonUI.Place(marker.rectTransform, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(3, ChestTileH + 30));
            marker.raycastTarget = false;
            chestReelResult = NeonUI.Label(chestOverlay, "", NeonUI.Display, 18, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, -90), new Vector2(700, 26));
            NeonUI.Label(chestOverlay, "Tap to skip", NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, -118), new Vector2(300, 18)).raycastTarget = false;
            chestOverlay.gameObject.SetActive(false);
        }

        void OpenChest()
        {
            if (chestAge >= 0f) return;   // one reel at a time
            bool epic = Economy.Mine.epicChests > 0;
            ChestPrize prize;
            if (!Economy.OpenChest(out prize)) { RefreshShop(); return; }
            StartChestReel(prize, epic);
        }

        /// <summary>Shows the reel for a prize already given (separate from OpenChest so it can be shown on its own).</summary>
        void StartChestReel(ChestPrize prize, bool epic)
        {
            chestPrize = prize;
            // fill the strip: random styles by the chest's own odds, the prize at the stopping place
            for (int i = 0; i < ChestTiles; i++)
            {
                CosmeticSlot slot; int style; Rarity r;
                if (i == ChestWinner) { slot = prize.slot; style = prize.style; r = prize.rarity; }
                else
                {
                    r = Economy.RollRarity(epic);
                    KeyValuePair<CosmeticSlot, int> pick;
                    if (!Economy.RandomStyle(r, out pick)) { r = prize.rarity; pick = new KeyValuePair<CosmeticSlot, int>(prize.slot, prize.style); }
                    slot = pick.Key; style = pick.Value;
                }
                chestIcons[i].Set(slot, style, false);
                Color rc = Rarities.ColorOf(r, 0f);
                chestStrips[i].color = rc;
                NeonUI.SetBoxColors(chestTiles[i], NeonUI.Chip, NeonUI.Alpha(rc, 0.75f), 0f);
                chestTiles[i].localScale = Vector3.one;
            }
            // stop with the prize under the marker - not always dead centre, so it doesn't look staged
            float jitter = Random.Range(-0.38f, 0.38f) * ChestTileW;
            chestTarget = ChestStep * 0.5f + ChestWinner * ChestStep - ChestView * 0.5f + jitter;
            chestStrip.anchoredPosition = Vector2.zero;
            chestAge = 0f; chestLanded = -1f; chestTick = -1;
            NeonUI.SetText(chestReelTitle, epic ? "OPENING EPIC+ CHEST" : "OPENING CHEST");
            NeonUI.SetText(chestReelResult, "");
            chestOverlay.gameObject.SetActive(true);
            chestOverlay.SetAsLastSibling();
            RefreshShop();
        }

        void SkipChestReel()
        {
            if (chestAge < 0f) return;
            if (chestLanded < 0f) chestAge = ChestSpinSeconds;   // jump to the stop
            else chestLanded = -99f;                              // already stopped: close now
        }

        /// <summary>Moves the reel (called every frame from LateUpdate; unscaled time, a hitch never skips it).</summary>
        void UpdateChestReel()
        {
            if (chestAge < 0f || chestOverlay == null) return;
            if (current != ScreenId.Shop) { FinishChestReel(false); return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (chestLanded < 0f && chestLanded > -50f)
            {
                chestAge += dt;
                float p = Mathf.Clamp01(chestAge / ChestSpinSeconds);
                float eased = 1f - Mathf.Pow(1f - p, 3.2f);
                float x = chestTarget * eased;
                chestStrip.anchoredPosition = new Vector2(-x, 0f);
                // a tick every time a tile crosses the marker (higher as it slows down)
                int under = Mathf.FloorToInt((x + ChestView * 0.5f) / ChestStep);
                if (under != chestTick) { chestTick = under; AudioManager.Play(Sfx.Tick, 0.3f, 0.9f + p * 0.4f); }
                if (p >= 1f) Land();
                return;
            }
            // landed: the prize pulses, then the message
            if (chestLanded > -50f) chestLanded += dt;
            float s = 1f + 0.08f * Mathf.Sin(Mathf.Max(0f, chestLanded) * 9f) * Mathf.Exp(-Mathf.Max(0f, chestLanded) * 2f);
            chestTiles[ChestWinner].localScale = new Vector3(s, s, 1f);
            if (chestLanded >= ChestHoldSeconds || chestLanded <= -50f) FinishChestReel(true);
        }

        void Land()
        {
            chestLanded = 0f;
            chestStrip.anchoredPosition = new Vector2(-chestTarget, 0f);
            Color rc = Rarities.ColorOf(chestPrize.rarity, Time.unscaledTime);
            NeonUI.SetBoxColors(chestTiles[ChestWinner], NeonUI.Alpha(rc, 0.2f), rc, 0.8f);
            chestReelResult.color = rc;
            NeonUI.SetText(chestReelResult, Rarities.Name(chestPrize.rarity) + "  ·  " + Cosmetics.StyleName(chestPrize.slot, chestPrize.style));
            AudioManager.Play(chestPrize.duplicate ? Sfx.Click : Sfx.Winner);
        }

        void FinishChestReel(bool showMessage)
        {
            chestAge = -1f;
            chestOverlay.gameObject.SetActive(false);
            if (!showMessage) return;
            var prize = chestPrize;
            string name = Cosmetics.StyleName(prize.slot, prize.style);
            string col = ColorUtility.ToHtmlStringRGB(Rarities.ColorOf(prize.rarity, Time.unscaledTime));
            string msg = "<color=#" + col + ">" + Rarities.Name(prize.rarity) + "</color>\n<color=#" + col + ">" + name + "</color>  ("
                       + Cosmetics.SlotTitle(prize.slot) + ")\n"
                       + (prize.duplicate ? "DUPLICATE  +" + prize.refund + " COINS" : "NEW! Wear it in CUSTOMIZE");
            ShowPopup(msg);
            RefreshShop();
        }
    }
}
