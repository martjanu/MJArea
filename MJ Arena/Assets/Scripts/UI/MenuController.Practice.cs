using MJArena.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Solo practice HUD and crash card.
    public partial class MenuController
    {
        // =====================================================================
        // solo practice
        // =====================================================================

        Text practiceDistance, practiceBest, practiceCountdown, crashDistance, crashBest, practiceNameTag, crashTitle, practiceTag;
        RectTransform practiceCountdownRoot, crashCard;
        int shownPracticeDistance = -1, shownPracticeBest = -1, shownPracticeCount = -1;

        void BuildPractice()
        {
            var s = NewScreen(ScreenId.Practice, false);

            NeonUI.HudDistance(s, out practiceDistance, out practiceBest);
            practiceTag = NeonUI.Label(s, "SOLO PRACTICE", NeonUI.Display, 14, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -14), new Vector2(300, 20));

            practiceNameTag = NeonUI.NameTag(s);
            practiceNameTag.color = NeonUI.Cyan;

            NeonUI.LeaveButton(s, "LeavePractice", () => game.Leave());
            AddGameMenuButton(s);

            Text caption;
            practiceCountdownRoot = NeonUI.Countdown(s, "GET READY", out caption, out practiceCountdown);
            NeonUI.Label(practiceCountdownRoot, "Tap = jump  ·  hold = jump higher", NeonUI.Body, 14, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, -74), new Vector2(400, 20));

            crashCard = NeonUI.Box(s, "Crashed", NeonUI.Alpha(NeonUI.Surface, 0.94f), NeonUI.Magenta, 0.2f);
            NeonUI.Place(crashCard, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(380, 230));
            crashTitle = NeonUI.Label(crashCard, "CRASHED", NeonUI.Display, 26, NeonUI.Magenta, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -18), new Vector2(340, 32));
            NeonUI.GlowText(crashTitle, NeonUI.Magenta);
            crashDistance = NeonUI.Label(crashCard, "", NeonUI.Display, 44, Color.white, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -56), new Vector2(340, 54));
            crashBest = NeonUI.Label(crashCard, "", NeonUI.Display, 16, NeonUI.Muted, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -114), new Vector2(340, 22));
            var menu = NeonUI.Button(crashCard, "MENU", ButtonStyle.Ghost, 18,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(24, 20), new Vector2(156, 50));
            menu.onClick.AddListener(() => game.Leave());
            var retry = NeonUI.Button(crashCard, "RETRY", ButtonStyle.Primary, 20,
                NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 20), new Vector2(156, 50));
            retry.onClick.AddListener(() => game.RestartPractice());
        }

        void UpdatePractice()
        {
            var phase = game.Practice;
            var runner = game.runner;
            bool crashed = phase == MultiplayerGame.PracticePhase.Crashed;
            NeonUI.SetShown(practiceDistance, !crashed);
            NeonUI.SetShown(practiceBest, !crashed);
            // texts are only rebuilt when the number on screen changes. A sprint shows your time; the full track shows
            // how far you got. The best is a time in both (a finished run, BACKLOG 16).
            bool sprint = game.PracticeIsSprint || game.PracticeIsMarathon;   // (both show your time)
            NeonUI.SetText(practiceTag, game.PracticeIsMarathon ? "GALAXY RUN PRACTICE  ·  10 KM" : sprint ? "SPRINT PRACTICE  ·  1 KM" : "SOLO PRACTICE");
            int main = sprint ? Mathf.FloorToInt(game.PracticeTime * 10f) * 2 + 1 : NeonUI.DistanceKey(game.PracticeDistance) * 2;
            int best = Mathf.RoundToInt(game.PracticeBest * 10f);
            if (main != shownPracticeDistance)
            {
                shownPracticeDistance = main;
                practiceDistance.text = sprint ? NeonUI.FormatTime(game.PracticeTime) : NeonUI.FormatDistance(game.PracticeDistance);
                crashDistance.text = practiceDistance.text;
            }
            if (best != shownPracticeBest)
            {
                shownPracticeBest = best;
                practiceBest.text = game.PracticeBest > 0f ? "BEST " + NeonUI.FormatTime(game.PracticeBest) : "NO TIME YET";
            }

            bool counting = phase == MultiplayerGame.PracticePhase.Countdown;
            NeonUI.SetShown(practiceCountdownRoot, counting);
            int count = counting ? Mathf.Max(1, Mathf.CeilToInt(game.PracticeCountdownLeft)) : -1;
            if (count != shownPracticeCount)
            {
                shownPracticeCount = count;
                if (counting) practiceCountdown.text = count.ToString();
            }

            // own nickname above the runner (same as in a match)
            var cam = Camera.main;
            bool tagOn = !crashed && cam != null && runner != null && !runner.IsDead
                         && NeonUI.PlaceAbove(practiceNameTag, cam, runner.transform.position, runner.GravityDir);
            if (tagOn) { NeonUI.SetText(practiceNameTag, PlayerLevel.WithLevel(MultiplayerGame.LocalNick, PlayerLevel.Mine)); NeonUI.SetCrown(practiceNameTag, Ranked.Crown); }
            NeonUI.SetShown(practiceNameTag, tagOn);

            NeonUI.SetShown(crashCard, crashed);
            if (crashed)
            {
                bool fin = runner != null && runner.Finished;
                NeonUI.SetText(crashTitle, fin ? "FINISH!" : "CRASHED");
                if (fin) NeonUI.SetText(crashDistance, NeonUI.FormatTime(game.PracticeTime));   // a finish shows its time
                NeonUI.SetColor(crashTitle, fin ? NeonUI.Yellow : NeonUI.Magenta);
                NeonUI.SetText(crashBest, game.PracticeNewBest ? "NEW BEST TIME!" : practiceBest.text);
                NeonUI.SetColor(crashBest, game.PracticeNewBest ? NeonUI.Yellow : NeonUI.Muted);
                if (EnterPressed()) game.RestartPractice();
            }
        }
    }
}
