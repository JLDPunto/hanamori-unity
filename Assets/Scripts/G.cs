using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Hanamori
{
    /// The hero's progress: level, stats, bag, equipment, quests, saving.
    public static class G
    {
        public static event Action Changed;
        public static event Action<int> Leveled;
        public static event Action<string, int, string> GotItem;
        public static event Action<string> Toast;

        const string SaveKey = "hanamori.save";

        public static string Hero = "vita", HeroName = "Vita", Using = "sword";
        public static int Level = 1, Xp, Gold = 30, Potions = 3, Points, Power, Magic, Vitality;
        /// item id and how often it was made stronger
        public static readonly Dictionary<string, int> Bag = new Dictionary<string, int>();
        /// slot and item id; empty when nothing is worn there
        public static readonly Dictionary<string, string> Worn = new Dictionary<string, string>();
        public static float Hp = 100f, Mp = 50f;
        public static int Quest, QuestState, QuestCount; // state: 0 not taken, 1 active, 2 ready to hand in
        public static readonly HashSet<string> Opened = new HashSet<string>();
        public static int BossWins;
        public static bool HasPos;
        public static Vector2 Pos; // on the plan of the valley
        public static int Quality = -1; // -1 automatic, 0 fast, 1 pretty
        public static float Volume = 0.8f;
        public static bool Music = true, Playing;
        static float _saveT;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            Changed = null; Leveled = null; GotItem = null; Toast = null;
            Playing = false;
            Quality = -1; Volume = 0.8f; Music = true;
            Reset("vita", "Vita");
        }

        /// used when the scene is loaded again
        public static void Unhook() { Changed = null; Leveled = null; GotItem = null; Toast = null; Playing = false; }

        public static void Reset(string hero, string name)
        {
            Hero = hero; HeroName = name; Using = "sword";
            Level = 1; Xp = 0; Gold = 30; Potions = 3; Points = 0;
            Power = 0; Magic = 0; Vitality = 0;
            Bag.Clear(); Bag["blade"] = 0; Bag["wand"] = 0;
            foreach (var s in Data.Slots) Worn[s] = "";
            Worn["sword"] = "blade"; Worn["wand"] = "wand";
            Quest = 0; QuestState = 0; QuestCount = 0;
            Opened.Clear(); BossWins = 0; HasPos = false;
            Hp = MaxHp; Mp = MaxMp;
        }

        public static void Say(string text) { Toast?.Invoke(text); }
        public static void Refresh()
        {
            // other gear can lower the most health a hero can have
            Hp = Mathf.Min(Hp, MaxHp); Mp = Mathf.Min(Mp, MaxMp);
            Changed?.Invoke();
        }

        public static int Plus(string id) { return Bag.TryGetValue(id, out int p) ? p : 0; }

        static int Sum(string key)
        {
            int t = 0;
            foreach (var w in Worn)
            {
                if (w.Value == "" || (w.Key == "sword" && key == "mag") || (w.Key == "wand" && key == "atk")) continue;
                t += Data.Item(w.Value).Stat(key, Plus(w.Value));
            }
            return t;
        }

        public static float MaxHp { get { return 100f + 20f * (Level - 1) + Vitality * 14f + Sum("hp"); } }
        public static float MaxMp { get { return 50f + 4f * (Level - 1) + Magic * 3f; } }
        public static float Attack { get { return 9f + 2.2f * (Level - 1) + Power * 2f + Sum("atk"); } }
        public static float MagicPower { get { return 9f + 2.2f * (Level - 1) + Magic * 2f + Sum("mag"); } }
        public static float Defense { get { return 2f + Level * 1.2f + Vitality * 0.8f + Sum("def"); } }
        public static float Crit { get { return 0.08f + Sum("crit") / 100f + Power * 0.002f; } }
        public static int XpNeed { get { return Mathf.RoundToInt(42f * Mathf.Pow(Level, 1.45f)); } }

        public static void AddXp(int n)
        {
            Xp += n;
            bool up = false;
            while (Xp >= XpNeed)
            {
                Xp -= XpNeed;
                Level++;
                Points += 3;
                up = true;
            }
            if (up)
            {
                Hp = MaxHp; Mp = MaxMp;
                Leveled?.Invoke(Level);
            }
            Refresh();
        }

        public static void Spend(string stat)
        {
            if (Points <= 0) return;
            Points--;
            if (stat == "power") Power++;
            else if (stat == "magic") Magic++;
            else { Vitality++; Hp += 14f; }
            Refresh();
            Save();
        }

        /// a second copy of an item makes the first one stronger
        public static void Give(string id)
        {
            if (!Bag.ContainsKey(id))
            {
                Bag[id] = 0;
                GotItem?.Invoke(id, 0, "New");
            }
            else if (Bag[id] < 5)
            {
                Bag[id]++;
                GotItem?.Invoke(id, Bag[id], "Stronger");
            }
            else
            {
                int g = Data.Item(id).Price / 3;
                Gold += g;
                Say(Data.Item(id).Name + " is already +5, sold for " + g + " gold");
            }
            Refresh();
            Save();
        }

        public static void Equip(string id)
        {
            var it = Data.Item(id);
            if (Worn[it.Slot] == id)
            {
                if (it.IsWeapon) return;
                Worn[it.Slot] = "";
            }
            else Worn[it.Slot] = id;
            if (it.IsWeapon) Using = it.Slot;
            Refresh();
            Save();
        }

        public static float Score(string id)
        {
            var i = Data.Item(id);
            int p = Plus(id);
            return i.Stat("atk", p) * 1.2f + i.Stat("mag", p) * 1.2f + i.Stat("def", p) + i.Stat("hp", p) * 0.2f + i.Stat("crit", p) * 0.6f;
        }

        public static void WearBest()
        {
            foreach (var id in Bag.Keys)
            {
                string s = Data.Item(id).Slot;
                if (Worn[s] == "" || Score(id) > Score(Worn[s])) Worn[s] = id;
            }
            Refresh();
            Save();
        }

        public static bool Drink()
        {
            if (Potions <= 0 || Hp >= MaxHp) return false;
            Potions--;
            Hp = Mathf.Min(MaxHp, Hp + MaxHp * 0.45f);
            Mp = Mathf.Min(MaxMp, Mp + 20f);
            Refresh();
            return true;
        }

        public static void Killed(string foe)
        {
            if (foe == "captain") BossWins++;
            if (QuestState == 1 && Quest < Data.Quests.Length && Array.IndexOf(Data.Quests[Quest].Kinds, foe) >= 0)
            {
                QuestCount++;
                if (QuestCount >= Data.Quests[Quest].Need)
                {
                    QuestState = 2;
                    Say("Quest done. Go back to the shrine keeper.");
                }
            }
            Refresh();
            Save();
        }

        // -------------------------------------------------------------- saving
        public static void Tick(float dt)
        {
            if (!Playing) return;
            _saveT += dt;
            if (_saveT < 15f) return;
            _saveT = 0f;
            Save();
        }

        public static void Save()
        {
            if (!Playing) return;
            var bag = new Dictionary<string, object>();
            foreach (var b in Bag) bag[b.Key] = b.Value;
            var worn = new Dictionary<string, object>();
            foreach (var w in Worn) worn[w.Key] = w.Value;
            var d = new Dictionary<string, object> {
                { "v", 1 }, { "hero", Hero }, { "hero_name", HeroName }, { "level", Level }, { "xp", Xp }, { "gold", Gold }, { "potions", Potions },
                { "points", Points }, { "power", Power }, { "magic", Magic }, { "vitality", Vitality }, { "bag", bag }, { "worn", worn },
                { "hp", Hp }, { "mp", Mp }, { "using", Using }, { "quest", Quest }, { "quest_state", QuestState }, { "quest_count", QuestCount },
                { "opened", new List<string>(Opened) }, { "boss_wins", BossWins }, { "quality", Quality }, { "volume", Volume }, { "music", Music } };
            if (HasPos) d["pos"] = new List<float> { Pos.x, Pos.y };
            PlayerPrefs.SetString(SaveKey, Json.Write(d));
            PlayerPrefs.Save();
        }

        /// the saved game, or Json.None
        public static Json Peek()
        {
            string s = PlayerPrefs.GetString(SaveKey, "");
            if (s == "") return Json.None;
            try { return Json.Parse(s); }
            catch (Exception) { return Json.None; }
        }

        public static void LoadSettings()
        {
            var d = Peek();
            Quality = Mathf.Clamp(d["quality"].Int(-1), -1, 1);
            Volume = Mathf.Clamp01(d["volume"].F(0.8f));
            Music = d["music"].Yes(true);
        }

        public static bool Load()
        {
            var d = Peek();
            if (!d.Has("level")) return false;
            Reset(d["hero"].Text("vita"), d["hero_name"].Text("Vita"));
            Level = Mathf.Max(1, d["level"].Int(1));
            Xp = d["xp"].Int(); Gold = d["gold"].Int(); Potions = d["potions"].Int(); Points = d["points"].Int();
            Power = d["power"].Int(); Magic = d["magic"].Int(); Vitality = d["vitality"].Int();
            foreach (var id in d["bag"].Keys) if (Data.HasItem(id)) Bag[id] = Mathf.Clamp(d["bag"][id].Int(), 0, 5);
            foreach (var s in Data.Slots)
            {
                string id = d["worn"][s].Text();
                if (id == "" && s != "sword" && s != "wand") Worn[s] = "";
                else if (Bag.ContainsKey(id) && Data.Item(id).Slot == s) Worn[s] = id;
            }
            Using = d["using"].Text() == "wand" ? "wand" : "sword";
            Quest = Mathf.Clamp(d["quest"].Int(), 0, Data.Quests.Length);
            QuestState = Mathf.Clamp(d["quest_state"].Int(), 0, 2);
            QuestCount = d["quest_count"].Int();
            for (int i = 0; i < d["opened"].Count; i++) Opened.Add(d["opened"][i].Text());
            BossWins = d["boss_wins"].Int();
            HasPos = d["pos"].Count == 2;
            if (HasPos) Pos = new Vector2(d["pos"][0].F(), d["pos"][1].F());
            Hp = Mathf.Clamp(d["hp"].F(MaxHp), 0f, MaxHp);
            Mp = Mathf.Clamp(d["mp"].F(MaxMp), 0f, MaxMp);
            LoadSettings();
            return true;
        }
    }
}
