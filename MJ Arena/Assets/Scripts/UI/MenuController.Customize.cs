using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Customize screen: your stickman running on the left; on the right a sideways-scrolling row of category icons
    // (every slot: clothes, effects, obstacles), ALL / OWNED / LOCKED filters and a scrolling grid of item icons.
    // Tap an item to try it on; a locked one can be bought from the bar under the grid (BACKLOG 3 + 14). Built for
    // many items: the grid reuses its tiles and every icon is one small mesh.
    public partial class MenuController
    {
        enum CustomTab { Character, Effects, Track }
        enum ItemFilter { All, Owned, Locked }

        CustomizeStage stage;
        CustomTab customTab;
        CosmeticSlot customSlot = CosmeticSlot.Head;
        ItemFilter customFilter = ItemFilter.All;
        int customRarityFilter = -1;   // -1 = every rarity, else only that Rarity (tap the button to step through them)
        Button rarityFilterBtn;
        bool customEffects { get { return customTab == CustomTab.Effects; } }

        Text goPreview;   // the countdown in your GO style (OBSTACLES)
        Button darkMageSet, spartanSet;
        Text setHint;
        UIStickman readyPreview;   // CHARACTER: you, doing your READY animation
        Text galleryTitle;         // OBSTACLES: the name of what the gallery shows
        Button galleryPrev, galleryNext;
        float goPreviewStart;

        // style locks: a locked style can be tried on here; leaving puts back what you wore when you came in
        int[] lookOnEnter;
        Text customCoins;

        const float CustomCardW = 400f, CustomCardH = 312f;
        const float CatW = 50f, CatH = 54f, CatGroupGap = 10f;
        const int GridCols = 5;
        const float TileW = 72f, TileH = 80f, TileGap = 4f;

        class CatCell { public CosmeticSlot slot; public Button button; public NeonBox box; public UIItemIcon icon; public Text label; }
        class ItemTile { public int style; public Button button; public NeonBox box; public UIItemIcon icon; public Text name, price; public Image strip; }

        readonly List<CatCell> catCells = new List<CatCell>();
        readonly List<ItemTile> tiles = new List<ItemTile>();
        ScrollRect catScroll, gridScroll;
        RectTransform gridContent;
        Text slotInfo, gridEmpty;
        Button filterAll, filterOwned, filterLocked;
        Text selName, selTier;
        Button selBuy;
        Rarity selRarity;

        static CustomTab GroupOf(CosmeticSlot s)
        {
            if (System.Array.IndexOf(Cosmetics.EffectSlots, s) >= 0) return CustomTab.Effects;
            if (System.Array.IndexOf(Cosmetics.TrackSlots, s) >= 0) return CustomTab.Track;
            return CustomTab.Character;
        }

        void BuildCustomize()
        {
            var s = NewScreen(ScreenId.Customize, false);   // no dim: the preview runs in the world behind
            NeonUI.BackHeader(s, "CUSTOMIZE", () => Show(ScreenId.Main));

            var card = NeonUI.Box(s, "Card", NeonUI.Alpha(NeonUI.Surface, 0.92f), NeonUI.Border);
            NeonUI.Place(card, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-12, -32), new Vector2(CustomCardW, CustomCardH));

            spartanSet = NeonUI.Button(s, "SPARTAN SET", ButtonStyle.Secondary, 12, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-170, -12), new Vector2(140, 30));
            spartanSet.onClick.AddListener(() => { Cosmetics.Wear(Cosmetics.SecretSet.Spartan); RefreshCustomizeAll(); });
            darkMageSet = NeonUI.Button(s, "DARK MAGE SET", ButtonStyle.Secondary, 12, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-12, -12), new Vector2(150, 30));
            darkMageSet.onClick.AddListener(() => { Cosmetics.WearDarkMage(); RefreshCustomizeAll(); });
            setHint = NeonUI.Label(s, "Full set: own music, room animation & GO", NeonUI.Body, 10, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-14, -44), new Vector2(300, 14));
            setHint.raycastTarget = false;

            // your READY animation, as the others will see it on your room card
            var rp = NeonUI.Node("ReadyPreview", s);
            NeonUI.Place(rp, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(20, 26), new Vector2(84, 104));
            rp.gameObject.AddComponent<CanvasRenderer>();
            readyPreview = rp.gameObject.AddComponent<UIStickman>();
            readyPreview.raycastTarget = false;
            readyPreview.Ready = true;
            var rl = NeonUI.Label(rp, "READY", NeonUI.Display, 11, NeonUI.Muted, TextAnchor.MiddleCenter, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, -8), new Vector2(90, 16));
            rl.raycastTarget = false;

            // the gallery's name with < > over the scene (left of the card)
            galleryTitle = NeonUI.Label(s, "", NeonUI.Display, 18, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(140, 34), new Vector2(230, 30));
            galleryTitle.raycastTarget = false;
            galleryPrev = NeonUI.Button(s, "<", ButtonStyle.Ghost, 16, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(98, 34), new Vector2(36, 34));
            galleryPrev.onClick.AddListener(() => { if (stage != null) stage.GalleryStep(-1); });
            galleryNext = NeonUI.Button(s, ">", ButtonStyle.Ghost, 16, NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(374, 34), new Vector2(36, 34));
            galleryNext.onClick.AddListener(() => { if (stage != null) stage.GalleryStep(1); });

            goPreview = NeonUI.Label(s, "3", NeonUI.Display, 64, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.TopLeft, NeonUI.Center, new Vector2(240, -150), new Vector2(240, 90));
            NeonUI.GlowText(goPreview, NeonUI.Cyan);
            goPreview.raycastTarget = false;

            customCoins = NeonUI.Label(s, "", NeonUI.Display, 15, NeonUI.Yellow, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(100, -78), new Vector2(300, 20));
            customCoins.raycastTarget = false;

            BuildCategoryRow(card);

            // the slot's name + how many you own, and the filters
            slotInfo = NeonUI.Label(card, "", NeonUI.Display, 10, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(10, -64), new Vector2(128, 22));
            // rarity filter: ALL TIERS -> COMMON -> RARE -> EPIC -> LEGENDARY -> MYTHIC -> UNIQUE -> ALL TIERS
            rarityFilterBtn = NeonUI.Button(card, "ALL TIERS", ButtonStyle.Ghost, 9, NeonUI.TopLeft, NeonUI.TopLeft,
                new Vector2(140, -64), new Vector2(92, 22));
            rarityFilterBtn.onClick.AddListener(() =>
            {
                customRarityFilter = customRarityFilter >= (int)Rarity.Unique ? -1 : customRarityFilter + 1;
                RefreshGrid(true);
            });
            filterAll = FilterButton(card, "ALL", 3, ItemFilter.All);
            filterOwned = FilterButton(card, "OWNED", 2, ItemFilter.Owned);
            filterLocked = FilterButton(card, "LOCKED", 1, ItemFilter.Locked);

            // the item grid
            var area = NeonUI.Node("Grid", card);
            NeonUI.Stretch(area, 6, 4, 90, 46);
            gridContent = NeonUI.VerticalScroll(area, 6);
            gridScroll = area.GetComponent<ScrollRect>();
            gridEmpty = NeonUI.Label(area, "", NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleCenter);
            NeonUI.Stretch(gridEmpty.rectTransform);
            gridEmpty.raycastTarget = false;

            // the selected item: name, rarity and BUY
            selName = NeonUI.Label(card, "", NeonUI.Display, 13, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(12, 20), new Vector2(240, 18));
            selTier = NeonUI.Label(card, "", NeonUI.Display, 9, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(12, 6), new Vector2(240, 14));
            selBuy = NeonUI.Button(card, "BUY", ButtonStyle.Primary, 13, NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-8, 6), new Vector2(124, 32));
            selBuy.onClick.AddListener(BuySelected);
        }

        Button FilterButton(RectTransform card, string text, int fromRight, ItemFilter f)
        {
            var b = NeonUI.Button(card, text, ButtonStyle.Ghost, 9, NeonUI.TopRight, NeonUI.TopRight,
                new Vector2(-8 - (fromRight - 1) * 54f, -64), new Vector2(50, 22));
            b.onClick.AddListener(() => { customFilter = f; RefreshGrid(true); });
            return b;
        }

        void BuildCategoryRow(RectTransform card)
        {
            var area = NeonUI.Node("Categories", card);
            NeonUI.Stretch(area, 6, 6, 6, CustomCardH - 6 - CatH);
            catScroll = area.gameObject.AddComponent<ScrollRect>();
            catScroll.horizontal = true;
            catScroll.vertical = false;
            catScroll.movementType = ScrollRect.MovementType.Elastic;
            catScroll.elasticity = 0.1f;
            catScroll.inertia = true;
            catScroll.decelerationRate = 0.135f;
            catScroll.scrollSensitivity = 25f;
            var viewport = NeonUI.Node("Viewport", area);
            NeonUI.Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var content = NeonUI.Node("Cells", viewport);
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            catScroll.viewport = viewport;
            catScroll.content = content;

            float x = 0f;
            var groups = new[] { Cosmetics.CharacterSlots, Cosmetics.EffectSlots, Cosmetics.TrackSlots };
            for (int g = 0; g < groups.Length; g++)
            {
                if (g > 0)
                {
                    // a thin divider between clothes, effects and obstacles
                    var line = NeonUI.Img(content, "Divider", null, NeonUI.Alpha(NeonUI.Border, 0.9f), false);
                    NeonUI.Place(line.rectTransform, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(x + CatGroupGap * 0.5f - 1f, 4), new Vector2(2, 36));
                    x += CatGroupGap;
                }
                foreach (var slot in groups[g])
                {
                    var cell = new CatCell { slot = slot };
                    cell.button = NeonUI.Button(content, "", ButtonStyle.Ghost, 10, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(x + 2, 0), new Vector2(CatW - 4, 38));
                    cell.box = cell.button.GetComponent<NeonBox>();
                    cell.icon = ItemIcon(cell.button.transform, 3f);
                    cell.label = NeonUI.Label(content, Short(Cosmetics.SlotTitle(slot)), NeonUI.Display, 7, NeonUI.Muted, TextAnchor.MiddleCenter,
                        NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(x - 2, -40), new Vector2(CatW + 4, 12));
                    cell.label.raycastTarget = false;
                    var captured = slot;
                    cell.button.onClick.AddListener(() => SelectSlot(captured));
                    catCells.Add(cell);
                    x += CatW;
                }
            }
            content.sizeDelta = new Vector2(x, 0f);
        }

        static string Short(string title)
        {
            // "HAIR / HAT" -> "HAT", long names cut so they fit under a 50 px cell
            int slash = title.LastIndexOf('/');
            if (slash >= 0) title = title.Substring(slash + 1).Trim();
            if (title == "DOUBLE JUMP") return "2X JUMP";
            if (title == "SECOND LIFE") return "2ND LIFE";
            return title.Length > 9 ? title.Substring(0, 9) : title;
        }

        UIItemIcon ItemIcon(Transform parent, float pad)
        {
            var node = NeonUI.Node("Icon", parent);
            NeonUI.Stretch(node, pad, pad, pad, pad);
            node.gameObject.AddComponent<CanvasRenderer>();   // code-made graphics draw nothing without it
            var icon = node.gameObject.AddComponent<UIItemIcon>();
            icon.raycastTarget = false;
            return icon;
        }

        ItemTile NewTile()
        {
            var t = new ItemTile();
            t.button = NeonUI.Button(gridContent, "", ButtonStyle.Ghost, 10, NeonUI.TopLeft, NeonUI.TopLeft, Vector2.zero, new Vector2(TileW, TileH));
            t.box = t.button.GetComponent<NeonBox>();
            var iconNode = NeonUI.Node("IconArea", t.button.transform);
            NeonUI.Stretch(iconNode, 8, 8, 13, 21);   // clear of the price (top) and the name (bottom)
            t.icon = ItemIcon(iconNode, 0f);
            t.name = NeonUI.Label(t.button.transform, "", NeonUI.Display, 7, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 7), new Vector2(TileW - 4, 12));
            t.name.raycastTarget = false;
            t.price = NeonUI.Label(t.button.transform, "", NeonUI.Display, 8, NeonUI.Yellow, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-4, -2), new Vector2(TileW - 8, 12));
            t.price.raycastTarget = false;
            t.strip = NeonUI.Img(t.button.transform, "Rarity", null, Color.white, false);
            NeonUI.Place(t.strip.rectTransform, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 2), new Vector2(TileW - 16, 3));
            t.strip.raycastTarget = false;
            var tile = t;
            t.button.onClick.AddListener(() => PickStyle(tile.style));
            tiles.Add(t);
            return t;
        }

        // ---------- screen life ----------

        void EnterCustomize()
        {
            lookOnEnter = new int[Cosmetics.Slots];
            for (int i = 0; i < Cosmetics.Slots; i++) lookOnEnter[i] = Cosmetics.Mine[(CosmeticSlot)i];
            stage = CustomizeStage.Begin(game.cameraFollow);
            NeonUI.SetShown(darkMageSet, Cosmetics.DarkMageUnlocked);   // a secret until the code is used
            NeonUI.SetShown(spartanSet, Cosmetics.SpartanUnlocked);
            NeonUI.SetShown(setHint, Cosmetics.DarkMageUnlocked || Cosmetics.SpartanUnlocked);
            // with only Spartan unlocked, it takes the Dark Mage button's place
            ((RectTransform)spartanSet.transform).anchoredPosition = new Vector2(Cosmetics.DarkMageUnlocked ? -170 : -12, -12);
            customTab = (CustomTab)(-1);   // force the stage set-up
            SelectSlot(customSlot);
            catScroll.horizontalNormalizedPosition = 0f;
        }

        /// <summary>From the SHOP: open on the locked styles.</summary>
        void OpenCustomizeLocked()
        {
            customFilter = ItemFilter.Locked;
            Show(ScreenId.Customize);
        }

        void LeaveCustomize()
        {
            if (stage != null) stage.End();
            customFilter = ItemFilter.All;
            customRarityFilter = -1;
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

        void SelectSlot(CosmeticSlot slot)
        {
            customSlot = slot;
            var tab = GroupOf(slot);
            if (tab != customTab) SetStageFor(tab);
            if (stage != null)
            {
                if (tab == CustomTab.Effects) stage.Demo(slot);
                if (tab == CustomTab.Track)
                {
                    var kind = slot == CosmeticSlot.Boxes ? CustomizeStage.GalleryKind.Box
                             : (slot == CosmeticSlot.Go ? CustomizeStage.GalleryKind.Go : CustomizeStage.GalleryKind.Obstacles);
                    if (kind != stage.Gallery) stage.Gallery = kind;
                    if (slot == CosmeticSlot.Doors) stage.GalleryShow("DOOR + BUTTON");
                    ShowGalleryUi();
                }
            }
            RefreshCustomizeAll();
            gridScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>CHARACTER: running; EFFECTS: standing, the camera pulled back, effects replaying; OBSTACLES: a gallery.</summary>
        void SetStageFor(CustomTab tab)
        {
            customTab = tab;
            bool effects = tab == CustomTab.Effects;
            NeonUI.SetShown(readyPreview, tab == CustomTab.Character);
            goPreviewStart = Time.unscaledTime;
            if (stage != null)
            {
                stage.Current = effects ? CustomizeStage.Mode.Showcase : (tab == CustomTab.Track ? CustomizeStage.Mode.Gallery : CustomizeStage.Mode.Run);
                stage.ShowShield = effects;
                if (effects) stage.CycleDemos();   // lightning, soap, freeze, teleport, fog in turn
                if (tab == CustomTab.Track) stage.Gallery = CustomizeStage.GalleryKind.Obstacles;
            }
            ShowGalleryUi();
        }

        void RefreshCustomizeAll()
        {
            var look = Cosmetics.Mine;
            foreach (var c in catCells)
            {
                c.icon.Set(c.slot, look[c.slot], false);
                bool on = c.slot == customSlot;
                NeonUI.SetToggle(c.button, on);
                NeonUI.SetColor(c.label, on ? NeonUI.Cyan : NeonUI.Muted);
            }
            NeonUI.SetText(customCoins, Economy.Mine.coins + " COINS");
            RefreshGrid(false);
        }

        // ---------- the grid ----------

        readonly List<int> shownStyles = new List<int>();

        void RefreshGrid(bool toTop)
        {
            var slot = customSlot;
            int owned = 0, total = 0;
            shownStyles.Clear();
            for (int st = 0; st <= Cosmetics.Spartan(slot); st++)
            {
                if (!Listed(slot, st)) continue;
                total++;
                bool own = Economy.Owns(slot, st);
                if (own) owned++;
                if (customFilter == ItemFilter.Owned && !own) continue;
                if (customFilter == ItemFilter.Locked && own) continue;
                if (customRarityFilter >= 0 && (int)Rarities.Of(slot, st) != customRarityFilter) continue;
                shownStyles.Add(st);
            }
            // cheapest first within the list (rarity order), the free first style always in front
            shownStyles.Sort((a, b) =>
            {
                int ra = a == 0 ? -1 : (int)Rarities.Of(slot, a), rb = b == 0 ? -1 : (int)Rarities.Of(slot, b);
                return ra != rb ? ra.CompareTo(rb) : a.CompareTo(b);
            });

            NeonUI.SetText(slotInfo, Cosmetics.SlotTitle(slot) + "   " + owned + " / " + total);
            NeonUI.SetToggle(filterAll, customFilter == ItemFilter.All);
            NeonUI.SetToggle(filterOwned, customFilter == ItemFilter.Owned);
            NeonUI.SetToggle(filterLocked, customFilter == ItemFilter.Locked);

            while (tiles.Count < shownStyles.Count) NewTile();
            int worn = Cosmetics.Mine[slot];
            for (int i = 0; i < tiles.Count; i++)
            {
                var t = tiles[i];
                bool used = i < shownStyles.Count;
                t.button.gameObject.SetActive(used);
                if (!used) continue;
                int st = shownStyles[i];
                t.style = st;
                var rt = (RectTransform)t.button.transform;
                rt.anchoredPosition = new Vector2((i % GridCols) * (TileW + TileGap), -(i / GridCols) * (TileH + TileGap));
                bool own = Economy.Owns(slot, st);
                var rarity = Rarities.Of(slot, st);
                var rc = Rarities.ColorOf(rarity, 0f);
                t.icon.Set(slot, st, !own);
                NeonUI.SetText(t.name, Cosmetics.StyleName(slot, st));
                NeonUI.SetColor(t.name, own ? NeonUI.TextColor : NeonUI.Muted);
                NeonUI.SetText(t.price, own ? "" : Economy.Price(slot, st).ToString());
                t.strip.color = NeonUI.Alpha(rc, st == 0 ? 0.25f : 0.9f);
                bool on = st == worn;
                t.box.border.color = on ? NeonUI.Cyan : NeonUI.Alpha(rc, st == 0 ? 0.25f : 0.55f);
                t.box.fill.color = on ? NeonUI.Alpha(NeonUI.Cyan, 0.16f) : NeonUI.Alpha(NeonUI.Bg, 0.55f);
            }
            int rows = (shownStyles.Count + GridCols - 1) / GridCols;
            gridContent.sizeDelta = new Vector2(0f, Mathf.Max(0f, rows * (TileH + TileGap) - TileGap));
            bool anyTier = customRarityFilter < 0;
            NeonUI.SetText(rarityFilterBtn, anyTier ? "ALL TIERS" : Rarities.Name((Rarity)customRarityFilter));
            NeonUI.SetToggle(rarityFilterBtn, false);
            var rl = rarityFilterBtn.GetComponent<NeonBox>();
            if (rl != null && rl.label != null) rl.label.color = anyTier ? NeonUI.TextColor : Rarities.ColorOf((Rarity)customRarityFilter, 0f);   // the tier in its own colour
            if (rl != null && rl.border != null) rl.border.color = anyTier ? NeonUI.Border : Rarities.ColorOf((Rarity)customRarityFilter, 0f);
            NeonUI.SetText(gridEmpty, shownStyles.Count > 0 ? ""
                : !anyTier ? "No " + Rarities.Name((Rarity)customRarityFilter) + (customFilter == ItemFilter.Locked ? " items left to buy here" : customFilter == ItemFilter.Owned ? " items owned here" : " items here")
                : customFilter == ItemFilter.Locked ? "You own them all!" : "Nothing here yet");
            if (toTop) gridScroll.verticalNormalizedPosition = 1f;
            RefreshSelected();
        }

        /// <summary>Is this style in the list? Secret sets only once unlocked.</summary>
        static bool Listed(CosmeticSlot slot, int st)
        {
            if (Cosmetics.IsDarkMage(slot, st)) return Cosmetics.DarkMageUnlocked;
            if (Cosmetics.IsSpartan(slot, st)) return Cosmetics.SpartanUnlocked;
            return true;
        }

        void RefreshSelected()
        {
            var slot = customSlot;
            int st = Cosmetics.Mine[slot];
            bool own = Economy.Owns(slot, st);
            selRarity = Rarities.Of(slot, st);
            NeonUI.SetText(selName, Cosmetics.StyleName(slot, st));
            NeonUI.SetColor(selName, Rarities.ColorOf(selRarity, Time.unscaledTime));
            NeonUI.SetText(selTier, Rarities.Name(selRarity) + (own ? "   ·   OWNED" : "   ·   TRYING ON"));
            NeonUI.SetColor(selTier, NeonUI.Alpha(Rarities.ColorOf(selRarity, Time.unscaledTime), 0.8f));
            int price = Economy.Price(slot, st);
            NeonUI.SetShown(selBuy, !own && price > 0);
            NeonUI.SetText(selBuy, "BUY  " + price);
        }

        void PickStyle(int style)
        {
            var slot = customSlot;
            Cosmetics.SetMine(slot, style);
            if (stage != null && customEffects) stage.Demo(slot);   // show the effect in its new style
            if (stage != null && customTab == CustomTab.Track)
            {
                var kind = slot == CosmeticSlot.Boxes ? CustomizeStage.GalleryKind.Box
                         : (slot == CosmeticSlot.Go ? CustomizeStage.GalleryKind.Go : CustomizeStage.GalleryKind.Obstacles);
                if (kind != stage.Gallery) stage.Gallery = kind;
                stage.RefreshTrack();
                if (slot == CosmeticSlot.Doors) stage.GalleryShow("DOOR + BUTTON");
                ShowGalleryUi();
            }
            if (slot == CosmeticSlot.Go) goPreviewStart = Time.unscaledTime;
            RefreshCustomizeAll();
        }

        void BuySelected()
        {
            var slot = customSlot;
            int style = Cosmetics.Mine[slot];
            int price = Economy.Price(slot, style);
            if (Economy.Owns(slot, style) || price <= 0) return;
            if (Economy.Mine.coins < price)
            {
                ShowPopup("NOT ENOUGH COINS\n" + Cosmetics.StyleName(slot, style) + " costs " + price + ", you have " + Economy.Mine.coins + ".\nRace for coins or try a CHEST in the SHOP.");
                return;
            }
            if (Economy.TryBuy(slot, style))
            {
                AudioManager.Play(Sfx.Winner);
                if (lookOnEnter != null) lookOnEnter[(int)slot] = style;
            }
            RefreshCustomizeAll();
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

        /// <summary>Every frame on the screen: the UNIQUE colours, the READY preview, the gallery title and the GO countdown.</summary>
        void UpdateCustomize()
        {
            if (selRarity == Rarity.Unique && selName != null)
            {
                var c = Rarities.ColorOf(Rarity.Unique, Time.unscaledTime);
                selName.color = c;
                selTier.color = NeonUI.Alpha(c, 0.8f);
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
            StyleCountText(goPreview, style, n, age, new Vector2(240, -150));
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
