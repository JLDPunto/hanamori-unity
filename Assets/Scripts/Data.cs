using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    public sealed class HeroInfo { public string Id, Name, Line; }

    public sealed class Item
    {
        public string Id, Name, Slot, Model, Text, El;
        public int Star, Price, Atk, Mag, Def, Hp, Crit;

        /// each + makes everything but the critical chance 15 percent better
        public int Stat(string key, int plus)
        {
            if (key == "crit") return Crit;
            int v = key == "atk" ? Atk : key == "mag" ? Mag : key == "def" ? Def : Hp;
            return Mathf.FloorToInt(v * (1f + 0.15f * plus) + 0.5f);
        }

        public string Title(int plus) { return plus > 0 ? Name + " +" + plus : Name; }
        public bool IsWeapon { get { return Slot == "sword" || Slot == "wand"; } }
    }

    /// a slime or a Kage, the shadow copy of a VRoid character
    public sealed class FoeKind
    {
        public string Id, Name, Kind, Model, Weapon;
        public int Hp, Atk, Xp, Gold;
        public float Speed, Rate, Size = 1f;
        public Color Color, Bolt;
        public string[] Drops;
        public bool Ranged, Heavy, Boss;
        public bool Slime { get { return Kind == "slime"; } }
    }

    public struct Camp { public string Foe; public float X, S, Spread; public int Level, Count; public Camp(string f, float x, float s, int l, int c, float r) { Foe = f; X = x; S = s; Level = l; Count = c; Spread = r; } }
    /// places are given on the plan of the valley: metres east and south
    public sealed class Place { public string Name; public Vector2 At; public float R; }

    public sealed class Quest
    {
        public string Name, Goal, Item;
        public string[] Kinds, Ask, Done;
        public int Need, Xp, Gold;
        public Vector2 At;
    }

    /// All the numbers and words: items, enemies, places and quests.
    public static class Data
    {
        public static readonly HeroInfo[] Heroes = {
            new HeroInfo { Id = "vita", Name = "Vita", Line = "Quick on her feet and even quicker with a blade." },
            new HeroInfo { Id = "fumiriya", Name = "Fumiriya", Line = "A calm swordsman who never backs down." },
            new HeroInfo { Id = "victoria", Name = "Victoria", Line = "Studied every spell in the capital, twice." },
            new HeroInfo { Id = "shino", Name = "Shino", Line = "A shrine keeper with a sharp eye for shadows." },
            new HeroInfo { Id = "vivi", Name = "Vivi", Line = "The village's smallest and loudest adventurer." },
            new HeroInfo { Id = "shibu", Name = "Shibu", Line = "Prefers action to long explanations." },
        };

        /// one colour for each number of stars
        public static readonly Color[] Rarity = { U.Hex("9fb4c7"), U.Hex("7fc4a0"), U.Hex("6fb1f2"), U.Hex("b48af0"), U.Hex("f2b04a") };

        public static readonly string[] Slots = { "sword", "wand", "head", "body", "hands", "feet" };
        public static readonly string[] SlotNames = { "Sword", "Wand", "Head", "Body", "Hands", "Feet" };

        public static readonly List<Item> ItemList = new List<Item> {
            new Item { Id = "blade", Name = "Traveler's Sword", Slot = "sword", Model = "blade", Star = 2, Atk = 6, Price = 40, Text = "Light and honest. A good first sword." },
            new Item { Id = "katana", Name = "Moonlit Katana", Slot = "sword", Model = "katana", Star = 4, Atk = 17, Crit = 12, Price = 420, Text = "Finds weak points. Critical hits land more often." },
            new Item { Id = "greatsword", Name = "Dragon Greatsword", Slot = "sword", Model = "greatsword", Star = 5, Atk = 34, Hp = 40, Price = 1500, Text = "Heavy, hot and hard to argue with. Hits a wider arc." },
            new Item { Id = "wand", Name = "Willow Wand", Slot = "wand", Model = "wand", Star = 2, Mag = 6, El = "arcane", Price = 40, Text = "Fires seeking petals of light. Skill: Starfall." },
            new Item { Id = "frost", Name = "Frostbloom Wand", Slot = "wand", Model = "frost", Star = 3, Mag = 13, El = "frost", Price = 320, Text = "Bolts slow enemies. Skill: Ice Garden freezes everyone near you." },
            new Item { Id = "ember", Name = "Ember Staff", Slot = "wand", Model = "ember", Star = 4, Mag = 21, El = "fire", Price = 720, Text = "Bolts burst on impact. Skill: Meteor." },
            new Item { Id = "storm", Name = "Star Staff", Slot = "wand", Model = "storm", Star = 5, Mag = 33, El = "storm", Price = 1500, Text = "Lightning jumps between enemies. Skill: Thunder Choir." },
            new Item { Id = "t_head", Name = "Traveler's Circlet", Slot = "head", Model = "traveler", Star = 2, Def = 3, Hp = 8, Price = 45, Text = "Two feathers for luck." },
            new Item { Id = "t_body", Name = "Traveler's Guard", Slot = "body", Model = "traveler", Star = 2, Def = 6, Hp = 15, Price = 80, Text = "Leather shoulders, well worn in." },
            new Item { Id = "t_hands", Name = "Traveler's Bracers", Slot = "hands", Model = "traveler", Star = 2, Def = 3, Atk = 1, Price = 45, Text = "Keeps the bowstring off." },
            new Item { Id = "t_feet", Name = "Traveler's Boots", Slot = "feet", Model = "traveler", Star = 2, Def = 3, Hp = 8, Price = 45, Text = "Good for long roads." },
            new Item { Id = "k_head", Name = "Winged Circlet", Slot = "head", Model = "knight", Star = 3, Def = 8, Hp = 20, Price = 260, Text = "Worn by the lake knights." },
            new Item { Id = "k_body", Name = "Lake Knight's Plate", Slot = "body", Model = "knight", Star = 4, Def = 16, Hp = 45, Price = 480, Text = "Bright steel and a blue cape." },
            new Item { Id = "k_hands", Name = "Lake Knight's Bracers", Slot = "hands", Model = "knight", Star = 3, Def = 8, Atk = 4, Price = 260, Text = "Steady hands win fights." },
            new Item { Id = "k_feet", Name = "Lake Knight's Greaves", Slot = "feet", Model = "knight", Star = 3, Def = 8, Hp = 20, Price = 260, Text = "They ring a little on stone." },
            new Item { Id = "m_head", Name = "Mystic's Hat", Slot = "head", Model = "mystic", Star = 4, Def = 5, Mag = 7, Price = 380, Text = "The tip always points at trouble." },
            new Item { Id = "m_body", Name = "Mystic's Mantle", Slot = "body", Model = "mystic", Star = 4, Def = 11, Mag = 10, Hp = 25, Price = 520, Text = "Stitched with star thread." },
            new Item { Id = "m_hands", Name = "Mystic's Cuffs", Slot = "hands", Model = "mystic", Star = 3, Def = 5, Mag = 6, Price = 280, Text = "Warm to the touch while casting." },
            new Item { Id = "m_feet", Name = "Mystic's Boots", Slot = "feet", Model = "mystic", Star = 3, Def = 5, Mag = 5, Price = 280, Text = "Never quite touch the ground." },
            new Item { Id = "d_head", Name = "Dragon Horns", Slot = "head", Model = "dragon", Star = 5, Def = 15, Atk = 8, Hp = 35, Price = 1100, Text = "Everyone notices. That is the point." },
            new Item { Id = "d_body", Name = "Dragon Mail", Slot = "body", Model = "dragon", Star = 5, Def = 28, Atk = 8, Hp = 90, Price = 1700, Text = "Scales that remember fire." },
            new Item { Id = "d_hands", Name = "Dragon Claws", Slot = "hands", Model = "dragon", Star = 5, Def = 14, Atk = 12, Price = 1100, Text = "Spiked, and not only for looks." },
            new Item { Id = "d_feet", Name = "Dragon Greaves", Slot = "feet", Model = "dragon", Star = 5, Def = 15, Hp = 50, Price = 1100, Text = "Leave scorched footprints." },
        };

        public static readonly List<FoeKind> FoeList = new List<FoeKind> {
            new FoeKind { Id = "slime", Name = "Meadow Slime", Kind = "slime", Hp = 34, Atk = 7, Xp = 12, Gold = 6, Speed = 2.6f, Color = U.Hex("7ee08a"), Drops = new[] { "t_head", "t_hands", "t_feet" }, Rate = 0.12f },
            new FoeKind { Id = "frost_slime", Name = "Frost Slime", Kind = "slime", Hp = 46, Atk = 9, Xp = 18, Gold = 9, Speed = 2.8f, Color = U.Hex("7fd0ff"), Drops = new[] { "t_body", "frost", "k_feet" }, Rate = 0.12f },
            new FoeKind { Id = "ember_slime", Name = "Ember Slime", Kind = "slime", Hp = 52, Atk = 11, Xp = 22, Gold = 11, Speed = 3.2f, Color = U.Hex("ff9a6b"), Drops = new[] { "k_hands", "m_feet", "ember" }, Rate = 0.12f },
            new FoeKind { Id = "ronin", Name = "Kage Ronin", Kind = "kage", Hp = 78, Atk = 11, Xp = 34, Gold = 16, Speed = 3.9f, Model = "shibu", Weapon = "katana", Drops = new[] { "katana", "k_head", "k_feet", "t_body" }, Rate = 0.22f },
            new FoeKind { Id = "dancer", Name = "Kage Dancer", Kind = "kage", Hp = 66, Atk = 10, Xp = 36, Gold = 17, Speed = 4.7f, Model = "vita", Weapon = "blade", Drops = new[] { "k_hands", "m_hands", "k_feet" }, Rate = 0.22f },
            new FoeKind { Id = "witch", Name = "Kage Witch", Kind = "kage", Hp = 58, Atk = 12, Xp = 38, Gold = 18, Speed = 3.2f, Model = "victoria", Weapon = "frost", Ranged = true, Bolt = U.Hex("a9a0ff"), Drops = new[] { "frost", "m_head", "m_feet", "m_hands" }, Rate = 0.26f },
            new FoeKind { Id = "keeper", Name = "Kage Keeper", Kind = "kage", Hp = 64, Atk = 13, Xp = 42, Gold = 20, Speed = 3.2f, Model = "shino", Weapon = "ember", Ranged = true, Bolt = U.Hex("ff8a5c"), Drops = new[] { "ember", "m_body", "m_head" }, Rate = 0.26f },
            new FoeKind { Id = "brute", Name = "Kage Brute", Kind = "kage", Hp = 130, Atk = 17, Xp = 58, Gold = 28, Speed = 3.3f, Model = "fumiriya", Weapon = "greatsword", Heavy = true, Drops = new[] { "k_body", "d_hands", "d_feet", "katana" }, Rate = 0.3f },
            new FoeKind { Id = "captain", Name = "Mirror Captain", Kind = "kage", Hp = 1150, Atk = 25, Xp = 420, Gold = 260, Speed = 4.1f, Model = "fumiriya", Weapon = "greatsword", Heavy = true, Boss = true, Size = 1.35f, Drops = new[] { "greatsword", "storm", "d_body", "d_head" }, Rate = 1f },
        };

        public static readonly Camp[] Camps = {
            new Camp("slime", -10, 4, 1, 4, 6),
            new Camp("slime", 14, -8, 1, 4, 7),
            new Camp("slime", -12, -20, 2, 4, 7),
            new Camp("frost_slime", -38, 16, 3, 4, 6),
            new Camp("witch", -44, -34, 4, 2, 4),
            new Camp("frost_slime", -34, -26, 3, 3, 5),
            new Camp("ronin", 62, -12, 3, 2, 5),
            new Camp("dancer", 56, -20, 3, 2, 4),
            new Camp("ronin", 40, 2, 2, 1, 2),
            new Camp("witch", 70, -22, 4, 1, 3),
            new Camp("ember_slime", 36, -52, 5, 4, 7),
            new Camp("keeper", 40, -64, 6, 2, 4),
            new Camp("ember_slime", -40, -58, 5, 3, 6),
            new Camp("brute", -38, -68, 6, 1, 3),
            new Camp("dancer", -44, -62, 6, 2, 4),
            new Camp("ronin", -64, 58, 4, 2, 5),
            new Camp("dancer", -78, 72, 5, 2, 5),
            new Camp("brute", 72, 56, 5, 1, 4),
            new Camp("slime", 42, 50, 2, 4, 6),
            new Camp("ronin", 0, -50, 5, 2, 4),
            new Camp("keeper", 14, -58, 6, 1, 3),
            new Camp("brute", -8, -64, 7, 1, 3),
            new Camp("captain", 4, -88, 8, 1, 0),
        };

        public static readonly Place[] Places = {
            new Place { Name = "Hanamori Village", At = new Vector2(0, 46), R = 20f },
            new Place { Name = "Mirror Lake", At = new Vector2(-58, -6), R = 28f },
            new Place { Name = "Cherry Camp", At = new Vector2(62, -14), R = 20f },
            new Place { Name = "Cracked Mirror Ruins", At = new Vector2(4, -86), R = 19f },
            new Place { Name = "Lookout Hill", At = new Vector2(84, 66), R = 15f },
            new Place { Name = "Whispering Bamboo", At = new Vector2(-74, 66), R = 18f },
            new Place { Name = "Ember Ridge", At = new Vector2(38, -58), R = 16f },
            new Place { Name = "Westfold", At = new Vector2(-42, -64), R = 16f },
            new Place { Name = "Petal Meadow", At = new Vector2(0, -4), R = 26f },
        };

        public static readonly Dictionary<string, KeyValuePair<string, int>> Chests = new Dictionary<string, KeyValuePair<string, int>> {
            { "hill", new KeyValuePair<string, int>("k_body", 120) },
            { "grove", new KeyValuePair<string, int>("katana", 60) },
            { "pier", new KeyValuePair<string, int>("frost", 60) },
            { "bamboo", new KeyValuePair<string, int>("m_body", 80) },
            { "ruins", new KeyValuePair<string, int>("storm", 200) },
            { "ridge", new KeyValuePair<string, int>("ember", 120) },
            { "west", new KeyValuePair<string, int>("d_hands", 140) },
        };

        public static readonly Quest[] Quests = {
            new Quest { Name = "Ripples in the meadow", Goal = "Defeat slimes", Kinds = new[] { "slime", "frost_slime", "ember_slime" }, Need = 5, At = new Vector2(-4, -2), Xp = 70, Gold = 60, Item = "t_body", Ask = new[] { "You came at a good time. The great mirror in the ruins has cracked, and strange things are leaking out.", "Slimes are the least of it. Clear five of them from Petal Meadow, just north of here, and I will know you can handle the rest." }, Done = new[] { "Five already? The mirror picked a bad day to break.", "Take this guard. Open your bag and put it on before the next fight." } },
            new Quest { Name = "Shadows under the blossoms", Goal = "Defeat Kage at Cherry Camp", Kinds = new[] { "ronin", "dancer", "witch" }, Need = 4, At = new Vector2(62, -14), Xp = 180, Gold = 120, Item = "k_head", Ask = new[] { "The mirror copies people. We call the copies Kage. They look like us, but there is nobody inside.", "Some of them have set up camp under the cherry trees to the east. Send four of them back to being reflections." }, Done = new[] { "Did one of them look like me? It is an odd feeling, isn't it.", "This circlet belonged to a lake knight. It suits you." } },
            new Quest { Name = "Cold water", Goal = "Defeat Kage Witches", Kinds = new[] { "witch" }, Need = 2, At = new Vector2(-44, -34), Xp = 260, Gold = 160, Item = "m_head", Ask = new[] { "The lake has started to freeze at the edges, in the middle of spring.", "Kage Witches stand on the far shore, north of the pier. Get in close, they hate that." }, Done = new[] { "The lilies are opening again. Thank you.", "The witches left a hat behind. It is a very good hat." } },
            new Quest { Name = "The cracked mirror", Goal = "Defeat the Mirror Captain", Kinds = new[] { "captain" }, Need = 1, At = new Vector2(4, -86), Xp = 500, Gold = 400, Item = "d_body", Ask = new[] { "One Kage gives the others their orders. The Mirror Captain waits in the ruins, all the way north.", "When the ground glows red, move. Bring potions, and come back in one piece." }, Done = new[] { "The mirror is quiet. For now.", "It will crack again one day, and the Captain will come back stronger. So will you." } },
        };

        static readonly Dictionary<string, Item> ById = new Dictionary<string, Item>();
        static readonly Dictionary<string, FoeKind> FoeById = new Dictionary<string, FoeKind>();

        static Data()
        {
            foreach (var i in ItemList) ById[i.Id] = i;
            foreach (var f in FoeList) FoeById[f.Id] = f;
        }

        public static bool HasItem(string id) { return id != null && ById.ContainsKey(id); }
        public static Item Item(string id) { return ById[id]; }
        public static FoeKind Foe(string id) { return FoeById[id]; }
        public static int SlotIndex(string slot) { return Array.IndexOf(Slots, slot); }
    }
}
