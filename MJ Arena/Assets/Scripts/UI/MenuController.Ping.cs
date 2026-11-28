using MJArena.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Ping (round trip to the Photon server) in the top-right corner, under the gear and the X, while you are in an
    // online room or racing in one. Lime under 80 ms, yellow under 150 ms, magenta (red) above.
    public partial class MenuController
    {
        Text pingLabel;
        float pingNextUpdate;
        int pingShown = -1;
        const float PingRefreshSeconds = 0.5f;
        const int PingGood = 80, PingOk = 150;

        void BuildPing()
        {
            pingLabel = NeonUI.Label(root, "", NeonUI.BodyBold, 13, NeonUI.Muted, TextAnchor.MiddleRight,
                NeonUI.TopRight, NeonUI.TopRight, new Vector2(-16, -58), new Vector2(120, 18));
            pingLabel.raycastTarget = false;
            pingLabel.gameObject.SetActive(false);
        }

        void UpdatePing()
        {
            if (pingLabel == null) return;
            var net = game.Runner;
            bool online = game.Status == MultiplayerGame.State.InRoom && net != null && net.IsRunning
                          && (current == ScreenId.Room || current == ScreenId.Match);
            NeonUI.SetShown(pingLabel, online);
            if (!online) { pingShown = -1; return; }
            if (Time.unscaledTime < pingNextUpdate) return;
            pingNextUpdate = Time.unscaledTime + PingRefreshSeconds;
            int ms = Mathf.RoundToInt((float)(net.GetPlayerRtt(net.LocalPlayer) * 1000.0));
            if (ms == pingShown) return;
            pingShown = ms;
            pingLabel.text = ms + " ms";
            pingLabel.color = ms < PingGood ? NeonUI.Lime : (ms < PingOk ? NeonUI.Yellow : NeonUI.Magenta);
        }
    }
}
