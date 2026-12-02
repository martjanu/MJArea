using MJArena.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Join screen: the public room list and joining with a code.
    public partial class MenuController
    {
        // join
        InputField searchInput, codeInput;
        RectTransform listContent;
        Text listEmpty;
        Button joinCodeBtn;
        bool listDirty = true;
        float nextBrowseAttempt;

        void BuildJoin()
        {
            var s = NewScreen(ScreenId.Join);
            NeonUI.BackHeader(s, "JOIN ROOM", () => Show(ScreenId.Online));

            // left: public rooms
            var column = NeonUI.Node("PublicRooms", s);
            NeonUI.Stretch(column, 24, 294, 84, 16);

            searchInput = NeonUI.Input(column, "Search by room or host name", 24, NeonUI.Body, 16, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, Vector2.zero, new Vector2(100, 44));
            NeonUI.TopStretch((RectTransform)searchInput.transform, 0, 44);
            NeonUI.Stretch(searchInput.textComponent.rectTransform, 40, 16, 0, 0);
            NeonUI.Stretch(searchInput.placeholder.rectTransform, 40, 16, 0, 0);
            var searchIcon = NeonUI.Node("SearchIcon", searchInput.transform);
            NeonUI.Place(searchIcon, NeonUI.MidLeft, NeonUI.Center, new Vector2(22, 0), new Vector2(20, 20));
            NeonUI.IconSearch(searchIcon, Vector2.zero, NeonUI.Muted);
            searchInput.onValueChanged.AddListener(_ => listDirty = true);

            // the same touch scrolling as the other lists
            var scrollRt = NeonUI.Node("List", column);
            NeonUI.Stretch(scrollRt, 0, 0, 54, 0);
            listContent = NeonUI.VerticalScroll(scrollRt, 8f);
            var layout = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = listContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            listEmpty = NeonUI.Label(scrollRt, "", NeonUI.Body, 15, NeonUI.Muted, TextAnchor.MiddleCenter);
            NeonUI.Stretch(listEmpty.rectTransform, 0, 0, 0, 40);

            // right: private room by code
            var panel = NeonUI.Box(s, "PrivatePanel", NeonUI.Surface, NeonUI.Magenta, 0.25f);
            NeonUI.Place(panel, NeonUI.TopRight, NeonUI.TopRight, new Vector2(-24, -84), new Vector2(250, 190));
            NeonUI.Label(panel, "PRIVATE ROOM", NeonUI.Display, 15, NeonUI.Magenta, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(18, -16), new Vector2(214, 22));
            codeInput = NeonUI.Input(panel, "CODE", MultiplayerGame.CodeLength, NeonUI.Display, 26, TextAnchor.MiddleCenter,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(18, -50), new Vector2(214, 56));
            codeInput.onValidateInput += (string t, int i, char c) =>
            {
                c = char.ToUpperInvariant(c);
                return char.IsLetterOrDigit(c) && c < 128 ? c : '\0';
            };
            joinCodeBtn = NeonUI.Button(panel, "JOIN WITH CODE", ButtonStyle.Secondary, 16,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(18, -122), new Vector2(214, 50));
            joinCodeBtn.onClick.AddListener(() => game.JoinRoom(codeInput.text));
        }

        void RebuildRoomList()
        {
            listDirty = false;
            for (int i = listContent.childCount - 1; i >= 0; i--) Destroy(listContent.GetChild(i).gameObject);

            string q = searchInput.text.Trim();
            int shown = 0;
            foreach (var room in game.PublicRooms)
            {
                if (q.Length > 0 && room.Name.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) < 0
                                 && room.Host.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                AddRoomRow(room);
                shown++;
            }

            if (shown > 0) listEmpty.text = "";
            else if (!game.RoomListReceived) listEmpty.text = "Loading rooms...";
            else if (q.Length > 0) listEmpty.text = "No rooms match \"" + q + "\"";
            else listEmpty.text = "No public rooms right now.\nCreate one, or join a friend with a code.";
        }

        void AddRoomRow(RoomListing room)
        {
            var row = NeonUI.Box(listContent, "Room " + room.Code, NeonUI.Surface, NeonUI.Border);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 50;
            le.preferredHeight = 50;
            NeonUI.Label(row, room.Name, NeonUI.BodyBold, 16, NeonUI.TextColor, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(14, -5), new Vector2(260, 22));
            NeonUI.Label(row, "Host: " + room.Host + (room.Sprint ? "  ·  Sprint 1 km" : room.Marathon ? "  ·  Galaxy Run 10 km" : ""), NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(14, -27), new Vector2(260, 18));
            NeonUI.Label(row, room.Players + "/" + room.MaxPlayers, NeonUI.BodyBold, 15, NeonUI.TextColor, TextAnchor.MiddleRight,
                NeonUI.MidRight, NeonUI.MidRight, new Vector2(-100, 0), new Vector2(50, 22));
            if (room.Open && !room.IsFull)
            {
                var b = NeonUI.Button(row, "JOIN", ButtonStyle.Primary, 14,
                    NeonUI.MidRight, NeonUI.MidRight, new Vector2(-8, 0), new Vector2(80, 36));
                string code = room.Code;
                b.onClick.AddListener(() => game.JoinRoom(code));
            }
            else
            {
                NeonUI.Label(row, room.IsFull ? "FULL" : "IN GAME", NeonUI.Display, 12, NeonUI.Muted, TextAnchor.MiddleCenter,
                    NeonUI.MidRight, NeonUI.MidRight, new Vector2(-8, 0), new Vector2(80, 36));
            }
        }

        void UpdateJoin()
        {
            if (!game.IsBrowsing && game.Status == MultiplayerGame.State.Offline && Time.time >= nextBrowseAttempt)
            {
                nextBrowseAttempt = Time.time + 10f;
                game.StartBrowsing();
                listDirty = true;
            }
            if (listDirty) RebuildRoomList();
            NeonUI.SetEnabled(joinCodeBtn, codeInput.text.Trim().Length == MultiplayerGame.CodeLength && game.Status == MultiplayerGame.State.Offline);
            // Enter joins (Unity drops the field's focus on Enter, so this also works right after typing the code)
            if (!codeInput.isFocused && EnterPressed() && joinCodeBtn.interactable) joinCodeBtn.onClick.Invoke();
        }
    }
}
