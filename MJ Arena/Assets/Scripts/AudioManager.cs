using UnityEngine;

namespace MJArena
{
    public enum Sfx { Jump, JumpHigh, Land, Crash, Tick, Go, Click, Back, RunResults, NewBest, Winner,
        FxShield, FxDouble, FxFog, FxTeleport, Explosion, FxLife, FxRevive, FxBoost, FxFreeze, FxCrack, FxThaw, Finish,
        // DARK MAGE styles
        DmLightning, DmPages, DmTeleport, DmShield, DmLevitate, DmFog, DmBox, DmRune,
        // SPARTAN styles
        SpImpact, SpClang, SpArrows, SpWhoosh, SpShatter, SpScrape, SpFanfare,
        // the whole DARK MAGE set worn (a missing file falls back to the normal sound, see SetSound)
        DmJump, DmLand, DmCrash, DmFinish, DmUnlock, DmGoFlames, DmGoBlow, DmCroak,
        // SPARTAN v2 (docs/design/SPARTAN_PLAN.md): the set's own sound for every event
        SpJump, SpLand, SpBox, SpShieldOn, SpShieldBreak, SpLightning, SpSoapDrop, SpSlip, SpFreezeStart, SpFreezeEnd,
        SpTeleport, SpFog, SpCrash, SpFinish, SpCountThis, SpCountIs, SpSparta, SpUnlock, SpThisIs,
        // SPEED BOOST / LOSER BOOST in a full unique set
        DmSpeed, DmLoser, SpSpeed, SpLoser,
        // SPARTA map (docs/design/SPARTA_MAP_SPEC.md 7)
        PassPush, PassLaunch, PassHedge, PassVent, PassHorn, PassArrows, PassImmortal, PassWave, PassRock, PassRumble,
        PassHooves, PassWarHorn, PassRoar, PassStep,
        // MARATHON pursuit: the starting pistol for each runner setting off
        StartGun,
        // MARATHON boxes: STAMINA (heartbeat + rising chime) and a kept SPEED BOOST (charging sweep)
        Stamina, BoostCharge }
    public enum Music { None, Menu, Game, Sprint, Customize }

    /// <summary>Whose music plays: the normal tracks, or a unique set's own (menu / room, race, final sprint, victory).</summary>
    public enum MusicSet { Normal, DarkMage, Spartan, SpartaMap }

    /// <summary>
    /// All game audio: one-shot effects and two music tracks with a crossfade.
    /// Created automatically on startup; clips live in Resources/Audio.
    /// Volumes are saved in PlayerPrefs (0..1).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        const string MusicKey = "MJArena.MusicVolume";
        const string SfxKey = "MJArena.SfxVolume";
        const float FadeSeconds = 1.2f;

