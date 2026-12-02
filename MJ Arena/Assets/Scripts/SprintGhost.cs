using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fusion;
using MJArena.Net;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The ghost of a run on the flat tracks: SPRINT 1 KM and MARATHON 10 KM (developer 2026-12-01).
    /// Runs are recorded (sprint 15 samples a second, marathon 5: where the runner is, on the ground or not, frozen,
    /// stunned, boxes taken) and replayed by a faint see-through stickman in that run's outfit, with a tall line
    /// through it, from the moment you set off. It is only a picture: nothing touches it, it takes nothing.
    /// Which ghost you race:
    ///   PRACTICE - your own best run on that map (kept on this device, PlayerPrefs "MJArena.SprintGhost.&lt;map&gt;" /
    ///              "MJArena.MarathonGhost.&lt;map&gt;"; your finished runs in matches can set it too);
    ///   BOT MATCH - the fastest run of this match so far, bots included;
    ///   ONLINE    - the fastest run of this match by a person (MatchState.FastestRunner): its owner sends it to
    ///               everyone in small pieces (NetPlayer.RPC_GhostHeader / RPC_GhostPart).
    /// The first run of a match has no match ghost; a new match starts over.
    /// </summary>
    public class SprintGhost : MonoBehaviour
    {
        const string SprintKeyPrefix = "MJArena.SprintGhost.", MarathonKeyPrefix = "MJArena.MarathonGhost.", FullKeyPrefix = "MJArena.FullGhost.";
        const float SprintStep = 1f / 15f, MarathonStep = 1f / 5f;
        /// <summary>1: distances in 1/20 m (sprint records from before); 2: in 1/5 m (up to 13 km: the marathon).</summary>
        const int Version = 2;
        /// <summary>Characters of base64 per network piece (Fusion's RPC payload limit is 512 bytes).</summary>
        public const int PartChars = 200;

        [Serializable]
        class Saved { public int version; public float time, step; public long look, look2; public string frames; }

        struct Frame
        {
            public float d, y;          // track distance; height above the base ground
            public bool grounded, frozen;
            public StunKind stun;
            public byte box;            // a box was opened just before this sample: its effect + 1 (0 = none)
        }

        /// <summary>A finished (or being recorded) run.</summary>
        class Rec
        {
            public LevelGenerator.TrackKind kind;
            public int map;
            public float step, time;
            public Look look;
            public readonly List<Frame> frames = new List<Frame>();
        }

        /// <summary>A runner being recorded this run.</summary>
        class Live
        {
            public RunnerController r;
            public float start, next;
            public int lastBoxes;
            public Rec rec;
            public bool done, started;
            public float ground = float.NaN;   // the full track: the ground under the runner last sample (over a gap)
        }

        static SprintGhost hub;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (hub != null) return;
            var go = new GameObject("SprintGhost");
            DontDestroyOnLoad(go);
            hub = go.AddComponent<SprintGhost>();
        }

        static readonly Dictionary<string, Saved> savedCache = new Dictionary<string, Saved>();

        // ---- this run ----
        readonly Dictionary<RunnerController, Live> lives = new Dictionary<RunnerController, Live>();
        int runSeed;
        bool myRunOn;
        float myStart;

        // ---- the match's fastest run (bot match / online) ----
        Rec matchBest;
        object matchOwner;       // the BotMatch, or the online room's runner
        int lastOnlineRun;
        Rec myLastRec;           // online: my last finished run (sent if it becomes the match's fastest)
        float sentTime = -1f;

        // ---- an incoming ghost (online) ----
        PlayerRef inOwner = PlayerRef.None;
        int inMap, inKind;
        float inTime, inStep;
        Look inLook;
        string[] inParts;
        int inGot;

        // ---- the ghost being shown this run ----
        Rec shown;
        StickmanVisual vis;
        StickmanOutfit outfit;
        FreezeProp ice;
        Transform marker;   // a tall thin line through the ghost, so you always see where it is
        const float MarkerBelow = 1.5f, MarkerAbove = 12f;
        int shownFrame = -1;

        /// <summary>Every kind has a ghost now (developer 2026-12-02: the FULL 2.5 KM too). The flat ones are replayed at
        /// their recorded height; the full track's is new every run (a new seed), so its ghost keeps its height over
        /// the ground under it and is replayed over the ground of the track you run now.</summary>
        static bool Flat(LevelGenerator.TrackKind k) { return true; }
        static bool OverGround(LevelGenerator.TrackKind k) { return k == LevelGenerator.TrackKind.Normal; }
        static float StepOf(LevelGenerator.TrackKind k) { return k == LevelGenerator.TrackKind.Marathon ? MarathonStep : SprintStep; }
        static string KeyOf(LevelGenerator.TrackKind k, int map) { return (k == LevelGenerator.TrackKind.Marathon ? MarathonKeyPrefix : k == LevelGenerator.TrackKind.Normal ? FullKeyPrefix : SprintKeyPrefix) + map; }

        /// <summary>The ground's top under x (the last one found over a gap).</summary>
        float GroundUnder(LevelGenerator lv, float x, ref float last)
        {
            float g = lv.GroundTopAt(x);
            if (float.IsNaN(g)) g = float.IsNaN(last) ? lv.baseGroundY : last;
            last = g;
            return g;
        }
        float playGround = float.NaN;

        /// <summary>Your saved best time on a sprint map (0 = none yet).</summary>
        public static float BestTime(int map) { return BestTime(LevelGenerator.TrackKind.Sprint, map); }
        public static float BestTime(LevelGenerator.TrackKind kind, int map)
        {
            var s = Load(kind, map);
            return s != null ? s.time : 0f;
        }

        static Saved Load(LevelGenerator.TrackKind kind, int map)
        {
            string key = KeyOf(kind, map);
            Saved s;
            if (savedCache.TryGetValue(key, out s)) return s;
            s = null;
            try
            {
                string json = PlayerPrefs.GetString(key, "");
                if (json.Length > 0)
                {
                    s = JsonUtility.FromJson<Saved>(json);
                    if (s == null || (s.version != 1 && s.version != 2) || s.time <= 0f) s = null;
                    else if (s.step <= 0f) s.step = SprintStep;   // (version 1 records were all 15 Hz sprints)
                }
            }
            catch { s = null; }
            savedCache[key] = s;
            return s;
        }

        void LateUpdate()
        {
            var g = MultiplayerGame.Instance;
            var lv = g != null ? g.level : null;
            if (g == null || lv == null) { ClearRun(); Show(false); return; }
            bool practice = g.Status == MultiplayerGame.State.Practice;
            bool botMatch = g.Status == MultiplayerGame.State.BotMatch;
            bool online = g.Status == MultiplayerGame.State.InRoom;
            TrackMatch(g, botMatch, online);
            if (!(practice || botMatch || online) || !Flat(lv.Kind) || g.runner == null) { ClearRun(); Show(false); return; }
            if (lv.CurrentSeed != runSeed) { ClearRun(); runSeed = lv.CurrentSeed; }

            // who is recorded: you always; in a bot match the bots too (the match's fastest run may be theirs)
            Record(g.runner, lv, true);
            if (botMatch && g.Bots != null) foreach (var p in g.Bots.Players) if (p.IsBot) Record(p.Runner, lv, false);

            // the ghost runs from your own set-off
            var r = g.runner;
            if (!myRunOn && r.IsRunning && !r.IsDead && !r.Finished)
            {
                myRunOn = true;
                myStart = Time.time;
                shownFrame = -1;
                shown = Pick(practice, lv);
            }
            if (myRunOn && (r.IsDead || (!r.IsRunning && !r.Finished))) myRunOn = false;
            bool on = myRunOn && !r.Finished && shown != null && shown.frames.Count > 1;
            Show(on);
            if (on) Play(Time.time - myStart, lv);
        }

        void ClearRun() { lives.Clear(); myRunOn = false; runSeed = 0; }

        /// <summary>A new match (or out of one): forget the last match's fastest run.</summary>
        void TrackMatch(MultiplayerGame g, bool botMatch, bool online)
        {
            object owner = botMatch ? (object)g.Bots : online ? (object)g.Runner : null;
            var ms = MatchState.Instance;
            bool newOnlineMatch = online && ms != null && ms.RunNumber > 0 && ms.RunNumber < lastOnlineRun;
            if (online && ms != null && ms.Phase != MatchPhase.Waiting) lastOnlineRun = ms.RunNumber;
            if (online && ms != null && ms.Phase == MatchPhase.Waiting) lastOnlineRun = int.MaxValue;   // (the next run 1 is a new match)
            if (owner != matchOwner || newOnlineMatch)
            {
                matchOwner = owner;
                matchBest = null;
                myLastRec = null;
                sentTime = -1f;
            }
            if (online && ms != null) ShareIfFastest(ms);
        }

        Rec Pick(bool practice, LevelGenerator lv)
        {
            if (practice)
            {
                var s = Load(lv.Kind, Maps.Active);
                if (s == null) return null;
                var rec = new Rec { kind = lv.Kind, map = Maps.Active, step = s.step, time = s.time, look = new Look(s.look, s.look2) };
                return Unpack(s.frames, s.version, rec.frames) ? rec : null;
            }
            return matchBest != null && matchBest.kind == lv.Kind && matchBest.map == Maps.Active ? matchBest : null;
        }

        // ---------- recording ----------

        void Record(RunnerController r, LevelGenerator lv, bool mine)
        {
            if (r == null) return;
            Live l;
            if (!lives.TryGetValue(r, out l))
            {
                // from the set-off only: seen waiting at the line (anywhere on it - on the full track the start line
                // reaches ~45 m ahead), or seen running within its first metres
                if (r.IsDead || r.Finished) return;
                if (r.IsRunning && r.Distance > 5f) return;
                l = new Live { r = r, start = Time.time, next = 0f, lastBoxes = r.BoxesTaken, started = r.IsRunning };
                l.rec = new Rec { kind = lv.Kind, map = Maps.Active, step = StepOf(lv.Kind), look = r.Outfit != null ? r.Outfit.look : Look.Classic };
                lives[r] = l;
            }
            if (l.done) return;
            if (!l.started)
            {
                if (r.IsDead) { l.done = true; return; }
                if (!r.IsRunning) return;   // still waiting at the line
                l.started = true;
                l.start = Time.time;
                l.next = 0f;
                l.lastBoxes = r.BoxesTaken;
            }
            if (r.IsDead || (!r.IsRunning && !r.Finished)) { l.done = true; return; }   // crashed or reset: no record
            float t = Time.time - l.start;
            if (r.Finished)
            {
                if (l.rec.frames.Count > 0 && l.rec.frames[l.rec.frames.Count - 1].d < r.Distance) Sample(l, lv);
                l.done = true;
                l.rec.time = r.CrossTime - l.start;
                if (l.rec.time > 0f && l.rec.frames.Count > 10) Finished(l.rec, mine);
                return;
            }
            // one sample per step of time, however long the frame (a slow frame - or a test at x8 - must not squeeze
            // the run: the replay plays one frame per step)
            int guard = 0;
            while (t >= l.next && guard++ < 20) { l.next += l.rec.step; Sample(l, lv); }
        }

        void Sample(Live l, LevelGenerator lv)
        {
            var r = l.r;
            var f = new Frame
            {
                d = r.Distance,
                y = r.transform.position.y - (OverGround(l.rec.kind) ? GroundUnder(lv, r.transform.position.x, ref l.ground) : lv.baseGroundY),
                grounded = r.IsGrounded,
                frozen = r.IsFrozen,
                stun = r.Stun,
            };
            if (r.BoxesTaken > l.lastBoxes) f.box = (byte)((int)r.LastBoxEffect + 1);
            l.lastBoxes = r.BoxesTaken;
            l.rec.frames.Add(f);
        }

        /// <summary>A recorded run reached the line: your best? the match's fastest?</summary>
        void Finished(Rec rec, bool mine)
        {
            var g = MultiplayerGame.Instance;
            if (mine && PlayerStats.Counting)   // (never from a test run)
            {
                float best = BestTime(rec.kind, rec.map);
                if (best <= 0f || rec.time < best) SaveLocal(rec);
            }
            if (g.Status == MultiplayerGame.State.BotMatch)
            {
                if (matchBest == null || rec.time < matchBest.time) matchBest = rec;   // bots too
            }
            else if (g.Status == MultiplayerGame.State.InRoom && mine) myLastRec = rec;   // shared if the host names it the fastest
        }

        // ---------- packing (2 + 2 + 1 + 1 bytes a frame, base64) ----------

        static string Pack(List<Frame> frames)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            foreach (var f in frames)
            {
                w.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(f.d * 5f), 0, ushort.MaxValue));
                w.Write((short)Mathf.Clamp(Mathf.RoundToInt(f.y * 100f), short.MinValue, short.MaxValue));
                w.Write((byte)((f.grounded ? 1 : 0) | (f.frozen ? 2 : 0) | ((int)f.stun << 2)));
                w.Write(f.box);
            }
            return Convert.ToBase64String(ms.ToArray());
        }

        static bool Unpack(string data, int version, List<Frame> into)
        {
            into.Clear();
            float scale = version == 1 ? 20f : 5f;
            try
            {
                var r = new BinaryReader(new MemoryStream(Convert.FromBase64String(data)));
                long n = r.BaseStream.Length / 6;
                for (long i = 0; i < n; i++)
                {
                    var f = new Frame();
                    f.d = r.ReadUInt16() / scale;
                    f.y = r.ReadInt16() / 100f;
                    byte flags = r.ReadByte();
                    f.grounded = (flags & 1) != 0;
                    f.frozen = (flags & 2) != 0;
                    f.stun = (StunKind)(flags >> 2);
                    f.box = r.ReadByte();
                    into.Add(f);
                }
                return into.Count > 1;
            }
            catch { into.Clear(); return false; }
        }

        void SaveLocal(Rec rec)
        {
            var s = new Saved { version = Version, time = rec.time, step = rec.step, look = rec.look.code, look2 = rec.look.code2, frames = Pack(rec.frames) };
            string key = KeyOf(rec.kind, rec.map);
            PlayerPrefs.SetString(key, JsonUtility.ToJson(s));
            PlayerPrefs.Save();
            savedCache[key] = s;
        }

        // ---------- online: the match's fastest run goes to everyone ----------

        /// <summary>The host named my run the match's fastest: my machine sends it to every other person in the room.</summary>
        void ShareIfFastest(MatchState ms)
        {
            var me = NetPlayer.Local;
            if (me == null || myLastRec == null || ms.FastestRunner != me.Owner || ms.FastestRunTime <= 0f) return;
            if (Mathf.Abs(ms.FastestRunTime - myLastRec.time) > 0.5f || Mathf.Abs(sentTime - ms.FastestRunTime) < 0.001f) return;
            sentTime = ms.FastestRunTime;
            matchBest = myLastRec;   // (I race my own fastest run too)
            string data = Pack(myLastRec.frames);
            int parts = (data.Length + PartChars - 1) / PartChars;
            foreach (var np in NetPlayer.All)
            {
                if (np == null || np == me || np.IsBot || np.Object == null || !np.Object.IsValid) continue;
                me.RPC_GhostHeader(np.Owner, (int)myLastRec.kind, myLastRec.map, myLastRec.time, myLastRec.step, myLastRec.look.code, myLastRec.look.code2, parts);
                for (int i = 0; i < parts; i++)
                    me.RPC_GhostPart(np.Owner, myLastRec.map, myLastRec.time, i, data.Substring(i * PartChars, Mathf.Min(PartChars, data.Length - i * PartChars)));
            }
        }

        /// <summary>A ghost is coming from `from`: get ready for its pieces.</summary>
        public static void OnHeader(PlayerRef from, int kind, int map, float time, float step, long look, long look2, int parts)
        {
            if (hub == null || parts <= 0 || parts > 4000) return;
            hub.inOwner = from; hub.inKind = kind; hub.inMap = map; hub.inTime = time; hub.inStep = step;
            hub.inLook = new Look(look, look2);
            hub.inParts = new string[parts];
            hub.inGot = 0;
        }

        /// <summary>One piece of the ghost from `from`; the last one makes it the match's fastest run to race.</summary>
        public static void OnPart(PlayerRef from, int map, float time, int index, string data)
        {
            if (hub == null || hub.inParts == null || from != hub.inOwner || map != hub.inMap || Mathf.Abs(time - hub.inTime) > 0.001f) return;
            if (index < 0 || index >= hub.inParts.Length || hub.inParts[index] != null) return;
            hub.inParts[index] = data ?? "";
            hub.inGot++;
            if (hub.inGot < hub.inParts.Length) return;
            var sb = new StringBuilder();
            foreach (var p in hub.inParts) sb.Append(p);
            hub.inParts = null;
            var rec = new Rec { kind = (LevelGenerator.TrackKind)hub.inKind, map = hub.inMap, step = hub.inStep > 0f ? hub.inStep : SprintStep, time = hub.inTime, look = hub.inLook };
            if (Unpack(sb.ToString(), Version, rec.frames)) hub.matchBest = rec;
        }

        /// <summary>For tests: the match's fastest run held here.</summary>
        public static string MatchInfo { get { return hub == null || hub.matchBest == null ? "none" : hub.matchBest.kind + " map " + hub.matchBest.map + " " + hub.matchBest.time.ToString("0.00") + "s frames " + hub.matchBest.frames.Count; } }
        public static bool Showing { get { return hub != null && hub.shown != null && hub.vis != null && hub.vis.gameObject.activeSelf; } }

        // ---------- the ghost on screen ----------

        void Show(bool on)
        {
            if (!on)
            {
                if (vis != null && vis.gameObject.activeSelf) vis.gameObject.SetActive(false);
                if (marker != null && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
                ClearIce();
                return;
            }
            if (vis == null)
            {
                var go = new GameObject("SprintGhostRunner");
                go.transform.SetParent(transform, false);
                vis = go.AddComponent<StickmanVisual>();
                vis.SetColor(new Color(0.75f, 0.85f, 1f), 0.9f, 0.32f);
                vis.SetSortingOffset(-20);   // behind every real runner
                outfit = go.AddComponent<StickmanOutfit>();
            }
            if (marker == null)
            {
                var lr = NeonDraw.Line(transform, "SprintGhostLine", NeonDraw.Hdr(new Color(0.75f, 0.85f, 1f), 1.3f, 0.45f), 0.05f, false,
                    new[] { new Vector3(0f, -MarkerBelow), new Vector3(0f, MarkerAbove) }, -15);
                marker = lr.transform;
            }
            if (!vis.gameObject.activeSelf) vis.gameObject.SetActive(true);
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);
            outfit.look = shown.look;
        }

        void Play(float t, LevelGenerator lv)
        {
            var best = shown.frames;
            float pos = t / shown.step;
            int i = Mathf.Clamp(Mathf.FloorToInt(pos), 0, best.Count - 1);
            int j = Mathf.Min(i + 1, best.Count - 1);
            float k = Mathf.Clamp01(pos - i);
            var a = best[i];
            var b = best[j];
            bool finished = Mathf.FloorToInt(pos) >= best.Count - 1;
            float d = Mathf.Lerp(a.d, b.d, k), y = Mathf.Lerp(a.y, b.y, k);
            float gx = lv.XOf(d), ground = OverGround(shown.kind) ? GroundUnder(lv, gx, ref playGround) : lv.baseGroundY;
            vis.transform.position = new Vector3(gx, ground + y, 0f);
            marker.position = new Vector3(gx, ground, 0f);   // the line stays upright on the ground below it
            float speed = finished ? 0f : Mathf.Max(0f, (b.d - a.d) / shown.step);
            vis.SetState(a.grounded, speed, !finished && !a.frozen);
            vis.Dancing = finished;
            vis.Stun = a.stun;
            vis.Board = lv.IsMarathon ? StickmanVisual.BoardPose.Riding : StickmanVisual.BoardPose.None;
            int fz = shown.look[CosmeticSlot.Freeze];
            vis.Frozen = a.frozen ? EffectSkins.PoseFor(fz) : StickmanVisual.FrozenPose.None;
            if (a.frozen && ice == null) ice = EffectSkins.MakeFreeze(vis.transform, fz, 0.35f, 5, 12);
            else if (!a.frozen) ClearIce();
            // a box opened by the ghost: a small puff in that effect's colour (once per sample passed)
            for (int f = shownFrame + 1; f <= i && f < best.Count; f++)
                if (best[f].box > 0 && !lv.IsMarathon) Explosion.Spawn(vis.transform.position, BoxEffects.ColorOf((BoxEffect)(best[f].box - 1)), 1f, 0.25f);
            shownFrame = Mathf.Max(shownFrame, i);
        }

        void ClearIce()
        {
            if (ice != null) { Destroy(ice.gameObject); ice = null; }
            if (vis != null) vis.Frozen = StickmanVisual.FrozenPose.None;
        }
    }
}
