using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// The strip at the bottom of the screen: start on the left, the finish line on the right,
    /// one marker per runner - a dot while running, an X where they crashed. Shows how much of the
    /// track is left and how the field is spread out. Fill it every frame: Begin, Add each runner, End.
    /// </summary>
    public class TrackBar
    {
        public enum Mark { Running, Crashed, Finished }

        const float Width = 500f, LineHeight = 4f;
        const float DotSize = 10f, MyDotSize = 14f, CrossSize = 11f;

        class Marker
        {
            public RectTransform root;
            public Image dot, ring;
            public RectTransform cross;
            public Image[] crossBars;
        }

        readonly RectTransform root;
        readonly Image progress, goal;
        readonly Marker[] markers;
        int used, mine = -1;

        public TrackBar(RectTransform parent, int capacity)
        {
            root = NeonUI.Node("TrackBar", parent);
            NeonUI.Place(root, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(-8, 10), new Vector2(Width, 26));

            // a dark pill behind it, so it reads over the bright track lines
            var back = NeonUI.Box(root, "Back", NeonUI.Alpha(NeonUI.Bg, 0.72f), NeonUI.Alpha(NeonUI.Border, 0.7f));
            NeonUI.Place(back, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(-14f, 0f), new Vector2(Width + 44f, 26f));
            back.GetComponent<NeonBox>().fill.raycastTarget = false;   // taps go to the game (jump), not the strip

            var line = NeonUI.Img(root, "Line", NeonUI.Fill, NeonUI.Alpha(NeonUI.Muted, 0.35f), true);
            line.pixelsPerUnitMultiplier = 6f;
            NeonUI.Place(line.rectTransform, NeonUI.MidLeft, NeonUI.MidLeft, Vector2.zero, new Vector2(Width, LineHeight));
            // how far you are: the line lights up cyan behind you
            progress = NeonUI.Img(root, "Progress", NeonUI.Fill, NeonUI.Alpha(NeonUI.Cyan, 0.6f), true);
            progress.pixelsPerUnitMultiplier = 6f;
            NeonUI.Place(progress.rectTransform, NeonUI.MidLeft, NeonUI.MidLeft, Vector2.zero, new Vector2(0f, LineHeight));

            // start, distance marks (placed by SetLength), and the finish flag
            Tick(0f, 2f, 12f, NeonUI.Alpha(NeonUI.Muted, 0.8f));
            for (int i = 0; i < marks.Length; i++) marks[i] = Tick(0f, 2f, 8f, NeonUI.Alpha(NeonUI.Muted, 0.6f));
            Tick(Width, 3f, 20f, NeonUI.Yellow);
            SetLength(LevelGenerator.NormalFinish);
            const float sq = 4f;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                {
                    var s = NeonUI.Img(root, "Flag", null, (r + c) % 2 == 0 ? NeonUI.Yellow : NeonUI.Dark, false);
                    NeonUI.Place(s.rectTransform, NeonUI.MidLeft, NeonUI.BottomLeft, new Vector2(Width + 1.5f + c * sq, 2f + r * sq), new Vector2(sq, sq));
                }

            // a goal mark on the line: your best in practice, the distance to beat for the last one standing
            goal = NeonUI.Img(root, "Goal", NeonUI.Fill, NeonUI.Yellow, true);
            goal.pixelsPerUnitMultiplier = 12f;
            NeonUI.Place(goal.rectTransform, NeonUI.MidLeft, NeonUI.Center, Vector2.zero, new Vector2(2f, 14f));
            goal.gameObject.SetActive(false);

            markers = new Marker[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var m = new Marker();
                m.root = NeonUI.Node("Runner" + i, root);
                NeonUI.Place(m.root, NeonUI.MidLeft, NeonUI.Center, Vector2.zero, new Vector2(18f, 18f));
                m.ring = NeonUI.Img(m.root, "Ring", NeonUI.CircleRing, Color.white, false);
                NeonUI.Place(m.ring.rectTransform, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(MyDotSize + 5f, MyDotSize + 5f));
                m.dot = NeonUI.Img(m.root, "Dot", NeonUI.Circle, Color.white, false);
                NeonUI.Place(m.dot.rectTransform, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(DotSize, DotSize));
                m.cross = NeonUI.Node("Cross", m.root);
                NeonUI.Place(m.cross, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(CrossSize, CrossSize));
                m.crossBars = new[]
                {
                    NeonUI.Bar(m.cross, Vector2.zero, CrossSize, 2.5f, 45f, Color.white),
                    NeonUI.Bar(m.cross, Vector2.zero, CrossSize, 2.5f, -45f, Color.white),
                };
                m.root.gameObject.SetActive(false);
                markers[i] = m;
            }
            root.gameObject.SetActive(false);
        }

        float length = LevelGenerator.NormalFinish;
        bool laidOut;
        readonly Image[] marks = new Image[4];

        float X(float distance)
        {
            return Mathf.Clamp01(distance / length) * Width;
        }

        Image Tick(float x, float w, float h, Color c)
        {
            var t = NeonUI.Img(root, "Tick", null, c, false);
            NeonUI.Place(t.rectTransform, NeonUI.MidLeft, NeonUI.Center, new Vector2(x, 0f), new Vector2(w, h));
            return t;
        }

        /// <summary>The finish distance of this run: the strip always spans start to finish.
        /// Marks every kilometre (every 250 m on a short sprint).</summary>
        public void SetLength(float finishDistance)
        {
            if (laidOut && Mathf.Approximately(finishDistance, length)) return;
            laidOut = true;
            length = Mathf.Max(1f, finishDistance);
            float step = length <= 1000f ? 250f : 1000f;
            for (int i = 0; i < marks.Length; i++)
            {
                float d = step * (i + 1);
                bool on = d < length - 1f;
                NeonUI.SetShown(marks[i], on);
                if (on) marks[i].rectTransform.anchoredPosition = new Vector2(X(d), 0f);
            }
        }

        public void Show(bool on) { NeonUI.SetShown(root, on); }

        /// <summary>A yellow mark at this distance (negative: none).</summary>
        public void SetGoal(float distance)
        {
            bool on = distance >= 0f;
            NeonUI.SetShown(goal, on);
            if (on) goal.rectTransform.anchoredPosition = new Vector2(X(distance), 0f);
        }

        public void Begin()
        {
            used = 0;
            mine = -1;
        }

        /// <summary>One runner. Yours is bigger, ringed, and lights the line up to where you are.</summary>
        public void Add(float distance, Color color, Mark mark, bool isMe)
        {
            if (used >= markers.Length) return;
            var m = markers[used];
            if (isMe) mine = used;
            used++;
            NeonUI.SetShown(m.root, true);
            float x = mark == Mark.Finished ? Width : X(distance);
            m.root.anchoredPosition = new Vector2(x, 0f);

            bool crashed = mark == Mark.Crashed;
            NeonUI.SetShown(m.dot, !crashed);
            NeonUI.SetShown(m.cross, crashed);
            NeonUI.SetShown(m.ring, isMe && !crashed);
            if (crashed)
            {
                Color c = NeonUI.Alpha(color, isMe ? 1f : 0.8f);
                foreach (var b in m.crossBars) NeonUI.SetColor(b, c);
            }
            else
            {
                float size = isMe ? MyDotSize : DotSize;
                if (m.dot.rectTransform.sizeDelta.x != size) m.dot.rectTransform.sizeDelta = new Vector2(size, size);
                NeonUI.SetColor(m.dot, isMe ? color : NeonUI.Alpha(color, 0.9f));
                if (isMe) NeonUI.SetColor(m.ring, NeonUI.Alpha(color, 0.5f));
            }
            if (isMe) progress.rectTransform.sizeDelta = new Vector2(x, LineHeight);
        }

        /// <summary>Hides the markers nobody used this frame and keeps yours on top.</summary>
        public void End()
        {
            for (int i = used; i < markers.Length; i++) NeonUI.SetShown(markers[i].root, false);
            if (mine < 0) progress.rectTransform.sizeDelta = new Vector2(0f, LineHeight);
            else if (markers[mine].root.GetSiblingIndex() != root.childCount - 1) markers[mine].root.SetAsLastSibling();
        }
    }
}