        static AudioManager inst;
        static readonly string[] SfxFiles =
            { "jump", "jump_high", "land", "crash", "tick", "go", "click", "back", "run_results", "new_best", "winner",
              "fx_shield", "fx_double", "fx_fog", "fx_teleport", "fx_explosion",
              "fx_life", "fx_revive", "fx_boost", "fx_freeze", "fx_crack", "fx_thaw", "finish",
              "fx_dm_lightning", "fx_dm_pages", "fx_dm_teleport", "fx_dm_shield", "fx_dm_levitate", "fx_dm_fog", "fx_dm_box", "fx_dm_rune",
              "fx_sp_impact", "fx_sp_clang", "fx_sp_arrows", "fx_sp_whoosh", "fx_sp_shatter", "fx_sp_scrape", "fx_sp_fanfare",
              "fx_dm_jump", "fx_dm_land", "fx_dm_crash", "fx_dm_finish", "fx_dm_unlock", "fx_dm_goflames", "fx_dm_goblow", "fx_dm_croak",
              "fx_sp2_jump", "fx_sp2_land", "fx_sp2_box", "fx_sp2_shield_on", "fx_sp2_shield_break", "fx_sp2_lightning", "fx_sp2_soap_drop",
              "fx_sp2_slip", "fx_sp2_freeze_start", "fx_sp2_freeze_end", "fx_sp2_teleport", "fx_sp2_fog", "fx_sp2_crash", "fx_sp2_finish",
              "fx_sp2_count_this", "fx_sp2_count_is", "fx_sp2_sparta", "fx_sp2_unlock", "fx_sp2_this_is",
              "fx_dm_speed", "fx_dm_loser", "fx_sp2_speed", "fx_sp2_loser",
              "fx_pass_push", "fx_pass_launch", "fx_pass_hedge", "fx_pass_vent", "fx_pass_horn", "fx_pass_arrows", "fx_pass_immortal",
              "fx_pass_wave", "fx_pass_rock", "fx_pass_rumble", "fx_pass_hooves", "fx_pass_warhorn", "fx_pass_roar", "fx_pass_step",
              "fx_start_gun", "fx_stamina", "fx_boost_charge" };
        static readonly float[] SfxGain =
            { 0.55f, 0.45f, 0.35f, 0.9f, 0.6f, 0.75f, 0.45f, 0.45f, 0.75f, 0.8f, 0.85f,
              0.7f, 0.65f, 0.7f, 0.7f, 0.95f,
              0.7f, 0.8f, 0.7f, 0.75f, 0.7f, 0.8f, 0.9f,
              0.75f, 0.6f, 0.7f, 0.75f, 0.65f, 0.7f, 0.7f, 0.7f,
              0.8f, 0.65f, 0.7f, 0.75f, 0.75f, 0.6f, 0.8f,
              0.5f, 0.45f, 0.9f, 0.85f, 0.85f, 0.6f, 0.75f, 0.7f,
              0.45f, 0.45f, 0.7f, 0.7f, 0.75f, 0.8f, 0.6f, 0.65f, 0.7f, 0.65f,
              0.7f, 0.7f, 0.85f, 0.9f, 0.8f, 0.8f, 1f, 0.85f, 0.9f,
              0.75f, 0.75f, 0.75f, 0.75f,
              0.7f, 0.75f, 0.55f, 0.6f, 0.7f, 0.7f, 0.65f, 0.65f, 0.7f, 0.55f, 0.55f, 0.85f, 0.9f, 0.3f,
              0.85f, 0.55f, 0.5f };

        AudioClip[] clips;
        AudioClip menuClip, gameClip;
        // a unique set's own tracks: [set][menu, race, sprint, victory jingle]; a missing one falls back to the normal track
        readonly AudioClip[][] setClips = new AudioClip[4][];
        static readonly string[] SetPrefix = { null, "music_dm_", "music_sp_", "music_pass_" };
        // the SPARTA map's race track grows with distance: extra stems looped in sync with it (drums, horns, choir)
        static readonly string[] LayerFiles = { "music_pass_drums", "music_pass_horns", "music_pass_choir" };
        /// <summary>SPARTA map: how loud each extra layer should be (0..1; set every frame by the menu).</summary>
        public static readonly float[] LayerTargets = new float[3];
        readonly AudioClip[] layerClips = new AudioClip[3];
        readonly AudioSource[] layers = new AudioSource[3];
        static readonly string[] SetTrack = { "menu", "race", "sprint", "victory", "customize" };
        MusicSet currentSet = MusicSet.Normal;
        readonly AudioSource[] music = new AudioSource[2];
        AudioSource[] pool;
        int nextVoice, activeMusic;
        Music current = Music.None;

        // read from PlayerPrefs once, then kept here (music fades read it every frame)
        static float musicVolume = -1f, sfxVolume = -1f;

