using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Customize screen: your stickman running on the left, CHARACTER / EFFECTS tabs with < style > rows on the right.
    public partial class MenuController
    {
        const int CustomRows = 6;
        CustomizeStage stage;
        bool customEffects;
        Button tabCharacter, tabEffects;
        readonly RectTransform[] customRowNodes = new RectTransform[CustomRows];
        readonly Text[] customTitles = new Text[CustomRows];
        readonly Text[] customValues = new Text[CustomRows];
        readonly Button[] customPrev = new Button[CustomRows], customNext = new Button[CustomRows];

        CosmeticSlot[] CustomSlots { get { return customEffects ? Cosmetics.EffectSlots : Cosmetics.CharacterSlots; } }

        void BuildCustomize()
        {
            var s = NewScreen(ScreenId.Customize, false);   // no dim: the preview runs in the world behind
            NeonUI.BackHeader(s, "CUSTOMIZE", () => Show(ScreenId.Main));

            var card = NeonUI.Box(s, "Card", NeonUI.Alpha(NeonUI.Surface, 0.92f), NeonUI.Border);
            NeonUI.Place(card, NeonUI.MidRight, NeonUI.MidRight, new Vector2(-20, -28), new Vector2(410, 312));

            tabCharacter = NeonUI.Button(card, "CHARACTER", ButtonStyle.Ghost, 15, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(12, -10), new Vector2(189, 36));
            tabCharacter.onClick.AddListener(() => SetCustomTab(false));
            tabEffects = NeonUI.Button(card, "EFFECTS", ButtonStyle.Ghost, 15, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(209, -10), new Vector2(189, 36));
            tabEffects.onClick.AddListener(() => SetCustomTab(true));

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
            SetCustomTab(false);
        }

        void LeaveCustomize()
        {
            if (stage != null) stage.End();
        }

        void SetCustomTab(bool effects)
        {
            customEffects = effects;
            NeonUI.SetToggle(tabCharacter, !effects);
            NeonUI.SetToggle(tabEffects, effects);
            if (stage != null)
            {
                stage.ShowShield = effects;   // the shield is the first EFFECTS row: show it while there
                if (effects) stage.CycleDemos();   // lightning, soap, freeze, teleport in turn
                else stage.StopDemos();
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
            int n = Cosmetics.StyleCount(slot);
            Cosmetics.SetMine(slot, (Cosmetics.Mine[slot] + dir + n) % n);
            RefreshCustomRow(row);
            if (stage != null && customEffects) stage.Demo(slot);   // show the effect in its new style
        }
    }
}
