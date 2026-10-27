using MJArena.Net;
using UnityEngine;

namespace MJArena.UI
{
    // The progress strip at the bottom: start to finish, every runner on it. Refilled every frame,
    // so it starts over with each run on its own.
    public partial class MenuController
    {
        TrackBar trackBar;

        void BuildTrackBar()
        {
            trackBar = new TrackBar(root, MatchState.MaxPlayers + 1);
        }

        void UpdateTrackBar()
        {
            bool show = false;
            float goal = -1f;
            trackBar.SetLength(game.level.FinishDistance);
            trackBar.Begin();

            if (current == ScreenId.Practice && game.Status == MultiplayerGame.State.Practice
                && game.Practice != MultiplayerGame.PracticePhase.Crashed)
            {
                show = true;
                trackBar.Add(game.PracticeDistance, NeonUI.Cyan, TrackBar.Mark.Running, true);
                // your best distance so far (a sprint's best is a time, not a place on the track)
                if (!game.PracticeIsSprint && game.PracticeBest > 0f) goal = game.PracticeBest;
            }
            else if (current == ScreenId.Match && game.Status == MultiplayerGame.State.BotMatch && game.Bots != null)
            {
                var bm = game.Bots;
                show = bm.CurrentPhase == BotMatch.Phase.Countdown || bm.CurrentPhase == BotMatch.Phase.Running;
                if (show)
                    foreach (var p in bm.Players)
                    {
                        bool isMe = !p.IsBot;
                        if (p.FinishOrder > 0) trackBar.Add(game.level.FinishDistance, isMe ? NeonUI.Cyan : p.Color, TrackBar.Mark.Finished, isMe);
                        else if (p.Dead) trackBar.Add(p.DeathDistance, isMe ? NeonUI.Cyan : p.Color, TrackBar.Mark.Crashed, isMe);
                        else trackBar.Add(Mathf.Max(0f, p.Runner.Distance), isMe ? NeonUI.Cyan : p.Color, TrackBar.Mark.Running, isMe);
                    }
                goal = game.ChaseTarget >= 0f ? game.ChaseTarget + MultiplayerGame.OutrunMargin : -1f;   // last one standing: beat this
            }
            else if (current == ScreenId.Match && game.Status == MultiplayerGame.State.InRoom && MatchState.Instance != null)
            {
                var ms = MatchState.Instance;
                show = ms.Phase == MatchPhase.Countdown || ms.Phase == MatchPhase.Running;
                if (show)
                    foreach (var np in game.PlayersInOrder)
                    {
                        if (np.RunId != ms.RunNumber || (bool)np.Hidden) continue;   // not in this run
                        bool isMe = np == NetPlayer.Local;
                        Color c = isMe ? NeonUI.Cyan : np.PlayerColor;
                        if (np.Finished) trackBar.Add(game.level.FinishDistance, c, TrackBar.Mark.Finished, isMe);
                        else if (np.Dead) trackBar.Add(np.DeathDistance, c, TrackBar.Mark.Crashed, isMe);
                        else
                        {
                            float d = isMe ? game.runner.Distance : game.level.DistanceOf(np.RealPosition.x);
                            trackBar.Add(Mathf.Max(0f, d), c, TrackBar.Mark.Running, isMe);
                        }
                    }
                goal = game.ChaseTarget >= 0f ? game.ChaseTarget + MultiplayerGame.OutrunMargin : -1f;
            }

            trackBar.End();
            trackBar.SetGoal(show ? goal : -1f);
            trackBar.Show(show);
        }
    }
}