        public static float MusicVolume
        {
            get { if (musicVolume < 0f) musicVolume = PlayerPrefs.GetFloat(MusicKey, 0.7f); return musicVolume; }
            set { musicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, musicVolume); PlayerPrefs.Save(); }
        }

        public static float SfxVolume
        {
            get { if (sfxVolume < 0f) sfxVolume = PlayerPrefs.GetFloat(SfxKey, 0.8f); return sfxVolume; }
            set { sfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, sfxVolume); PlayerPrefs.Save(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { Ensure(); }

        static AudioManager Ensure()
        {
            if (inst == null)
            {
                var go = new GameObject("AudioManager");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<AudioManager>();
            }
            return inst;
        }

        void Awake()
        {
            // Sfx, SfxFiles and SfxGain are matched by position: catch a sound added to only one of them
            int sfxCount = System.Enum.GetValues(typeof(Sfx)).Length;
            if (SfxFiles.Length != sfxCount || SfxGain.Length != sfxCount)
                Debug.LogError("AudioManager: Sfx has " + sfxCount + " entries, SfxFiles " + SfxFiles.Length + ", SfxGain " + SfxGain.Length + " - they must match");
            clips = new AudioClip[SfxFiles.Length];
            for (int i = 0; i < SfxFiles.Length; i++) clips[i] = Resources.Load<AudioClip>("Audio/" + SfxFiles[i]);
            menuClip = Resources.Load<AudioClip>("Audio/music_menu");
            gameClip = Resources.Load<AudioClip>("Audio/music_game");
            for (int i = 0; i < LayerFiles.Length; i++) layerClips[i] = Resources.Load<AudioClip>("Audio/" + LayerFiles[i]);
            for (int k = 1; k < setClips.Length; k++)
            {
                setClips[k] = new AudioClip[SetTrack.Length];
                for (int j = 0; j < SetTrack.Length; j++) setClips[k][j] = Resources.Load<AudioClip>("Audio/" + SetPrefix[k] + SetTrack[j]);
            }

            for (int i = 0; i < 2; i++)
            {
                var m = gameObject.AddComponent<AudioSource>();
                m.loop = true;
                m.playOnAwake = false;
                m.volume = 0f;
                m.priority = 0;
                music[i] = m;
            }
            for (int i = 0; i < layers.Length; i++)
            {
                var l = gameObject.AddComponent<AudioSource>();
                l.loop = true; l.playOnAwake = false; l.volume = 0f; l.priority = 0;
                layers[i] = l;
            }
            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                pool[i] = s;
            }
        }

        // ---------- effects ----------

        public static void Play(Sfx sfx, float volume = 1f, float pitch = 0f)
        {
            var a = Ensure();
            var clip = a.clips[(int)sfx];
            if (clip == null) return;
            float v = volume * SfxGain[(int)sfx] * SfxVolume;
            if (v <= 0.001f) return;
            var src = a.pool[a.nextVoice];
            a.nextVoice = (a.nextVoice + 1) % a.pool.Length;
            src.Stop();
            src.clip = clip;
            src.volume = v;
            // small pitch variation so repeated jumps/landings don't sound robotic
            src.pitch = pitch > 0f ? pitch : ((sfx == Sfx.Jump || sfx == Sfx.Land || sfx == Sfx.Click) ? Random.Range(0.95f, 1.05f) : 1f);
            src.Play();
        }

        // ---------- music ----------

        public static void SetMusic(Music m, MusicSet set = MusicSet.Normal)
        {
            var a = Ensure();
            if (a.current == m && a.currentSet == set) return;
            var old = a.ClipFor(a.current, a.currentSet);
            a.current = m;
            a.currentSet = set;
            if (m == Music.None) return;   // the playing track fades out in Update

            var clip = a.ClipFor(m, set);
            if (clip == old && a.music[a.activeMusic].isPlaying) return;   // the same track (normal race and sprint): keep it going
            a.activeMusic = 1 - a.activeMusic;
            var src = a.music[a.activeMusic];
            src.clip = clip;
            src.volume = 0f;
            if (clip != null) src.Play();
        }

        AudioClip ClipFor(Music m, MusicSet set)
        {
            if (m == Music.None) return null;
            var own = set == MusicSet.Normal ? null : setClips[(int)set][m == Music.Menu ? 0 : (m == Music.Game ? 1 : (m == Music.Sprint ? 2 : 4))];
            if (own == null && m == Music.Sprint && set != MusicSet.Normal) own = setClips[(int)set][1];   // no sprint track: the race one
            if (own == null && m == Music.Customize && set != MusicSet.Normal) own = setClips[(int)set][0];   // no customize track: the menu one
            if (own != null) return own;
            return m == Music.Menu || m == Music.Customize ? menuClip : gameClip;
        }

        /// <summary>The sound a runner in this outfit makes: the whole DARK MAGE / SPARTAN set has its own jump,
        /// landing, crash and finish (when those files exist).</summary>
        public static Sfx SetSound(Sfx s, Look look)
        {
            var set = Cosmetics.FullSet(look);
            // a room host in a full unique set: everyone hears that set's finish, whoever crosses
            if (s == Sfx.Finish && RoomSet != MusicSet.Normal)
                set = RoomSet == MusicSet.DarkMage ? Cosmetics.SecretSet.DarkMage : Cosmetics.SecretSet.Spartan;
            if (set == Cosmetics.SecretSet.None) return s;
            bool dm = set == Cosmetics.SecretSet.DarkMage;
            Sfx own = s;
            if (s == Sfx.Jump || s == Sfx.JumpHigh) own = dm ? Sfx.DmJump : Sfx.SpJump;
            else if (s == Sfx.Land) own = dm ? Sfx.DmLand : Sfx.SpLand;
            else if (s == Sfx.Crash) own = dm ? Sfx.DmCrash : Sfx.SpCrash;
            else if (s == Sfx.Finish) own = dm ? Sfx.DmFinish : Sfx.SpFinish;
            return Has(own) ? own : s;
        }

        /// <summary>The unique set whose music the room plays (set every frame by the menu from the host's look).</summary>
        public static MusicSet RoomSet = MusicSet.Normal;

        /// <summary>Is there a file for this sound?</summary>
        public static bool Has(Sfx s) { var a = Ensure(); return a.clips[(int)s] != null; }

        /// <summary>A unique set's victory jingle (at the music volume). False if the set has none.</summary>
        public static bool PlayVictory(MusicSet set)
        {
            var a = Ensure();
            if (set == MusicSet.Normal) return false;
            var clip = a.setClips[(int)set][3];
            if (clip == null) return false;
            float v = MusicVolume * 0.9f;
            if (v <= 0.001f) return true;
            var src = a.pool[a.nextVoice];
            a.nextVoice = (a.nextVoice + 1) % a.pool.Length;
            src.Stop();
            src.clip = clip;
            src.volume = v;
            src.pitch = 1f;
            src.Play();
            return true;
        }

        float TrackGain { get { return current == Music.Menu ? 0.7f : 0.55f; } }

        void Update()
        {
            float step = Time.unscaledDeltaTime / FadeSeconds;
            for (int i = 0; i < 2; i++)
            {
                var src = music[i];
                if (!src.isPlaying) continue;
                bool active = i == activeMusic && current != Music.None;
                float target = active ? MusicVolume * TrackGain : 0f;
                src.volume = Mathf.MoveTowards(src.volume, target, step * Mathf.Max(0.05f, MusicVolume));
                if (!active && src.volume <= 0.0001f) src.Stop();
            }
            UpdateLayers();
        }

        /// <summary>The SPARTA map's extra stems: in sync with the race track, each faded to its target.</summary>
        void UpdateLayers()
        {
            var bed = music[activeMusic];
            bool on = currentSet == MusicSet.SpartaMap && (current == Music.Game || current == Music.Sprint) && bed.isPlaying
                      && bed.clip != null && bed.clip == setClips[(int)MusicSet.SpartaMap][1];
            float full = MusicVolume * TrackGain;
            for (int i = 0; i < layers.Length; i++)
            {
                var l = layers[i];
                if (on && layerClips[i] != null)
                {
                    // kept in step by time in seconds, never by samples: in WebGL the browser decodes the audio and
                    // AudioClip.samples / timeSamples are 0 there (an integer "% samples" crashed the itch.io build)
                    float len = layerClips[i].length;
                    if (!l.isPlaying)
                    {
                        l.clip = layerClips[i]; l.volume = 0f; l.Play();
                        if (len > 0.1f) l.time = Mathf.Repeat(bed.time, len);
                    }
                    else if (len > 0.1f && Mathf.Abs(l.time - Mathf.Repeat(bed.time, len)) > 0.05f && Mathf.Abs(l.time - Mathf.Repeat(bed.time, len)) < len - 0.05f)
                        l.time = Mathf.Repeat(bed.time, len);
                    // follow the bed's own fade, then the layer's target
                    float bedK = full > 0.001f ? Mathf.Clamp01(bed.volume / full) : 0f;
                    l.volume = Mathf.MoveTowards(l.volume, full * bedK * LayerTargets[i], Time.unscaledDeltaTime * 0.5f);
                }
                else if (l.isPlaying)
                {
                    l.volume = Mathf.MoveTowards(l.volume, 0f, Time.unscaledDeltaTime * 0.6f);
                    if (l.volume <= 0.0001f) l.Stop();
                }
            }
        }
    }
}
