using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Customize screen: your stickman running on the left, CHARACTER / EFFECTS / OBSTACLES tabs with < style > rows on the right.
    public partial class MenuController
    {
        const int CustomRows = 8;
        enum CustomTab { Character, Effects, Track }
        CustomizeStage stage;
        CustomTab customTab;
        bool customEffects { get { return customTab == CustomTab.Effects; } }
        Button tabCharacter, tabEffects, tabTrack;
        Text goPreview;   // the countdown in your GO style (OBSTACLES tab)
        Button darkMageSet, spartanSet;
        Text setHint;
        UIStickman readyPreview;   // CHARACTER tab: you, doing your READY animation
        Text galleryTitle;         // OBSTACLES tab: the name of what the gallery shows
        Button galleryPrev, galleryNext;
        float goPreviewStart;
        readonly RectTransform[] customRowNodes = new RectTransform[CustomRows];
        readonly Text[] customTitles = new Text[CustomRows];
        readonly Text[] customValues = new Text[CustomRows];
        readonly Text[] customTiers = new Text[CustomRows];   // the style's rarity under its name (BACKLOG 4)
        readonly Rarity[] customRarity = new Rarity[CustomRows];
        // style locks (BACKLOG 3): a locked style can be tried on here; leaving puts back what you wore when you came in
        int[] lookOnEnter;
        int buyArmedRow = -1;
        float buyArmedUntil;
        Text customCoins;
        readonly Button[] customPrev = new Button[CustomRows], customNext = new Button[CustomRows];

        CosmeticSlot[] CustomSlots
        {
            get { return customTab == CustomTab.Effects ? Cosmetics.EffectSlots : (customTab == CustomTab.Track ? Cosmetics.TrackSlots : Cosmetics.CharacterSlots); }
        }

        void BuildCustomize()
        {
            var s = NewScreen(ScreenId.Customize, false);   // no dim: the preview runs in the world behind
            NeonUI.BackHeader(s, "CUSTOMIZE", () => Show(ScreenId.Main));

            var card = NeonUI.Box(s, "Card", NeonUI.Alpha(NeonUI.Surface, 0.92f), NeonUI.Border);
            NeonUI.Place(card, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-12, -28), new Vector2(296, 306));

            tabCharacter = NeonUI.Button(card, "CHARACTER", ButtonStyle.Ghost, 11, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(8, -8), new Vector2(90, 32));
            tabCharacter.onClick.AddListener(() => SetCustomTab(CustomTab.Character));
            tabEffects = NeonUI.Button(card, "EFFECTS", ButtonStyle.Ghost, 11, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(103, -8), new Vector2(90, 32));
            tabEffects.onClick.AddListener(() => SetCustomTab(CustomTab.Effects));
            tabTrack = NeonUI.Button(card, "OBSTACLES", ButtonStyle.Ghost, 11, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(198, -8), new Vector2(90, 32));
            tabTrack.onClick.AddListener(() => SetCustomTab(CustomTab.Track));

            spartanSet = NeonUI.Button(s, "SPARTAN SET", ButtonStyle.Secondary, 12, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-170, -12), new Vector2(140, 30));
            spartanSet.onClick.AddListener(() =>
            {
                Cosmetics.Wear(Cosmetics.SecretSet.Spartan);
                SetCustomTab(customTab);
            });
            darkMageSet = NeonUI.Button(s, "DARK MAGE SET", ButtonStyle.Secondary, 12, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-12, -12), new Vector2(150, 30));
            setHint = NeonUI.Label(s, "Full set: own music, room animation & GO", NeonUI.Body, 10, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-14, -44), new Vector2(300, 14));
            setHint.raycastTarget = false;
            darkMageSet.onClick.AddListener(() =>
            {
                Cosmetics.WearDarkMage();
                SetCustomTab(customTab);   // refresh the rows (and the preview)
            });

            // your READY animation, as the others will see it on your room card
            var rp = NeonUI.Node("ReadyPreview", s);
            NeonUI.Place(rp, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(20, 26), new Vector2(84, 104));
            rp.gameObject.AddComponent<CanvasRenderer>();
            readyPreview = rp.gameObject.AddComponent<UIStickman>();
            readyPreview.raycastTarget = false;
            readyPreview.Ready = true;
            var rl = NeonUI.Label(rp, "READY", NeonUI.Display, 11, NeonUI.Muted, TextAnchor.MiddleCenter, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, -8), new Vector2(90, 16));
            rl.raycastTarget = false;

            // the gallery's name with < > over the scene (left two thirds of the screen)
            galleryTitle = NeonUI.Label(s, "", NeonUI.Display, 18, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(140, 34), new Vector2(230, 30));
            galleryTitle.raycastTarget = false;
            galleryPrev = NeonUI.Button(s, "<", ButtonStyle.Ghost, 16, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(98, 34), new Vector2(36, 34));
            galleryPrev.onClick.AddListener(() => { if (stage != null) stage.GalleryStep(-1); });
            galleryNext = NeonUI.Button(s, ">", ButtonStyle.Ghost, 16, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(374, 34), new Vector2(36, 34));
            galleryNext.onClick.AddListener(() => { if (stage != null) stage.GalleryStep(1); });

            goPreview = NeonUI.Label(s, "3", NeonUI.Display, 64, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.TopLeft, NeonUI.Center, new Vector2(270, -150), new Vector2(240, 90));
            NeonUI.GlowText(goPreview, NeonUI.Cyan);
            goPreview.raycastTarget = false;

            for (int i = 0; i < CustomRows; i++)
            {
                var row = NeonUI.Node("Row" + i, card);
                NeonUI.Place(row, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(8, -44 - i * 32), new Vector2(282, 30));
                customRowNodes[i] = row;
                customTitles[i] = NeonUI.Label(row, "", NeonUI.Display, 10, NeonUI.Muted, TextAnchor.MiddleLeft,
                    NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(2, 0), new Vector2(76, 18));
                int captured = i;
                customPrev[i] = NeonUI.Button(row, "<", ButtonStyle.Ghost, 15, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(78, 0), new Vector2(32, 32));
                customPrev[i].onClick.AddListener(() => StepStyle(captured, -1));
                var box = NeonUI.Box(row, "Value", NeonUI.Alpha(NeonUI.Bg, 0.6f), NeonUI.Border);
                NeonUI.Place(box, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(113, 0), new Vector2(132, 32));
                customValues[i] = NeonUI.Label(box, "", NeonUI.Display, 11, NeonUI.Cyan, TextAnchor.MiddleCenter);
                NeonUI.Stretch(customValues[i].rectTransform, 0, 0, 0, 9);
                customTiers[i] = NeonUI.Label(box, "", NeonUI.Display, 7, NeonUI.Muted, TextAnchor.MiddleCenter);
                NeonUI.Stretch(customTiers[i].rectTransform, 0, 0, 21, 1);
                // tapping the box buys a locked style (twice: the first tap asks)
                var buyBtn = box.gameObject.AddComponent<Button>();
                buyBtn.targetGraphic = box.GetComponent<NeonBox>().fill;
                buyBtn.onClick.AddListener(() => TryBuyRow(captured));
                customNext[i] = NeonUI.Button(row, ">", ButtonStyle.Ghost, 15, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(248, 0), new Vector2(32, 32));
                customNext[i].onClick.AddListener(() => StepStyle(captured, 1));
            }
        }

        void EnterCustomize()
        {
            lookOnEnter = new int[Cosmetics.Slots];
            for (int i = 0; i < Cosmetics.Slots; i++) lookOnEnter[i] = Cosmetics.Mine[(CosmeticSlot)i];
            buyArmedRow = -1;
            if (customCoins == null)
                customCoins = NeonUI.Label(screens[ScreenId.Customize], "", NeonUI.Display, 15, NeonUI.Yellow, TextAnchor.MiddleLeft,
                    NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(100, -78), new Vector2(380, 20));
            RefreshCustomCoins();
            stage = CustomizeStage.Begin(game.cameraFollow);
            NeonUI.SetShown(darkMageSet, Cosmetics.DarkMageUnlocked);   // a secret until the code is used
            NeonUI.SetShown(spartanSet, Cosmetics.SpartanUnlocked);
            NeonUI.SetShown(setHint, Cosmetics.DarkMageUnlocked || Cosmetics.SpartanUnlocked);
            // with only Spartan unlocked, it takes the Dark Mage button's place
            ((RectTransform)spartanSet.transform).anchoredPosition = new Vector2(Cosmetics.DarkMageUnlocked ? -170 : -12, -12);
            SetCustomTab(CustomTab.Character);
        }

        void LeaveCustomize()
        {
            if (stage != null) stage.End();
            // styles only tried on (not bought) go back to what you wore before
            for (int i = 0; i < Cosmetics.Slots; i++)
            {
                var slot = (CosmeticSlot)i;
                int st = Cosmetics.Mine[slot];
                if (Economy.Owns(slot, st)) continue;
                int back = lookOnEnter != null ? lookOnEnter[i] : 0;
                Cosmetics.SetMine(slot, Economy.Owns(slot, back) ? back : 0);
            }
        }

        void SetCustomTab(CustomTab tab)
        {
            customTab = tab;
            bool effects = tab == CustomTab.Effects;
            NeonUI.SetToggle(tabCharacter, tab == CustomTab.Character);
            NeonUI.SetToggle(tabEffects, effects);
            NeonUI.SetToggle(tabTrack, tab == CustomTab.Track);
            NeonUI.SetShown(readyPreview, tab == CustomTab.Character);
            goPreviewStart = Time.unscaledTime;
            if (stage != null)
            {
                // CHARACTER: running; EFFECTS: standing, the camera pulled back, effects replaying; OBSTACLES: a gallery
                stage.Current = tab == CustomTab.Effects ? CustomizeStage.Mode.Showcase : (tab == CustomTab.Track ? CustomizeStage.Mode.Gallery : CustomizeStage.Mode.Run);
                stage.ShowShield = effects;   // the shield is the first EFFECTS row: show it while there
                if (effects) stage.CycleDemos();   // lightning, soap, freeze, teleport, fog in turn
                if (tab == CustomTab.Track) stage.Gallery = CustomizeStage.GalleryKind.Obstacles;
            }
            ShowGalleryUi();
            var slots = CustomSlots;
            for (int i = 0; i < CustomRows; i++)
            {
                bool used = i < slots.Length;
                NeonUI.SetShown(customRowNodes[i], used);
                if (used) RefreshCustomRow(i);
            }
        }

        void RefreshCustomRow(int row)
        {
            var slot = CustomSlots[row];
            int style = Cosmetics.Mine[slot];
            NeonUI.SetText(customTitles[row], Cosmetics.SlotTitle(slot));
            NeonUI.SetText(customValues[row], Cosmetics.StyleName(slot, style));
            // the name in its rarity's colour, the tier written small under it (UNIQUE: colours change, UpdateCustomize)
            var rarity = Rarities.Of(slot, style);
            customRarity[row] = rarity;
            NeonUI.SetColor(customValues[row], Rarities.ColorOf(rarity, Time.unscaledTime));
            bool owned = Economy.Owns(slot, style);
            int price = Economy.Price(slot, style);
            string tier = Rarities.Name(rarity);
            if (!owned) tier += buyArmedRow == row && Time.unscaledTime < buyArmedUntil ? " · TAP TO BUY " + price : " · BUY " + price;
            NeonUI.SetText(customTiers[row], tier);
            if (!owned) NeonUI.SetColor(customValues[row], NeonUI.Alpha(Rarities.ColorOf(rarity, Time.unscaledTime), 0.55f));
            NeonUI.SetColor(customTiers[row], owned ? NeonUI.Alpha(Rarities.ColorOf(rarity, Time.unscaledTime), 0.8f) : NeonUI.Yellow);
            bool choice = Cosmetics.StyleCount(slot) > 1;
            NeonUI.SetEnabled(customPrev[row], choice);
            NeonUI.SetEnabled(customNext[row], choice);
        }

        void StepStyle(int row, int dir)
        {
            var slots = CustomSlots;
            if (row >= slots.Length) return;
            var slot = slots[row];
            Cosmetics.SetMine(slot, Cosmetics.NextStyle(slot, Cosmetics.Mine[slot], dir));   // locked secret sets are skipped
            buyArmedRow = -1;
            RefreshCustomRow(row);
            if (stage != null && customEffects) stage.Demo(slot);   // show the effect in its new style
            if (stage != null && customTab == CustomTab.Track)
            {
                // the gallery shows what you just changed: the obstacles, your box, or the countdown
                var kind = slot == CosmeticSlot.Boxes ? CustomizeStage.GalleryKind.Box
                         : (slot == CosmeticSlot.Go ? CustomizeStage.GalleryKind.Go : CustomizeStage.GalleryKind.Obstacles);
                if (kind != stage.Gallery) stage.Gallery = kind;
                stage.RefreshTrack();
                if (slot == CosmeticSlot.Doors) stage.GalleryShow("DOOR + BUTTON");
                ShowGalleryUi();
            }
            if (slot == CosmeticSlot.Go) goPreviewStart = Time.unscaledTime;
        }

        void TryBuyRow(int row)
        {
            var slots = CustomSlots;
            if (row >= slots.Length) return;
            var slot = slots[row];
            int style = Cosmetics.Mine[slot];
            if (Economy.Owns(slot, style)) return;
            int price = Economy.Price(slot, style);
            if (price <= 0) return;
            if (Economy.Mine.coins < price)
            {
                ShowPopup("NOT ENOUGH COINS\n" + Cosmetics.StyleName(slot, style) + " costs " + price + ", you have " + Economy.Mine.coins + ".\nRace for coins or try a CHEST in the SHOP.");
                return;
            }
            if (buyArmedRow != row || Time.unscaledTime > buyArmedUntil)
            {
                buyArmedRow = row;            // first tap: ask
                buyArmedUntil = Time.unscaledTime + 3f;
                RefreshCustomRow(row);
                return;
            }
            buyArmedRow = -1;
            if (Economy.TryBuy(slot, style))
            {
                AudioManager.Play(Sfx.Winner);
                lookOnEnter[(int)slot] = style;
            }
            RefreshCustomRow(row);
            RefreshCustomCoins();
        }

        void RefreshCustomCoins()
        {
            if (customCoins != null) NeonUI.SetText(customCoins, Economy.Mine.coins + " COINS   ·   tap a locked style to buy it");
        }

        void ShowGalleryUi()
        {
            bool gallery = customTab == CustomTab.Track && stage != null;
            bool go = gallery && stage.Gallery == CustomizeStage.GalleryKind.Go;
            bool obstacles = gallery && stage.Gallery == CustomizeStage.GalleryKind.Obstacles;
            NeonUI.SetShown(galleryTitle, gallery);
            NeonUI.SetShown(galleryPrev, obstacles);
            NeonUI.SetShown(galleryNext, obstacles);
            NeonUI.SetShown(goPreview, go);
            if (!go && goShield != null) NeonUI.SetShown(goShield, false);
        }

        /// <summary>OBSTACLES tab: the countdown 3, 2, 1, GO! over and over in your GO style.</summary>
        void UpdateCustomize()
        {
            // UNIQUE styles (DARK MAGE, SPARTAN) glow through their colours
            var shownSlots = CustomSlots;
            if (buyArmedRow >= 0 && Time.unscaledTime > buyArmedUntil)
            {
                int r = buyArmedRow;
                buyArmedRow = -1;
                if (r < shownSlots.Length) RefreshCustomRow(r);
            }
            for (int i = 0; i < CustomRows && i < shownSlots.Length; i++)
                if (customRarity[i] == Rarity.Unique && customValues[i] != null)
                {
                    var c = Rarities.ColorOf(Rarity.Unique, Time.unscaledTime);
                    customValues[i].color = c;
                    customTiers[i].color = NeonUI.Alpha(c, 0.8f);
                }
            if (readyPreview != null && readyPreview.isActiveAndEnabled) readyPreview.Set(NeonUI.Cyan, Cosmetics.Mine);
            if (stage != null && galleryTitle != null && galleryTitle.isActiveAndEnabled) NeonUI.SetText(galleryTitle, stage.GalleryTitle);
            if (stage == null || stage.Gallery != CustomizeStage.GalleryKind.Go) return;
            if (customTab != CustomTab.Track || goPreview == null) return;
            float t = Mathf.Repeat(Time.unscaledTime - goPreviewStart, 4.6f);
            int n = t < 3f ? 3 - Mathf.FloorToInt(t) : 0;
            int style = Cosmetics.Mine[CosmeticSlot.Go];
            bool sparta = Cosmetics.IsSpartan(CosmeticSlot.Go, style);
            if (sparta) goPreview.text = n >= 3 ? "THIS" : (n > 0 ? "IS" : "SPARTA!");   // THIS - IS - SPARTA! instead of 3-2-1-GO
            else goPreview.text = n > 0 ? n.ToString() : (style == 8 ? "BOOM!" : (style == 3 ? "GO! GO!" : "GO!"));
            float age = n > 0 ? t - (3 - n) : t - 3f;
            StyleCountText(goPreview, style, n, age, new Vector2(270, -150));
            PlaceGoShield(goPreview, age, n > 0 && sparta);
            if (sparta)
            {
                if (n > 0 && n < 3) goPreview.rectTransform.anchoredPosition += Random.insideUnitCircle * (n == 1 ? 5f : 2.5f);   // "IS": the shield shakes
                goPreview.color = Cosmetics.SpartaGold;
                NeonUI.SetGlow(goPreview, Cosmetics.SpartaRed);
            }
            goPreview.fontSize = sparta ? (n > 0 ? 40 : 46) : (n > 0 ? 64 : 54);
        }
    }
}
