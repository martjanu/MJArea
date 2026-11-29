using System;
using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The local player's coins, owned styles, unopened chests and achievements (BACKLOG 3 + 14). One serialisable
    /// class: PlayerPrefs "MJArena.Economy" as JSON, and the Cloud Save blob (CloudSync.SaveData.wallet).
    /// Add fields freely; renaming loses them.
    /// </summary>
    [Serializable]
    public class Wallet
    {
        public int version = 1;
        public int coins;
        /// <summary>Owned styles: one bit per style, per slot (bit 0 = the free first style, always owned).</summary>
        public int[] owned = new int[Cosmetics.Slots];
        /// <summary>Chests won but not opened yet.</summary>
        public int chests;
        /// <summary>Chests that give EPIC or better (ranked season rewards for PLATINUM and up); opened first.</summary>
        public int epicChests;
        /// <summary>Achievements done, by id ("win10,km100").</summary>
        public string achievements = "";
        /// <summary>The starter styles and everything worn before locks existed have been given.</summary>
        public bool seeded;
        /// <summary>Coin pack orders already paid out (store order ids, the last 40): a re-delivered order pays nothing.</summary>
        public List<string> purchases = new List<string>();
    }

    /// <summary>A chest's prize.</summary>
    public struct ChestPrize
    {
        public CosmeticSlot slot;
        public int style;
        public Rarity rarity;
        public bool duplicate;
        public int refund;
    }

    /// <summary>
    /// Coins (decided 2026-11-05, small numbers to tune): a place in a run against rivals (1st 10, 2nd 7, 3rd 5, the rest 2),
    /// a match win +25, every new level +50 and a free CHEST, achievements. Styles cost 100 / 300 / 600 / 1500 / 3000 by
    /// rarity (UNIQUE never: code-only); a CHEST costs 150 and gives a random style by rarity odds, a duplicate turns into
    /// half its price in coins. Bots never use any of this.
    /// </summary>
    public static class Economy
    {
        const string Key = "MJArena.Economy";
        public const int ChestPrice = 150, LevelUpCoins = 50, MatchWinCoins = 25;
        static readonly int[] placeCoins = { 0, 10, 7, 5 };   // 1st, 2nd, 3rd; the rest 2
        static readonly int[] prices = { 100, 300, 600, 1500, 3000 };
        /// <summary>CHEST odds in 0.1 % steps by rarity (COMMON .. MYTHIC; decided 2026-11-05: LEGENDARY 3 %, the rest to
        /// COMMON; MYTHIC 0.1 -> 1 % on 2026-11-29) - shown in the shop.</summary>
        public static readonly int[] ChestOdds = { 520, 300, 140, 30, 10 };

        static Wallet mine;
        /// <summary>Raised when coins, styles or chests change (the save and the screens follow).</summary>
        public static event Action Changed;

        public static Wallet Mine
        {
            get
            {
                if (mine == null)
                {
                    try { mine = JsonUtility.FromJson<Wallet>(PlayerPrefs.GetString(Key, "")); } catch { mine = null; }
                    if (mine == null) mine = new Wallet();
                    if (mine.owned == null || mine.owned.Length != Cosmetics.Slots)
                    {
                        var o = new int[Cosmetics.Slots];
                        if (mine.owned != null) Array.Copy(mine.owned, o, Mathf.Min(o.Length, mine.owned.Length));
                        mine.owned = o;
                    }
                    if (!mine.seeded) Seed(mine);
                }
                return mine;
            }
        }

        /// <summary>The first time: one free style per CHARACTER slot, and whatever you wear now stays yours.</summary>
        static void Seed(Wallet w)
        {
            w.seeded = true;
            var starters = new Dictionary<CosmeticSlot, string>
            {
                { CosmeticSlot.Head, "CAP" }, { CosmeticSlot.Top, "T-SHIRT" }, { CosmeticSlot.Pants, "SHORTS" },
                { CosmeticSlot.Gloves, "WRISTBANDS" }, { CosmeticSlot.Shoes, "SNEAKERS" }, { CosmeticSlot.Trail, "CYAN STREAK" },
            };
            foreach (var kv in starters)
                for (int st = 1; st < Cosmetics.DarkMage(kv.Key); st++)
                    if (Cosmetics.StyleName(kv.Key, st) == kv.Value) SetBit(w, kv.Key, st);
            var look = Cosmetics.Mine;
            for (int i = 0; i < Cosmetics.Slots; i++)
            {
                var s = (CosmeticSlot)i;
                int st = look[s];
                if (st > 0 && st < Cosmetics.DarkMage(s)) SetBit(w, s, st);
            }
            Save();
        }

        static void SetBit(Wallet w, CosmeticSlot s, int style) { if (style >= 0 && style < 31) w.owned[(int)s] |= 1 << style; }

        /// <summary>Is this style yours? The first one always; DARK MAGE / SPARTAN once their code was used.</summary>
        public static bool Owns(CosmeticSlot s, int style)
        {
            if (style <= 0) return true;
            if (Cosmetics.IsDarkMage(s, style)) return Cosmetics.DarkMageUnlocked;
            if (Cosmetics.IsSpartan(s, style)) return Cosmetics.SpartanUnlocked;
            return style < 31 && (Mine.owned[(int)s] & (1 << style)) != 0;
        }

        /// <summary>What it costs in coins (0 = can't be bought: free, or UNIQUE).</summary>
        public static int Price(CosmeticSlot s, int style)
        {
            if (style <= 0) return 0;
            var r = Rarities.Of(s, style);
            return r == Rarity.Unique ? 0 : prices[(int)r];
        }

        public static bool TryBuy(CosmeticSlot s, int style)
        {
            int price = Price(s, style);
            if (price <= 0 || Owns(s, style) || Mine.coins < price) return false;
            Mine.coins -= price;
            SetBit(Mine, s, style);
            Save();
            return true;
        }

        public static bool BuyChest()
        {
            if (Mine.coins < ChestPrice) return false;
            Mine.coins -= ChestPrice;
            Mine.chests++;
            Save();
            return true;
        }

        /// <summary>A rarity by the CHEST odds (an EPIC+ chest rolls only among EPIC, LEGENDARY and MYTHIC, same odds
        /// between them). Also used for the filler items of the opening reel, so it looks like a real draw.</summary>
        public static Rarity RollRarity(bool epicPlus)
        {
            int from = epicPlus ? (int)Rarity.Epic : 0, sum = 0;
            for (int i = from; i < ChestOdds.Length; i++) sum += ChestOdds[i];
            int roll = UnityEngine.Random.Range(0, sum), acc = 0;
            for (int i = from; i < ChestOdds.Length; i++) { acc += ChestOdds[i]; if (roll < acc) return (Rarity)i; }
            return (Rarity)from;
        }

        /// <summary>Any chest style of this rarity (never UNIQUE, never the retired OBSTACLES themes).</summary>
        public static bool RandomStyle(Rarity rarity, out KeyValuePair<CosmeticSlot, int> pick)
        {
            var pool = new List<KeyValuePair<CosmeticSlot, int>>();
            for (int i = 0; i < Cosmetics.Slots; i++)
            {
                var s = (CosmeticSlot)i;
                if (s == CosmeticSlot.Obstacles) continue;   // retired: no OBSTACLES themes in chests
                for (int st = 1; st < Cosmetics.DarkMage(s); st++)
                    if (Rarities.Of(s, st) == rarity) pool.Add(new KeyValuePair<CosmeticSlot, int>(s, st));
            }
            pick = pool.Count > 0 ? pool[UnityEngine.Random.Range(0, pool.Count)] : default(KeyValuePair<CosmeticSlot, int>);
            return pool.Count > 0;
        }

        /// <summary>Opens one chest: a rarity by the odds, then any style of that rarity (a duplicate: half its price back).</summary>
        public static bool OpenChest(out ChestPrize prize)
        {
            prize = new ChestPrize();
            if (Mine.chests <= 0 && Mine.epicChests <= 0) return false;
            bool epic = Mine.epicChests > 0;
            var rarity = RollRarity(epic);
            KeyValuePair<CosmeticSlot, int> pick;
            if (!RandomStyle(rarity, out pick)) return false;
            if (epic) Mine.epicChests--; else Mine.chests--;
            prize.slot = pick.Key; prize.style = pick.Value; prize.rarity = rarity;
            prize.duplicate = Owns(pick.Key, pick.Value);
            if (prize.duplicate) { prize.refund = Price(pick.Key, pick.Value) / 2; Mine.coins += prize.refund; }
            else SetBit(Mine, pick.Key, pick.Value);
            Save();
            return true;
        }

        // ---------- earning ----------

        /// <summary>Coins for a place in a run against rivals (online rooms and bot matches, not practice).</summary>
        public static void RunPlace(int place)
        {
            if (!PlayerStats.Counting || place <= 0) return;
            Give(place < placeCoins.Length ? placeCoins[place] : 2, "");
        }

        public static void MatchWin() { if (PlayerStats.Counting) Give(MatchWinCoins, "MATCH WIN"); }

        /// <summary>New level(s): coins and a free chest for each.</summary>
        public static void LevelUp(int levels)
        {
            if (levels <= 0) return;
            Mine.chests += levels;
            Give(LevelUpCoins * levels, "LEVEL UP");
        }

        /// <summary>A coin pack bought (CoinStore): adds the coins and remembers the order, saved before the store is told
        /// it's done. False if this order was already paid out (nothing added).</summary>
        public static bool GrantPurchase(string orderId, int coins)
        {
            if (Mine.purchases == null) Mine.purchases = new List<string>();
            if (Mine.purchases.Contains(orderId)) return false;
            Mine.purchases.Add(orderId);
            while (Mine.purchases.Count > 40) Mine.purchases.RemoveAt(0);
            Mine.coins += coins;
            Save();
            return true;
        }

        static void Give(int coins, string why)
        {
            if (coins <= 0) return;
            Mine.coins += coins;
            CoinAward.Add(coins, why);
            Save();
        }

        // ---------- achievements ----------

        /// <summary>What an achievement's icon shows (SHOP: one tile per achievement, UI/UIGlyph draws it).</summary>
        public enum AchievementIcon { Trophy, Road, Box, Bolt, Soap }

        public class Achievement
        {
            public AchievementIcon icon;
            public string id, title;
            public Func<PlayerStats, float> progress;
            public float goal;
            public int coins, chests;
        }

        /// <summary>The achievements (decided 2026-11-05: wins, distance, boxes and effects; amounts to tune).</summary>
        public static readonly Achievement[] Achievements =
        {
            new Achievement { icon = AchievementIcon.Trophy, id = "win1", title = "Win an online run", progress = p => p.onlineRunWins, goal = 1, coins = 25 },
            new Achievement { icon = AchievementIcon.Trophy, id = "win10", title = "Win 10 online runs", progress = p => p.onlineRunWins, goal = 10, coins = 100, chests = 1 },
            new Achievement { icon = AchievementIcon.Trophy, id = "win50", title = "Win 50 online runs", progress = p => p.onlineRunWins, goal = 50, coins = 300, chests = 2 },
            new Achievement { icon = AchievementIcon.Trophy, id = "win100", title = "Win 100 online runs", progress = p => p.onlineRunWins, goal = 100, coins = 600, chests = 3 },
            new Achievement { icon = AchievementIcon.Road, id = "km10", title = "Run 10 km in all", progress = p => p.totalMeters / 1000f, goal = 10, coins = 50 },
            new Achievement { icon = AchievementIcon.Road, id = "km100", title = "Run 100 km in all", progress = p => p.totalMeters / 1000f, goal = 100, coins = 300, chests = 1 },
            new Achievement { icon = AchievementIcon.Road, id = "km1000", title = "Run 1000 km in all", progress = p => p.totalMeters / 1000f, goal = 1000, coins = 1000, chests = 3 },
            new Achievement { icon = AchievementIcon.Box, id = "box100", title = "Open 100 boxes", progress = p => p.boxesOpened, goal = 100, coins = 100, chests = 1 },
            new Achievement { icon = AchievementIcon.Bolt, id = "zap50", title = "Cast lightning 50 times", progress = p => p.lightningCast, goal = 50, coins = 150, chests = 1 },
            new Achievement { icon = AchievementIcon.Soap, id = "soap20", title = "20 rivals on your soap", progress = p => p.soapHits, goal = 20, coins = 100 },
        };

        /// <summary>Achievements given but not shown yet (the main menu's popup sums them up).</summary>
        public static int UnseenCount, UnseenCoins, UnseenChests;
        public static string UnseenTitle = "";

        public static bool Done(string id) { return ("," + Mine.achievements + ",").Contains("," + id + ","); }

        /// <summary>Achievements reached since the last look: given now, their titles for a popup ("" = none).</summary>
        public static string CheckAchievements()
        {
            if (!PlayerStats.Counting) return "";
            var p = PlayerStats.Mine;
            string got = "";
            foreach (var a in Achievements)
            {
                if (Done(a.id) || a.progress(p) < a.goal) continue;
                Mine.achievements = Mine.achievements.Length > 0 ? Mine.achievements + "," + a.id : a.id;
                Mine.coins += a.coins;
                Mine.chests += a.chests;
                UnseenCount++; UnseenCoins += a.coins; UnseenChests += a.chests; UnseenTitle = a.title.ToUpperInvariant();
                got += (got.Length > 0 ? "\n" : "") + a.title.ToUpperInvariant() + "  +" + a.coins + " COINS" + (a.chests > 0 ? "  +" + a.chests + (a.chests == 1 ? " CHEST" : " CHESTS") : "");
            }
            if (got.Length > 0) Save();
            return got;
        }

        // ---------- saving ----------

        public static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Mine));
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        /// <summary>Cloud Save: a downloaded wallet becomes this device's.</summary>
        public static void Replace(Wallet w)
        {
            if (w == null) return;
            mine = w;
            if (mine.owned == null || mine.owned.Length != Cosmetics.Slots)
            {
                var o = new int[Cosmetics.Slots];
                if (mine.owned != null) Array.Copy(mine.owned, o, Mathf.Min(o.Length, mine.owned.Length));
                mine.owned = o;
            }
            if (!mine.seeded) Seed(mine); else Save();
        }
    }

    /// <summary>Coins won since the run started, for the results card ("+12 COINS").</summary>
    public static class CoinAward
    {
        public static int Gain;
        public static string Detail = "";
        public static void Clear() { Gain = 0; Detail = ""; }
        public static void Add(int coins, string why) { Gain += coins; if (!string.IsNullOrEmpty(why)) Detail = why; }
    }
}
