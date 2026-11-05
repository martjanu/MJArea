using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // STATS screen (main menu): your lifetime statistics from PlayerStats, in three cards -
    // RACES, RECORDS, BOXES. Values are filled in every time the screen opens.
    public partial class MenuController
    {
        delegate string StatValue(PlayerStats s);
        readonly List<KeyValuePair<Text, StatValue>> statRows = new List<KeyValuePair<Text, StatValue>>();

        const float StatCardW = 236f, StatCardH = 268f, StatRowH = 30f;

        void BuildStats()
        {
            var s = NewScreen(ScreenId.Stats);
            NeonUI.BackHeader(s, "STATS", () => Show(ScreenId.Main));

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var races = StatCard(s, "RACES", NeonUI.Cyan, -(StatCardW + 10f));
            StatRow(races, 0, "Runs played", p => p.runs.ToString());
            StatRow(races, 1, "Run wins", p => p.runWins.ToString(), NeonUI.Yellow);
            StatRow(races, 2, "Podiums (top 3)", p => p.podiums.ToString());
            StatRow(races, 3, "Points earned", p => p.totalPoints.ToString(), NeonUI.Yellow);
            StatRow(races, 4, "Win rate", p => p.raceRuns > 0 ? p.WinPercent + " %" : "-");
            StatRow(races, 5, "Bot matches won", p => p.botMatchWins + " / " + p.botMatches);
            StatRow(races, 6, "Online matches won", p => p.onlineMatchWins + " / " + p.onlineMatches);

            var records = StatCard(s, "RECORDS", NeonUI.Yellow, 0f);
            // the full track: your best time once you have finished it, until then how far you got
            StatRow(records, 0, "Best 2.5 km", p => p.bestFullSeconds > 0f ? NeonUI.FormatTime(p.bestFullSeconds) : (p.bestDistance > 0f ? NeonUI.FormatDistance(p.bestDistance) : "-"), NeonUI.Yellow);
            StatRow(records, 1, "Best 1 km sprint", p => p.bestSprintSeconds > 0f ? NeonUI.FormatTime(p.bestSprintSeconds) : "-", NeonUI.Yellow);
            StatRow(records, 2, "Total run", p => (p.totalMeters / 1000f).ToString(p.totalMeters < 100000f ? "0.0" : "0", inv) + " km");
            StatRow(records, 3, "Finish lines", p => p.finishes.ToString());
            StatRow(records, 4, "Crashes", p => p.crashes.ToString());
            StatRow(records, 5, "Play time", p => PlayerStats.FormatPlayTime(p.playSeconds));
            StatRow(records, 6, "Level  (total XP)", p => PlayerLevel.LevelOf(p.xpQuarters) + "  (" + PlayerLevel.Format(p.xpQuarters / 4f) + ")", NeonUI.Lime);

            var boxes = StatCard(s, "BOXES", NeonUI.Magenta, StatCardW + 10f);
            StatRow(boxes, 0, "Boxes opened", p => p.boxesOpened.ToString());
            StatRow(boxes, 1, "Lightning cast", p => p.lightningCast.ToString());
            StatRow(boxes, 2, "Struck by lightning", p => p.lightningTaken.ToString());
            StatRow(boxes, 3, "Rivals on your soap", p => p.soapHits.ToString());
            StatRow(boxes, 4, "Slipped on soap", p => p.soapSlips.ToString());

            NeonUI.Label(s, "Saved on this device. Practice counts too; places and matches only against rivals.", NeonUI.Body, 13, NeonUI.Muted,
                TextAnchor.MiddleCenter, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 12), new Vector2(760, 20));
        }

        RectTransform StatCard(RectTransform parent, string title, Color accent, float x)
        {
            var card = NeonUI.Box(parent, "Stats " + title, NeonUI.Surface, NeonUI.Border);
            NeonUI.Place(card, NeonUI.Center, NeonUI.Center, new Vector2(x, -18), new Vector2(StatCardW, StatCardH));
            var t = NeonUI.Label(card, title, NeonUI.Display, 18, accent, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(20, -16), new Vector2(StatCardW - 40, 24));
            NeonUI.GlowText(t, accent);
            return card;
        }

        void StatRow(RectTransform card, int i, string name, StatValue value, Color? valueColor = null)
        {
            float y = -54f - i * StatRowH;
            NeonUI.Label(card, name, NeonUI.Body, 14, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(20, y), new Vector2(StatCardW - 40, StatRowH));
            var v = NeonUI.Label(card, "-", NeonUI.BodyBold, 17, valueColor ?? NeonUI.TextColor, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-20, y), new Vector2(90, StatRowH));
            statRows.Add(new KeyValuePair<Text, StatValue>(v, value));
        }

        void RefreshStats()
        {
            var s = PlayerStats.Mine;
            foreach (var row in statRows) NeonUI.SetText(row.Key, row.Value(s));
        }
    }
}
