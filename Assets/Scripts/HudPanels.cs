using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    /// The title screen, the bag, levels, map, settings and shop.
    public sealed partial class Hud
    {
        int _finger = -1;           // the finger that is on a panel
        Vector2 _from, _at;         // where it came down and where it is
        float _moved, _scroll, _scrollMost, _glide;
        bool _tapped, _released, _dragging;
        float _seeTop = -1e9f, _seeBottom = 1e9f; // buttons outside a list's window can't be pressed

        string _tab = "gear", _sel = "", _heroName = "", _heroLine = "", _note = "";
        bool _asking;               // "Start over?"
        Json _saved = Json.None;
        public Game.Npc ShopNpc { get; private set; }

        void PanelDown(int id, Vector2 p)
        {
            if (_finger >= 0 && _finger != id) return;
            _finger = id;
            _from = _at = p;
            _moved = 0f;
            _glide = 0f;
            _dragging = false;
        }

        void PanelDrag(int id, Vector2 p, Vector2 by)
        {
            if (id != _finger) return;
            _at = p;
            _moved = Mathf.Max(_moved, (p - _from).magnitude);
            if (_moved > 9f) _dragging = true;
            if (!_dragging || Mode == Screens.Title) return;
            _scroll -= by.y;
            _glide = -by.y / Mathf.Max(0.008f, Time.deltaTime);
        }

        void PanelUp(int id, Vector2 p, bool lost)
        {
            if (id != _finger) return;
            _at = p;
            _finger = -1;
            _released = true;
            _tapped = !lost && !_dragging;
        }

        // -------------------------------------------------------------- buttons
        bool Inside(Rect r, Vector2 p) { return r.Contains(p) && p.y > _seeTop && p.y < _seeBottom; }
        bool Pressed(Rect r) { return _finger >= 0 && !_dragging && Inside(r, _from) && Inside(r, _at); }
        bool Clicked(Rect r) { return _tapped && Inside(r, _from) && Inside(r, _at); }

        enum Look { Plain, Strong, Tab }

        bool Button(Rect r, string text, Look look = Look.Plain, bool on = true, float size = 14f, string sound = "ui", string icon = null) { return Button(r, text, look == Look.Tab ? Ink : Pink, look, on, size, sound, icon); }
        bool Button(Rect r, string text, Color col, Look look, bool on, float size = 14f, string sound = "ui", string icon = null)
        {
            bool down = on && Pressed(r), strong = look != Look.Plain;
            if (strong) _p.Round(r, on ? down ? U.Dark(col, 0.1f) : col : U.Alpha(col, 0.4f), 14);
            else _p.Round(r, down ? U.Hex("ffdbe6") : new Color(1, 1, 1, on ? 1f : 0.45f), 12, U.Hex("eadfe6"), 1);
            var ink = strong ? Color.white : U.Alpha(Ink, on ? 1f : 0.45f);
            if (icon != null) _p.Icon(icon, r.center, Mathf.Min(r.width, r.height) * 0.52f, down ? Ink : col);
            if (!string.IsNullOrEmpty(text))
            {
                float fit = Mathf.Min(size, size * (r.width - 12f) / _p.Width(text, size, Paint.Bold));
                _p.Text(new Vector2(r.x, r.center.y + fit * 0.38f), text, fit, ink, Paint.Bold, Paint.Side.Middle, r.width);
            }
            if (!on || !Clicked(r)) return false;
            _tapped = false;
            if (sound != null) Sfx.Play(sound);
            return true;
        }

        bool ItemButton(Rect r, string id, bool worn, bool selected, int plus)
        {
            var it = Data.Item(id);
            var col = Data.Rarity[it.Star - 1];
            _p.Round(r, Pressed(r) ? U.Light(col, 0.15f) : col, 12, selected ? Pink : new Color(1, 1, 1, 0.8f), selected ? 3 : 1);
            _p.Icon(id, r.center, r.width - 6f);
            for (int i = 0; i < it.Star; i++) _p.Icon("ui_star", new Vector2(r.x + 8.5f + i * 8.5f, r.yMax - 8.5f), 9, U.Hex("fff3bf"));
            if (worn)
            {
                var c = new Vector2(r.xMax - 10, r.y + 10);
                _p.Circle(c, 8, Color.white);
                _p.Circle(c, 6.5f, Green);
                _p.Line(c + new Vector2(-3.5f, 0), c + new Vector2(-0.8f, 2.8f), Color.white, 2f);
                _p.Line(c + new Vector2(-0.8f, 2.8f), c + new Vector2(3.4f, -2.6f), Color.white, 2f);
            }
            if (plus > 0) _p.Outlined(new Vector2(r.x + 5, r.y + 14), "+" + plus, 12, Color.white, Paint.Bold, Paint.Side.Left, 0, 4, Ink);
            if (!Clicked(r)) return false;
            _tapped = false;
            return true;
        }

        // -------------------------------------------------------------- lists that move with the finger
        float ListStart(Rect r, float dt)
        {
            if (_finger < 0 && Mathf.Abs(_glide) > 5f)
            {
                _scroll += _glide * dt;
                _glide *= Mathf.Exp(-dt * 5f);
            }
            _scroll = Mathf.Clamp(_scroll, 0f, Mathf.Max(0f, _scrollMost));
            _seeTop = r.yMin;
            _seeBottom = r.yMax;
            _p.ClipTo(r.yMin, r.yMax);
            return r.y - _scroll;
        }

        void ListEnd(Rect r, float bottom)
        {
            _p.ClipOff();
            _seeTop = -1e9f;
            _seeBottom = 1e9f;
            float length = bottom + _scroll - r.y;
            _scrollMost = length - r.height;
            if (_scrollMost <= 1f) return;
            float h = Mathf.Max(24f, r.height * r.height / length), y = r.y + (r.height - h) * Mathf.Clamp01(_scroll / _scrollMost);
            _p.Round(new Rect(r.xMax - 4f, y, 4f, h), U.Alpha(Ink, 0.35f), 2);
        }

        float Words(Vector2 at, string s, float size, Color c, float w, string font = Paint.Plain, Paint.Side side = Paint.Side.Left) { return _p.Paragraph(at, s, size, c, font, w, side); }

        // -------------------------------------------------------------- opening and closing
        /// leaves room to see the hero beside (landscape) or above (portrait) the panel
        Rect PanelRect()
        {
            if (Tall) return new Rect(8, Size.y * 0.40f, Size.x - 16, Size.y * 0.60f - 10);
            float w = Mathf.Min(Size.x * 0.62f, 560f);
            return new Rect(Size.x - w - 10, 10, w, Size.y - 20);
        }

        public void OpenMenu(string tab)
        {
            ReleaseAll();
            if (Mode != Screens.Menu) Sfx.Play("ui");
            Mode = Screens.Menu;
            _game.Paused = true;
            _game.Hero.Rest();
            _tab = tab;
            _scroll = _glide = 0f;
            _tapped = false;
        }

        public void OpenShop(Game.Npc n)
        {
            ReleaseAll();
            Mode = Screens.Shop;
            _game.Paused = true;
            _game.Hero.Rest();
            ShopNpc = n;
            _scroll = _glide = 0f;
            _tapped = false;
        }

        void Close()
        {
            ReleaseAll();
            Mode = Screens.Game;
            _game.Paused = false;
            _toasts.Clear();
            Sfx.Play("ui");
        }

        // -------------------------------------------------------------- menu
        void DrawMenu(float dt)
        {
            var pr = PanelRect();
            _p.Round(pr, U.Alpha(Paper, 0.97f), 18);
            var r = Paint.Grow(pr, -12f);
            string[] ids = { "gear", "stats", "map", "set" }, names = { "Bag", G.Points > 0 ? "Level  +" + G.Points : "Level", "Map", "Settings" };
            float w = (r.width - 44f - 20f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                string id = ids[i];
                if (Button(new Rect(r.x + i * (w + 5f), r.y, w, 44), names[i], id == _tab ? Look.Tab : Look.Plain, true, 13)) _then = () => OpenMenu(id);
            }
            if (Button(new Rect(r.xMax - 44, r.y, 44, 44), null, Ink, Look.Plain, true, 14, null, "ui_close")) _then = Close;
            r.yMin += 52f;
            if (_tab == "gear") DrawGear(r, dt);
            else if (_tab == "stats") DrawStats(r, dt);
            else if (_tab == "map") DrawBigMap(r);
            else DrawSettings(r, dt);
        }

        static readonly string[] StatKeys = { "atk", "mag", "def", "hp", "crit" }, StatNames = { "Attack", "Magic", "Defense", "Health", "Critical" };

        static string StatLine(string id, int plus, string against)
        {
            var parts = new List<string>();
            for (int i = 0; i < StatKeys.Length; i++)
            {
                string k = StatKeys[i];
                int a = Data.Item(id).Stat(k, plus), b = string.IsNullOrEmpty(against) ? 0 : Data.Item(against).Stat(k, G.Plus(against));
                if (a == 0 && b == 0) continue;
                string s = StatNames[i] + " " + a + (k == "crit" ? "%" : "");
                if (!string.IsNullOrEmpty(against) && a != b) s += " (" + (a > b ? "+" : "") + (a - b) + ")";
                parts.Add(s);
            }
            return string.Join(",  ", parts);
        }

        void DrawGear(Rect r, float dt)
        {
            if (!G.Bag.ContainsKey(_sel)) _sel = G.Worn[G.Using];
            var it = Data.Item(_sel);
            bool worn = G.Worn[it.Slot] == _sel;
            // details of the chosen piece
            string name = it.Title(G.Plus(_sel)), kind = Data.SlotNames[Data.SlotIndex(it.Slot)] + ", " + it.Star + " stars", stats = StatLine(_sel, G.Plus(_sel), G.Worn[it.Slot]);
            float tx = r.x + 81f, tw = r.width - 81f - 103f;
            float h = _p.TextHeight(name, 16, Paint.Bold, tw) + _p.TextHeight(kind, 12, Paint.Plain, tw) + _p.TextHeight(stats, 12, Paint.Bold, tw) + _p.TextHeight(it.Text, 12, Paint.Plain, tw) + 3f;
            var card = new Rect(r.x, r.y, r.width, Mathf.Max(62f, h) + 18f);
            _p.Round(card, U.Hex("f6eef4"), 14);
            ItemButton(new Rect(r.x + 9, r.y + 9, 62, 62), _sel, worn, false, G.Plus(_sel));
            float y = r.y + 9f;
            y += Words(new Vector2(tx, y), name, 16, Ink, tw, Paint.Bold) + 1f;
            y += Words(new Vector2(tx, y), kind, 12, U.Alpha(Ink, 0.75f), tw) + 1f;
            y += Words(new Vector2(tx, y), stats, 12, U.Hex("a03a63"), tw, Paint.Bold) + 1f;
            Words(new Vector2(tx, y), it.Text, 12, U.Alpha(Ink, 0.8f), tw);
            string act = worn && it.IsWeapon ? "In use" : worn ? "Take off" : "Equip";
            if (Button(new Rect(card.xMax - 93, card.center.y - 22, 84, 44), act, worn ? U.Hex("8d86a8") : Pink, Look.Strong, !(worn && it.IsWeapon), 14, "swap")) { string id = _sel; _then = () => G.Equip(id); }
            // everything you own, by slot
            var list = new Rect(r.x, card.yMax + 8f, r.width, r.yMax - card.yMax - 16f - 44f);
            var ids = new List<string>(G.Bag.Keys);
            ids.Sort((a, b) =>
            {
                int sa = Data.SlotIndex(Data.Item(a).Slot), sb = Data.SlotIndex(Data.Item(b).Slot);
                int by = sa != sb ? sa.CompareTo(sb) : G.Score(b).CompareTo(G.Score(a));
                return by != 0 ? by : string.CompareOrdinal(a, b);
            });
            const float cell = 56f, gap = 6f;
            int cols = Mathf.Max(1, (int)((r.width - 8f + gap) / (cell + gap)));
            float top = ListStart(list, dt);
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (!ItemButton(new Rect(r.x + i % cols * (cell + gap), top + i / cols * (cell + gap), cell, cell), id, G.Worn[Data.Item(id).Slot] == id, id == _sel, G.Plus(id))) continue;
                Sfx.Play("ui");
                _then = () => _sel = id;
            }
            ListEnd(list, top + (ids.Count + cols - 1) / cols * (cell + gap) - gap);
            _p.Text(new Vector2(r.x, r.yMax - 17f), G.Gold + " gold     " + G.Potions + " potions", 13, Ink, Paint.Bold);
            if (Button(new Rect(r.xMax - 124, r.yMax - 44, 124, 44), "Wear the best", Look.Plain, true, 14, "swap")) _then = G.WearBest;
        }

        void DrawStats(Rect r, float dt)
        {
            float y = ListStart(r, dt), w = r.width - 8f;
            y += Words(new Vector2(r.x, y), G.HeroName + ", level " + G.Level, 19, Ink, w, Paint.Bold) + 7f;
            _p.Round(new Rect(r.x, y, w, 12), U.Hex("eadfe6"), 6);
            if (G.Xp > 0) _p.Round(new Rect(r.x, y, Mathf.Max(12f, w * Mathf.Clamp01((float)G.Xp / G.XpNeed)), 12), Gold, 6);
            y += 19f;
            y += Words(new Vector2(r.x, y), G.Xp + " of " + G.XpNeed + " XP to level " + (G.Level + 1), 12, U.Alpha(Ink, 0.8f), w) + 7f;
            string[] names = { "Health", "Energy", "Sword attack", "Magic attack", "Defense", "Critical" };
            string[] values = { Mathf.RoundToInt(G.MaxHp).ToString(), Mathf.RoundToInt(G.MaxMp).ToString(), Mathf.RoundToInt(G.Attack).ToString(), Mathf.RoundToInt(G.MagicPower).ToString(), Mathf.RoundToInt(G.Defense).ToString(), Mathf.RoundToInt(G.Crit * 100f) + "%" };
            float half = (w - 20f) / 2f;
            for (int i = 0; i < 6; i++)
            {
                float x = r.x + i % 2 * (half + 20f), by = y + i / 2 * 25f + 17f;
                _p.Text(new Vector2(x, by), names[i], 13, U.Alpha(Ink, 0.8f));
                _p.Text(new Vector2(x, by), values[i], 15, Ink, Paint.Bold, Paint.Side.Right, half);
            }
            y += 82f;
            y += Words(new Vector2(r.x, y), G.Points > 0 ? G.Points + " points to spend" : "You get 3 points each time you level up", 14, G.Points > 0 ? Pink : U.Alpha(Ink, 0.8f), w, Paint.Bold) + 7f;
            y = Raise(r.x, y, w, "power", "Power  " + G.Power, "Sword damage and a little critical chance");
            y = Raise(r.x, y, w, "magic", "Magic  " + G.Magic, "Spell damage and energy");
            y = Raise(r.x, y, w, "vitality", "Vitality  " + G.Vitality, "Health and defense");
            ListEnd(r, y);
        }

        float Raise(float x, float y, float w, string stat, string name, string what)
        {
            float tw = w - 68f, h = 15 * Paint.LineHeight + _p.TextHeight(what, 12, Paint.Plain, tw), row = Mathf.Max(44f, h);
            float ty = y + (row - h) / 2f;
            ty += Words(new Vector2(x, ty), name, 15, Ink, tw, Paint.Bold);
            Words(new Vector2(x, ty), what, 12, U.Alpha(Ink, 0.8f), tw);
            if (Button(new Rect(x + w - 58, y + row / 2f - 22, 58, 44), "+1", Look.Strong, G.Points > 0)) _then = () => G.Spend(stat);
            return y + row + 7f;
        }

        void DrawBigMap(Rect r)
        {
            string q = "All quests done. The Captain returns stronger each time.";
            if (G.Quest < Data.Quests.Length)
            {
                var d = Data.Quests[G.Quest];
                q = G.QuestState == 0 ? "Talk to the shrine keeper in the village." : G.QuestState == 1 ? d.Name + ": " + d.Goal + ", " + G.QuestCount + " of " + d.Need + "." : d.Name + ": done. Return to the shrine keeper.";
            }
            float qh = _p.TextHeight(q, 13, Paint.Bold, r.width);
            var area = new Rect(r.x, r.y, r.width, r.height - qh - 8f);
            float s = Mathf.Min(area.width, area.height);
            var o = area.center - new Vector2(s, s) / 2f;
            const float cut = 0.08f;
            _p.Picture(_map, new Rect(o.x, o.y, s, s), new Rect(cut, cut, 1f - 2f * cut, 1f - 2f * cut));
            Vector2 On(Vector2 plan) { var uv = MapUv(plan); return o + new Vector2(uv.x - cut, 1f - uv.y - cut) / (1f - 2f * cut) * s; }
            foreach (var p in Data.Places)
            {
                var at = On(p.At);
                float w = _p.Width(p.Name, 11, Paint.Bold);
                at.x = Mathf.Clamp(at.x - w / 2f, o.x + 3f, o.x + s - w - 3f);
                _p.Outlined(at + new Vector2(0, -13), p.Name, 11, Color.white, Paint.Bold, Paint.Side.Left, 0, 5, U.Alpha(Ink, 0.8f));
            }
            foreach (var c in _game.World.Chests)
            {
                if (G.Opened.Contains(c.Id)) continue;
                _p.Icon("ui_chest", On(c.At), 13, U.Hex("6b3f1f"));
                _p.Icon("ui_chest", On(c.At), 10, U.Hex("ffd257"));
            }
            if (_game.Goal(out var goal))
            {
                var at = On(goal) + new Vector2(0, 6);
                _p.Icon("ui_star", at, 24, U.Hex("7a4a12"));
                _p.Icon("ui_star", at, 18, U.Hex("ffd23f"));
            }
            var h = On(U.ToPlan(_game.Hero.Pos));
            _p.Icon("ui_arrow", h, 20, Color.white, _game.Hero.Facing);
            _p.Icon("ui_arrow", h, 15, Pink, _game.Hero.Facing);
            Words(new Vector2(r.x, r.yMax - qh), q, 13, Ink, r.width, Paint.Bold);
        }

        float Choice(float x, float y, float w, string name, string[] options, int now, Action<int> pick)
        {
            y += Words(new Vector2(x, y), name, 13, U.Alpha(Ink, 0.8f), w, Paint.Bold) + 5f;
            float bw = (w - 6f * (options.Length - 1)) / options.Length;
            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                if (Button(new Rect(x + i * (bw + 6f), y, bw, 44), options[i], i == now ? Look.Tab : Look.Plain)) _then = () => { pick(k); G.Save(); };
            }
            return y + 51f;
        }

        void DrawSettings(Rect r, float dt)
        {
            float y = ListStart(r, dt), w = r.width - 8f;
            y = Choice(r.x, y, w, "Graphics", new[] { "Automatic", "Fast", "Pretty" }, G.Quality + 1, i => { G.Quality = i - 1; _game.ApplyQuality(); });
            y = Choice(r.x, y, w, "Sound", new[] { "Off", "Quiet", "Normal" }, G.Volume < 0.05f ? 0 : G.Volume < 0.6f ? 1 : 2, i => G.Volume = i == 0 ? 0f : i == 1 ? 0.35f : 0.8f);
            y = Choice(r.x, y, w, "Music", new[] { "Off", "On" }, G.Music ? 1 : 0, i => G.Music = i == 1);
            y += Words(new Vector2(r.x, y), "Progress saves by itself. Your own .vrm file stays on this device.", 12, U.Alpha(Ink, 0.8f), w) + 7f;
            if (Button(new Rect(r.x, y, w, 44), "Back to the title screen")) _then = _game.BackToTitle;
            y += 51f;
            y += Words(new Vector2(r.x, y), "Characters: VRoid Project sample avatars (CC0). Animations: Quaternius Universal Animation Library (CC0). Fonts: Zen Maru Gothic and Kaisei Decol (OFL). Made with Unity.", 11, U.Alpha(Ink, 0.75f), w);
            ListEnd(r, y);
        }

        // -------------------------------------------------------------- shop
        void DrawShop(float dt)
        {
            var pr = PanelRect();
            _p.Round(pr, U.Alpha(Paper, 0.97f), 18);
            var r = Paint.Grow(pr, -12f);
            _p.Text(new Vector2(r.x, r.y + 29f), ShopNpc.Name + "'s stall", 19, Ink, Paint.Bold);
            _p.Text(new Vector2(r.x, r.y + 28f), G.Gold + " gold", 15, U.Hex("9a6a10"), Paint.Bold, Paint.Side.Right, r.width - 84f);
            if (Button(new Rect(r.xMax - 72, r.y, 72, 44), "Leave", Look.Plain, true, 14, null)) _then = Close;
            r.yMin += 52f;
            var stock = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>("potion", 25) };
            int most = G.Level < 5 ? 3 : G.Level < 9 ? 4 : 5;
            foreach (var it in Data.ItemList)
            {
                int own = G.Bag.TryGetValue(it.Id, out int p) ? p : -1;
                if (it.Star <= most && own < 5) stock.Add(new KeyValuePair<string, int>(it.Id, Mathf.RoundToInt(it.Price * (1f + 0.6f * (own + 1)))));
            }
            stock.Sort((a, b) => a.Value != b.Value ? a.Value.CompareTo(b.Value) : string.CompareOrdinal(a.Key, b.Key));
            float y = ListStart(r, dt), w = r.width - 8f, tw = w - 48f - 84f - 20f;
            foreach (var s in stock)
            {
                string id = s.Key;
                int price = s.Value, own = G.Bag.TryGetValue(id, out int p) ? p : -1;
                bool potion = id == "potion";
                string name = potion ? "Potion" : own < 0 ? Data.Item(id).Name : Data.Item(id).Name + ", upgrade to +" + (own + 1);
                string what = potion ? "Restores almost half your health" : StatLine(id, Mathf.Max(0, own + 1), G.Worn[Data.Item(id).Slot]);
                float h1 = _p.TextHeight(name, 14, Paint.Bold, tw), h = h1 + _p.TextHeight(what, 12, Paint.Plain, tw), row = Mathf.Max(48f, h);
                if (potion) _p.Icon("ui_potion", new Vector2(r.x + 24, y + row / 2f), 44, U.Hex("e3567d"));
                else ItemButton(new Rect(r.x, y + row / 2f - 24, 48, 48), id, G.Worn[Data.Item(id).Slot] == id, false, 0);
                float ty = y + (row - h) / 2f;
                Words(new Vector2(r.x + 58, ty), name, 14, Ink, tw, Paint.Bold);
                Words(new Vector2(r.x + 58, ty + h1), what, 12, U.Alpha(Ink, 0.8f), tw);
                if (Button(new Rect(r.x + w - 84, y + row / 2f - 22, 84, 44), price + " gold", U.Hex("c98a1c"), Look.Strong, G.Gold >= price, 14, "gold")) _then = () => Buy(id, price);
                y += row + 7f;
            }
            ListEnd(r, y - 7f);
        }

        static void Buy(string id, int price)
        {
            if (G.Gold < price) return;
            G.Gold -= price;
            if (id != "potion") { G.Give(id); return; }
            G.Potions++;
            G.Refresh();
            G.Save();
        }

        // -------------------------------------------------------------- title screen
        public void ShowTitle()
        {
            ReleaseAll();
            Mode = Screens.Title;
            _asking = false;
            _note = "";
            _saved = G.Peek();
            _toasts.Clear();
            _cards.Clear();
        }

        public void TitleHero(string name, string line) { _heroName = name; _heroLine = line; }
        public void TitleNote(string s) { _note = s; }

        void DrawTitle()
        {
            bool tall = Tall, saved = _saved.Has("level");
            float w = Mathf.Min(Size.x - 32f, 340f), x = tall ? (Size.x - w) / 2f : Size.x * 0.75f - w / 2f, inner = w - 24f;
            float tx = tall ? 0f : Size.x * 0.52f, tw = tall ? Size.x : Size.x * 0.46f, ty = Size.y * (tall ? 0.06f : 0.07f), big = tall ? 58f : 64f;
            var rim = U.Hex("c4557f");
            big = Mathf.Min(big, big * (tw - 20f) / _p.Width("Hanamori", big, Paint.Serif));
            _p.Outlined(new Vector2(tx, ty + big * Paint.Ascent), "Hanamori", big, Color.white, Paint.Serif, Paint.Side.Middle, tw, 12, rim);
            _p.Outlined(new Vector2(tx, ty + big * Paint.LineHeight + 16f), "The Cracked Mirror", 19, Color.white, Paint.Serif, Paint.Side.Middle, tw, 8, rim);
            float note = _note != "" ? _p.TextHeight(_note, 12, Paint.Bold, inner) + 7f : 0f;
            float h = 24f + 72f + 7f + 44f + 7f + 44f + note;
            var card = new Rect(x, Size.y - h - (tall ? 18f : 16f), w, h);
            _p.Round(card, U.Alpha(Paper, 0.97f), 18);
            bool held = _tapped;
            if (_asking) _tapped = false; // the question on top gets the taps
            float left = card.x + 12f, y = card.y + 12f;
            if (Button(new Rect(left, y + 13, 46, 46), null, Pink, Look.Plain, !_asking, 14, "ui", "ui_left")) _then = () => _game.Pick(-1);
            if (Button(new Rect(card.xMax - 58, y + 13, 46, 46), null, Pink, Look.Plain, !_asking, 14, "ui", "ui_right")) _then = () => _game.Pick(1);
            Words(new Vector2(left + 50, y), _heroName, 21, Ink, inner - 100f, Paint.Bold, Paint.Side.Middle);
            Words(new Vector2(left + 50, y + 31), _heroLine, 13, U.Alpha(Ink, 0.85f), inner - 100f, Paint.Plain, Paint.Side.Middle);
            y += 79f;
            if (saved)
            {
                if (Button(new Rect(left, y, inner, 44), "Continue as " + _saved["hero_name"].Text("Vita") + ", level " + _saved["level"].Int(1), Look.Strong)) _then = _game.Resume;
                y += 51f;
                float half = (inner - 7f) / 2f;
                if (Button(new Rect(left, y, half, 44), "New game")) _then = () => _asking = true;
                if (Button(new Rect(left + half + 7f, y, half, 44), "Use my own VRoid")) _then = VrmFile.Choose;
            }
            else
            {
                if (Button(new Rect(left, y, inner, 44), "Start the adventure", Look.Strong)) _then = _game.StartNew;
                y += 51f;
                if (Button(new Rect(left, y, inner, 44), "Use my own VRoid (.vrm file)")) _then = VrmFile.Choose;
            }
            if (_note != "") Words(new Vector2(left, y + 51f), _note, 12, U.Hex("a03a63"), inner, Paint.Bold, Paint.Side.Middle);
            if (!_asking) return;
            _tapped = held;
            DrawQuestion();
        }

        void DrawQuestion()
        {
            _p.Box(_full, new Color(0.15f, 0.12f, 0.25f, 0.55f));
            const string text = "Your saved game will be replaced. This can't be undone.";
            float w = Mathf.Min(Size.x - 40f, 330f), inner = w - 24f, th = _p.TextHeight(text, 14, Paint.Plain, inner), h = 24f + 28f + 8f + th + 10f + 44f + 8f + 44f;
            float x = _full.center.x - w / 2f, y = _full.center.y - h / 2f;
            _p.Round(new Rect(x, y, w, h), Paper, 18);
            x += 12f; y += 12f;
            Words(new Vector2(x, y), "Start over?", 19, Ink, inner, Paint.Bold);
            y += 36f;
            Words(new Vector2(x, y), text, 14, Ink, inner);
            y += th + 10f;
            if (Button(new Rect(x, y, inner, 44), "Keep my saved game")) _then = () => _asking = false;
            y += 52f;
            if (Button(new Rect(x, y, inner, 44), "Replace it and start new", Look.Strong)) _then = _game.StartNew;
        }
    }
}
