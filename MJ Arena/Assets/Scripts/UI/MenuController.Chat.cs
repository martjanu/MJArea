using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // CHAT with a friend (developer 2026-11-14): CHAT on a friend's row opens a panel over the FRIENDS screen with the
    // conversation (yours on the right in cyan, theirs on the left in magenta), a text field and SEND. Messages reach
    // online friends only; the history (last 50 per friend) is kept in your account (FriendChat, Cloud Save), so every
    // device you log in on shows it. Unread counts show on the CHAT buttons and the main menu's FRIENDS button.
    public partial class MenuController
    {
        class ChatBubble { public RectTransform root; public Text text; public Image fill; }

        RectTransform chatPanel, chatContent;
        ScrollRect chatScroll;
        Text chatTitle, chatNote;
        InputField chatInput;
        Button chatSend, friendsMenuButton;
        readonly List<ChatBubble> chatBubbles = new List<ChatBubble>();
        string chatId = "", chatNick = "";
        bool chatDirty;
        int shownUnread = -1;

        const float ChatBubbleMaxW = 430f, ChatPad = 8f, ChatGap = 6f;

        void BuildChat(RectTransform screen)
        {
            chatPanel = NeonUI.Box(screen, "Chat", NeonUI.Surface, NeonUI.Border);
            // exactly over the two cards (top 78, 290 tall, full width less 24 each side) on any screen shape
            chatPanel.anchorMin = new Vector2(0f, 1f); chatPanel.anchorMax = new Vector2(1f, 1f); chatPanel.pivot = new Vector2(0.5f, 1f);
            chatPanel.offsetMin = new Vector2(24f, -78f - 290f); chatPanel.offsetMax = new Vector2(-24f, -78f);
            var back = NeonUI.Button(chatPanel, "< BACK", ButtonStyle.Ghost, 12, NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(8, -6), new Vector2(84, 30), Sfx.Back);
            back.onClick.AddListener(CloseChat);
            chatTitle = NeonUI.Label(chatPanel, "", NeonUI.Display, 15, NeonUI.Cyan, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(104, -6), new Vector2(380, 30));
            chatTitle.supportRichText = true;

            // Google Play: chat between players needs REPORT and BLOCK (both ask first; a report also blocks)
            var block = NeonUI.Button(chatPanel, "BLOCK", ButtonStyle.Ghost, 11, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-8, -6), new Vector2(76, 30), Sfx.Back);
            block.onClick.AddListener(() =>
            {
                string id = chatId, nick = chatNick;
                ShowChoice("BLOCK " + nick + "?\nThey stop being your friend and can't write to you.", "BLOCK", "CANCEL", () =>
                {
                    Friends.Block(id, m => ShowPopup(m));
                    CloseChat();
                });
            });
            var report = NeonUI.Button(chatPanel, "REPORT", ButtonStyle.Ghost, 11, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-90, -6), new Vector2(84, 30), Sfx.Back);
            report.onClick.AddListener(() =>
            {
                string id = chatId, nick = chatNick;
                ShowChoice("REPORT " + nick + "?\nFor bad language, bullying or anything unsafe. They are blocked too.", "REPORT", "CANCEL", () =>
                {
                    Friends.ReportPlayer(id, nick, "chat", m => ShowPopup(m));
                    CloseChat();
                });
            });

            var area = NeonUI.Node("Messages", chatPanel);
            NeonUI.Stretch(area, 8, 8, 42, 56);
            chatContent = NeonUI.VerticalScroll(area, 6f);
            chatScroll = area.GetComponent<ScrollRect>();

            chatNote = NeonUI.Label(area, "", NeonUI.Body, 13, NeonUI.Muted, TextAnchor.MiddleCenter);
            NeonUI.Stretch(chatNote.rectTransform, 20, 20, 0, 0);
            chatNote.raycastTarget = false;

            chatInput = NeonUI.Input(chatPanel, "Write a message...", FriendChat.MaxLength, NeonUI.Body, 14, TextAnchor.MiddleLeft,
                NeonUI.BottomLeft, NeonUI.BottomLeft, new Vector2(8, 8), new Vector2(560, 40));
            // (stretches with the panel, always leaving room for SEND)
            var irt = chatInput.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(1f, 0f); irt.pivot = new Vector2(0f, 0f);
            irt.offsetMin = new Vector2(8f, 8f); irt.offsetMax = new Vector2(-128f, 48f);
            chatInput.onEndEdit.AddListener(t =>
            {
                // Enter on a keyboard sends (on phones the on-screen keyboard's Done only closes it)
                if (EnterPressed()) SendChat();
            });
            chatSend = NeonUI.Button(chatPanel, "SEND", ButtonStyle.Primary, 14, NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-8, 8), new Vector2(110, 40));
            chatSend.onClick.AddListener(SendChat);

            chatPanel.gameObject.SetActive(false);
            FriendChat.Changed += () => { chatDirty = true; friendsDirty = true; };
        }

        void OpenChat(string id, string nick)
        {
            chatId = id; chatNick = nick;
            chatInput.text = "";
            NeonUI.SetText(chatNote, "");
            chatPanel.gameObject.SetActive(true);
            chatPanel.SetAsLastSibling();
            FriendChat.MarkRead(id);
            RefreshChat(true);
        }

        void CloseChat()
        {
            chatId = "";
            chatPanel.gameObject.SetActive(false);
            friendsDirty = true;
        }

        bool ChatFriendOnline()
        {
            foreach (var f in Friends.List()) if (f.id == chatId) return f.online;
            return false;
        }

        void SendChat()
        {
            if (chatId.Length == 0) return;
            string text = chatInput.text;
            if (text.Trim().Length == 0) return;
            NeonUI.SetEnabled(chatSend, false);
            string id = chatId;
            FriendChat.Send(id, chatNick, text, err =>
            {
                NeonUI.SetEnabled(chatSend, true);
                if (err.Length == 0) { if (chatId == id) chatInput.text = ""; }
                else NeonUI.SetText(chatNote, err);
            });
        }

        void RefreshChat(bool toBottom)
        {
            chatDirty = false;
            if (chatId.Length == 0) return;
            bool online = ChatFriendOnline();
            chatTitle.text = chatNick + "  <size=11><color=#" + ColorUtility.ToHtmlStringRGB(online ? NeonUI.Lime : NeonUI.Muted) + ">"
                             + (online ? "ONLINE" : "OFFLINE") + "</color></size>";
            chatInput.interactable = online;
            NeonUI.SetEnabled(chatSend, online);
            if (chatInput.placeholder is Text) ((Text)chatInput.placeholder).text = online ? "Write a message..." : chatNick + " is offline - messages reach online friends only";

            var th = FriendChat.Get(chatId);
            var lines = th != null ? th.lines : new List<FriendChat.Line>();
            if (lines.Count == 0 && chatNote.text.Length == 0) NeonUI.SetText(chatNote, "No messages yet. Say hi!");
            else if (lines.Count > 0 && chatNote.text == "No messages yet. Say hi!") NeonUI.SetText(chatNote, "");

            float width = chatContent.rect.width > 10f ? chatContent.rect.width : 760f;
            float y = 0f;
            for (int i = 0; i < Mathf.Max(lines.Count, chatBubbles.Count); i++)
            {
                if (i >= lines.Count) { chatBubbles[i].root.gameObject.SetActive(false); continue; }
                var b = i < chatBubbles.Count ? chatBubbles[i] : MakeBubble();
                var l = lines[i];
                b.root.gameObject.SetActive(true);
                b.text.text = l.text;
                // size the bubble to its text (wrapped at ChatBubbleMaxW)
                float maxText = Mathf.Min(ChatBubbleMaxW, width * 0.75f) - ChatPad * 2f;
                var gen = b.text.cachedTextGeneratorForLayout;
                float tw = Mathf.Min(maxText, gen.GetPreferredWidth(l.text, b.text.GetGenerationSettings(new Vector2(maxText, 0f))) / b.text.pixelsPerUnit + 2f);
                float th2 = gen.GetPreferredHeight(l.text, b.text.GetGenerationSettings(new Vector2(tw, 0f))) / b.text.pixelsPerUnit;
                float bw = tw + ChatPad * 2f, bh = Mathf.Max(28f, th2 + ChatPad * 1.5f);
                b.root.anchorMin = b.root.anchorMax = new Vector2(l.mine ? 1f : 0f, 1f);
                b.root.pivot = new Vector2(l.mine ? 1f : 0f, 1f);
                b.root.sizeDelta = new Vector2(bw, bh);
                b.root.anchoredPosition = new Vector2(l.mine ? -6f : 2f, -y);
                var nb = b.root.GetComponent<NeonBox>();
                Color c = l.mine ? NeonUI.Cyan : NeonUI.Magenta;
                if (nb != null) { nb.fill.color = NeonUI.Alpha(c, 0.14f); if (nb.border != null) nb.border.color = NeonUI.Alpha(c, 0.7f); }
                b.text.alignment = l.mine ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                y += bh + ChatGap;
            }
            chatContent.sizeDelta = new Vector2(0f, y);
            if (toBottom)
            {
                Canvas.ForceUpdateCanvases();
                chatScroll.verticalNormalizedPosition = 0f;
            }
        }

        ChatBubble MakeBubble()
        {
            var b = new ChatBubble();
            b.root = NeonUI.Box(chatContent, "Bubble", NeonUI.Alpha(NeonUI.Cyan, 0.14f), NeonUI.Alpha(NeonUI.Cyan, 0.7f));
            b.text = NeonUI.Label(b.root, "", NeonUI.Body, 14, NeonUI.TextColor, TextAnchor.MiddleLeft);
            NeonUI.Stretch(b.text.rectTransform, ChatPad, ChatPad, 2f, 2f);
            b.text.horizontalOverflow = HorizontalWrapMode.Wrap;
            b.text.supportRichText = false;
            b.text.raycastTarget = false;
            chatBubbles.Add(b);
            return b;
        }

        /// <summary>Every frame: redraw an open chat when something changed (a new message is read at once), keep the
        /// main menu's FRIENDS button showing your unread count.</summary>
        void UpdateChat()
        {
            if (chatPanel != null && chatPanel.gameObject.activeSelf)
            {
                if (current != ScreenId.Friends) CloseChat();
                else if (chatDirty)
                {
                    FriendChat.MarkRead(chatId);
                    RefreshChat(true);
                }
            }
            if (friendsMenuButton != null)
            {
                int n = FriendChat.UnreadTotal();
                if (n != shownUnread)
                {
                    shownUnread = n;
                    NeonUI.SetText(friendsMenuButton, n > 0 ? "FRIENDS (" + n + ")" : "FRIENDS");
                }
            }
        }
    }
}
