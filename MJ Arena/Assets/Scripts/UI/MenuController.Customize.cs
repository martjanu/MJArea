using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Customize screen: your stickman running on the left, CHARACTER / EFFECTS / OBSTACLES tabs with < style > rows on the right.
    public partial class MenuController
    {
        const int CustomRows = 6;
        enum CustomTab { Character, Effects, Track }
        CustomizeStage stage;
        CustomTab customTab;
        bool customEffects { get { return customTab == CustomTab.Effects; } }
        Button tabCharacter, tabEffects, tabTrack;
        Text goPreview;   // the countdown in your GO style (OBSTACLES tab)
        Button darkMageSet, spartanSet;
        Text setHint;
        float goPreviewStart;
        readonly RectTransform[] customRowNodes = new RectTransform[CustomRows];
        readonly Text[] customTitles = new Text[CustomRows];
        readonly Text[] customValues = new Text[CustomRows];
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
            NeonUI.Place(card, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-20, -28), new Vector2(410, 312));

            tabCharacter = NeonUI.Button(card, "CHARACTER", ButtonStyle.Ghost, 13, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(12, -10), new Vector2(124, 36));
            tabCharacter.onClick.AddListener(() => SetCustomTab(CustomTab.Character));
            tabEffects = NeonUI.Button(card, "EFFECTS", ButtonStyle.Ghost, 13, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(143, -10), new Vector2(124, 36));
            tabEffects.onClick.AddListener(() => SetCustomTab(CustomTab.Effects));
            tabTrack = NeonUI.Button(card, "OBSTACLES", ButtonStyle.Ghost, 13, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(274, -10), new Vector2(124, 36));
            tabTrack.onClick.AddListener(() => SetCustomTab(CustomTab.Track));

            spartanSet = NeonUI.Button(s, "SPARTAN SET", ButtonStyle.Secondary, 14, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-228, -22), new Vector2(180, 40));
            spartanSet.onClick.AddListener(() =>
            {
                Cosmetics.Wear(Cosmetics.SecretSet.Spartan);
                SetCustomTab(customTab);
            });
            darkMageSet = NeonUI.Button(s, "DARK MAGE SET", ButtonStyle.Secondary, 14, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-20, -22), new Vector2(200, 40));
            setHint = NeonUI.Label(s, "Full set: own music, room animation & GO", NeonUI.Body, 12, NeonUI.TextColor, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-20, -66), new Vector2(420, 18));
            setHint.raycastTarget = false;
            darkMageSet.onClick.AddListener(() =>
            {
                Cosmetics.WearDarkMage();
                SetCustomTab(customTab);   // refresh the rows (and the preview)
            });

            goPreview = NeonUI.Label(s, "3", NeonUI.Display, 64, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.TopLeft, NeonUI.Center, new Vector2(230, -110), new Vector2(240, 90));
            NeonUI.GlowText(goPreview, NeonUI.Cyan);
            goPreview.raycastTarget = false;

            for (int i = 0; i < CustomRows; i++)
            {
                var row = NeonUI.Node("Row" + i, card);
                NeonUI.Place(row, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(12, -56 - i * 42), new Vector2(386, 38));
                customRowNodes[i] = row;
                customTitles[i] = NeonUI.Label(row, "", NeonUI.Display, 12, NeonUI.Muted, TextAnchor.MiddleLeft,
                    NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(2, 0), new Vector2(104, 20));
                int captured = i;
                customPrev[i] = NeonUI.Button(row, "<", ButtonStyle.Ghost, 18, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(108, 0), new Vector2(40, 36));
                customPrev[i].onClick.AddListener(() => StepStyle(captured, -1));
                var box = NeonUI.Box(row, "Value", NeonUI.Alpha(NeonUI.Bg, 0.6f), NeonUI.Border);
                NeonUI.Place(box, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(152, 0), new Vector2(186, 36));
                customValues[i] = NeonUI.Label(box, "", NeonUI.Display, 14, NeonUI.Cyan, TextAnchor.MiddleCenter);
                NeonUI.Stretch(customValues[i].rectTransform);
                customNext[i] = NeonUI.Button(row, ">", ButtonStyle.Ghost, 18, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(342, 0), new Vector2(40, 36));
                customNext[i].onClick.AddListener(() => StepStyle(captured, 1));
            }
        }

        void EnterCustomize()
        {
            stage = CustomizeStage.Begin(game.cameraFollow);
            NeonUI.SetShown(darkMageSet, Cosmetics.DarkMageUnlocked);   // a secret until the code is used
            NeonUI.SetShown(spartanSet, Cosmetics.SpartanUnlocked);
            NeonUI.SetShown(setHint, Cosmetics.DarkMageUnlocked || Cosmetics.SpartanUnlocked);
            // with only Spartan unlocked, it takes the Dark Mage button's place
            ((RectTransform)spartanSet.transform).anchoredPosition = new Vector2(Cosmetics.DarkMageUnlocked ? -228 : -20, -22);
            SetCustomTab(CustomTab.Character);
        }

        void LeaveCustomize()
        {
            if (stage != null) stage.End();
        }

        void SetCustomTab(CustomTab tab)
        {
            customTab = tab;
            bool effects = tab == CustomTab.Effects;
            NeonUI.SetToggle(tabCharacter, tab == CustomTab.Character);
            NeonUI.SetToggle(tabEffects, effects);
            NeonUI.SetToggle(tabTrack, tab == CustomTab.Track);
            NeonUI.SetShown(goPreview, tab == CustomTab.Track);
            if (tab != CustomTab.Track && goShield != null) NeonUI.SetShown(goShield, false);
            goPreviewStart = Time.unscaledTime;
            if (stage != null)
            {
                stage.ShowShield = effects;   // the shield is the first EFFECTS row: show it while there
                if (effects) stage.CycleDemos();   // lightning, soap, freeze, teleport in turn
                else stage.StopDemos();
                stage.ShowTrack = tab == CustomTab.Track;   // a box and obstacles in your style roll by
            }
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
            NeonUI.SetColor(customValues[row], style == 0 ? NeonUI.Muted : Cosmetics.ColorOf(slot, style));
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
            RefreshCustomRow(row);
            if (stage != null && customEffects) stage.Demo(slot);   // show the effect in its new style
            if (stage != null && customTab == CustomTab.Track) stage.RefreshTrack();
            if (slot == CosmeticSlot.Go) goPreviewStart = Time.unscaledTime;
        }

        /// <summary>OBSTACLES tab: the countdown 3, 2, 1, GO! over and over in your GO style.</summary>
        void UpdateCustomize()
        {
            if (customTab != CustomTab.Track || goPreview == null) return;
            float t = Mathf.Repeat(Time.unscaledTime - goPreviewStart, 4.6f);
            int n = t < 3f ? 3 - Mathf.FloorToInt(t) : 0;
            int style = Cosmetics.Mine[CosmeticSlot.Go];
            bool sparta = Cosmetics.IsSpartan(CosmeticSlot.Go, style);
            if (sparta) goPreview.text = n >= 3 ? "THIS" : (n > 0 ? "IS" : "SPARTA!");   // THIS - IS - SPARTA! instead of 3-2-1-GO
            else goPreview.text = n > 0 ? n.ToString() : (style == 8 ? "BOOM!" : (style == 3 ? "GO! GO!" : "GO!"));
            float age = n > 0 ? t - (3 - n) : t - 3f;
            StyleCountText(goPreview, style, n, age, new Vector2(230, -110));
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
