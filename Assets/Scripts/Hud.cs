using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Hanamori
{
    /// Everything on screen: touch controls, bars, map, damage numbers and dialogue. The menus are in HudPanels.cs.
    public sealed partial class Hud
    {
        public enum Screens { Title, Game, Dialog, Menu, Shop }

        static readonly Color Ink = U.Hex("33304f"), Paper = U.Hex("fffaf3"), Pink = U.Hex("f56f98"), Gold = U.Hex("f5b93c"), Green = U.Hex("55c98a"), Blue = U.Hex("4fa8ee");
        static readonly Color Dark = new Color(0.2f, 0.19f, 0.33f, 0.55f), Outline = new Color(0.16f, 0.14f, 0.28f, 0.75f), Night = new Color(0.12f, 0.11f, 0.22f, 0.55f);

        sealed class Knob { public Vector2 At; public float R, Press; }
        sealed class Num { public Vector3 P; public string S; public Color C; public bool Big; public float T, Dx; }
        sealed class Note { public string S; public float T; }
        sealed class Card { public string Id, Note; public int Plus; public float T; }

        public Screens Mode = Screens.Title;
        public Vector2 Size { get; private set; }
        public bool Tall { get { return Size.y > Size.x; } }

        readonly Game _game;
        readonly Paint _p;
        readonly Dictionary<string, Knob> _knobs = new Dictionary<string, Knob>();
        readonly Dictionary<int, string> _touch = new Dictionary<int, string>(); // finger and what it does
        readonly List<Num> _nums = new List<Num>();
        readonly List<Note> _toasts = new List<Note>(), _gains = new List<Note>();
        readonly List<Card> _cards = new List<Card>();
        readonly Texture2D _map;
        float _k = 1f, _holding, _placeT, _hurt, _shownHp = 1f, _hintT, _nearT, _bannerT, _mouseT, _mouseMoved;
        Vector2 _origin, _stick, _stickAt, _mouseAt;
        Rect _full;                 // the whole screen, seen from the safe part
        bool _stickOn, _holdAttack, _touchUi;
        string _place = "", _hint = "", _bannerA, _bannerB;
        Game.Near _near;

        public static Hud Make(Game game)
        {
            var g = new GameObject("Screen");
            g.transform.SetParent(game.transform, false);
            return new Hud(game, g);
        }

        Hud(Game game, GameObject host)
        {
            _game = game;
            _p = new Paint(host);
            _touchUi = Application.isMobilePlatform;
            Input.simulateMouseWithTouches = false;
            Input.multiTouchEnabled = true;
            _map = new Texture2D(World.MapSize, World.MapSize, TextureFormat.RGBA32, false) { name = "Map", wrapMode = TextureWrapMode.Clamp };
            _map.SetPixels32(game.World.MapPixels);
            _map.Apply(false, true);
            foreach (var n in new[] { "attack", "skill", "dodge", "jump", "swap", "potion", "menu", "use" }) _knobs[n] = new Knob();
            Layout();
        }

        void Layout()
        {
            float w = Screen.width, h = Screen.height, small = Mathf.Min(w, h);
            float units = _touchUi ? 390f : Mathf.Clamp(small / 1.25f, 430f, 720f);
            _k = Mathf.Max(0.5f, small / units);
            // keep the controls away from the camera hole and the rounded corners of a phone
            var safe = Screen.safeArea;
            if (safe.width < w * 0.6f || safe.height < h * 0.6f) safe = new Rect(0, 0, w, h);
            _origin = new Vector2(safe.xMin, h - safe.yMax);
            Size = safe.size / _k;
            _full = new Rect(-_origin.x / _k, -_origin.y / _k, w / _k, h / _k);
            var a = Size - new Vector2(78, 88);
            Set("attack", a, 39); Set("skill", a + new Vector2(-86, 26), 28); Set("dodge", a + new Vector2(-74, -44), 28);
            Set("jump", a + new Vector2(-10, -88), 25); Set("swap", a + new Vector2(-146, -4), 22); Set("potion", a + new Vector2(-132, -66), 20);
            Set("menu", new Vector2(Size.x - 124, 34), 20);
            Set("use", new Vector2(Size.x * 0.5f + (Tall ? 0 : 60), Size.y - (Tall ? 236 : 112)), 26);
        }

        void Set(string n, Vector2 at, float r) { _knobs[n].At = at; _knobs[n].R = r; }

        // -------------------------------------------------------------- input
        /// where the stick points, turned with the camera
        public Vector3 StickWorld(float yaw)
        {
            if (Mode != Screens.Game) return Vector3.zero;
            var v = new Vector2(_stick.x, -_stick.y);
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v.x += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v.y -= 1f;
            v = Vector2.ClampMagnitude(v, 1f);
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            return new Vector3(c * v.x + s * v.y, 0, -s * v.x + c * v.y);
        }

        Vector2 ToUnits(Vector2 px) { return new Vector2((px.x - _origin.x) / _k, (Screen.height - px.y - _origin.y) / _k); }

        void ReadInput()
        {
            _tapped = false;
            _released = false;
            if (Input.touchCount > 0)
            {
                _touchUi = true;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    var at = ToUnits(t.position);
                    if (t.phase == TouchPhase.Began) Down(t.fingerId, at, false);
                    else if (t.phase == TouchPhase.Moved) Drag(t.fingerId, at, new Vector2(t.deltaPosition.x, -t.deltaPosition.y) / _k);
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) Up(t.fingerId, at, t.phase == TouchPhase.Canceled);
                }
            }
            else if (Input.mousePresent)
            {
                var at = ToUnits(Input.mousePosition);
                if (Input.GetMouseButtonDown(0)) { _mouseAt = at; Down(99, at, true); }
                else if (Input.GetMouseButton(0) && at != _mouseAt) { Drag(99, at, at - _mouseAt); _mouseAt = at; }
                if (Input.GetMouseButtonUp(0)) Up(99, at, false);
                float wheel = Input.mouseScrollDelta.y;
                if (wheel != 0f && Mode == Screens.Game) _game.Zoom = Mathf.Clamp(_game.Zoom - wheel * 0.4f, 2.6f, 8.5f);
                else if (wheel != 0f) _scroll -= wheel * 40f;
            }
            if (!Input.anyKeyDown) return;
            if (Input.GetKeyDown(KeyCode.Escape)) Back(); // also the back gesture on Android
            else if (Mode == Screens.Dialog)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.J)) DialogNext();
            }
            else if (Mode == Screens.Game) Keys();
            else if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I)) Close();
        }

        void Keys()
        {
            if (Input.GetKeyDown(KeyCode.J)) { Fire("attack"); _holdAttack = false; }
            if (Input.GetKeyDown(KeyCode.K)) Fire("skill");
            if (Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.LeftShift)) Fire("dodge");
            if (Input.GetKeyDown(KeyCode.Space)) Fire("jump");
            if (Input.GetKeyDown(KeyCode.Q)) Fire("swap");
            if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.R)) Fire("potion");
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F)) Fire("use");
            if (Mode != Screens.Game) return;
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I)) OpenMenu("gear");
            else if (Input.GetKeyDown(KeyCode.M)) OpenMenu("map");
        }

        public void Back()
        {
            if (Mode == Screens.Game) OpenMenu("gear");
            else if (Mode == Screens.Dialog) DialogNext();
            else if (Mode != Screens.Title) Close();
            else if (_asking) _asking = false;
            else Application.Quit();
        }

        void Down(int id, Vector2 p, bool mouse)
        {
            if (Mode == Screens.Dialog) { DialogNext(); return; }
            if (Mode != Screens.Game) { PanelDown(id, p); return; }
            foreach (var b in _knobs)
            {
                if (b.Key == "use" && !_near.Any) continue;
                if ((p - b.Value.At).magnitude >= b.Value.R + 9f) continue;
                _touch[id] = b.Key;
                Fire(b.Key);
                return;
            }
            if ((p - new Vector2(Size.x - 52, 52)).magnitude < 46f) { OpenMenu("map"); return; }
            if (!mouse && p.x < Size.x * 0.46f && p.y > Size.y * 0.3f && !_stickOn)
            {
                _touch[id] = "stick";
                _stickOn = true;
                _stickAt = new Vector2(Mathf.Max(p.x, 62f), Mathf.Min(p.y, Size.y - 62f));
                _stick = (p - _stickAt) / 46f;
                return;
            }
            _touch[id] = "look";
            _mouseT = Time.unscaledTime;
            _mouseMoved = 0f;
        }

        void Drag(int id, Vector2 p, Vector2 by)
        {
            if (Mode != Screens.Game) { PanelDrag(id, p, by); return; }
            if (!_touch.TryGetValue(id, out string what)) return;
            if (what == "stick") _stick = Vector2.ClampMagnitude((p - _stickAt) / 46f, 1f);
            else if (what == "look" || what == "attack")
            {
                _game.TurnCamera(by * (id == 99 ? 0.0055f : 0.0075f));
                _mouseMoved += by.magnitude;
            }
        }

        void Up(int id, Vector2 p, bool lost)
        {
            if (Mode != Screens.Game) { PanelUp(id, p, lost); return; }
            if (!_touch.TryGetValue(id, out string what)) return;
            _touch.Remove(id);
            if (what == "stick") { _stick = Vector2.zero; _stickOn = false; }
            else if (what == "attack") _holdAttack = false;
            else if (what == "look" && id == 99 && Time.unscaledTime - _mouseT < 0.26f && _mouseMoved < 7f)
            {
                Fire("attack");
                _holdAttack = false;
            }
        }

        void ReleaseAll()
        {
            _touch.Clear();
            _stick = Vector2.zero;
            _stickOn = false;
            _holdAttack = false;
            _finger = -1;
        }

        void Fire(string b)
        {
            _knobs[b].Press = 0.18f;
            var h = _game.Hero;
            switch (b)
            {
                case "attack":
                    _holdAttack = true;
                    _holding = 0f;
                    h.PressAttack();
                    break;
                case "skill": h.PressSkill(); break;
                case "dodge": h.PressDodge(); break;
                case "jump": h.PressJump(); break;
                case "swap": h.PressSwap(); break;
                case "potion": h.PressPotion(); break;
                case "use": _game.Interact(); break;
                case "menu": OpenMenu("gear"); break;
            }
        }

        // -------------------------------------------------------------- messages
        public void Number(Vector3 p, string s, Color c, bool big)
        {
            if (_nums.Count > 40) _nums.RemoveAt(0);
            _nums.Add(new Num { P = p, S = s, C = c, Big = big, Dx = Random.Range(-14f, 14f) });
        }

        public void Say(string s)
        {
            if (_toasts.Count > 0 && _toasts[_toasts.Count - 1].S == s && _toasts[_toasts.Count - 1].T < 1.5f) return;
            _toasts.Add(new Note { S = s });
            if (_toasts.Count > 2) _toasts.RemoveAt(0);
        }

        public void Banner(string a, string b) { _bannerA = a; _bannerB = b; _bannerT = 0f; }
        public void ItemCard(string id, int plus, string note) { _cards.Add(new Card { Id = id, Plus = plus, Note = note }); }

        public void Gain(int xp, int gold)
        {
            _gains.Add(new Note { S = "+" + xp + " XP   +" + gold + " gold" });
            if (_gains.Count > 3) _gains.RemoveAt(0);
        }

        public void Place(string n)
        {
            if (_bannerA != null && _bannerT <= 1f) return;
            _place = n;
            _placeT = 3.2f;
        }

        public void Hurt() { _hurt = 0.6f; }

        public void Intro()
        {
            _hint = _touchUi ? "Left thumb: move.  Drag the right side: look around.\nTalk to the shrine keeper by the gate to begin."
                : "WASD to move, drag the mouse to look.  Click or J: attack,  K: skill,  Shift: dodge,  Q: sword or wand,  E: talk.\nTalk to the shrine keeper by the gate to begin.";
            _hintT = 14f;
        }

        public void ShowGame()
        {
            ReleaseAll();
            _nums.Clear(); _toasts.Clear(); _gains.Clear(); _cards.Clear();
            _bannerA = null;
            _placeT = 0f; _hintT = 0f; _hurt = 0f;
            _shownHp = G.Hp / G.MaxHp;
            _near = default;
            Mode = Screens.Game;
            _game.Paused = false;
        }

        // -------------------------------------------------------------- every frame
        static void Age(List<Note> l, float dt, float most)
        {
            for (int i = l.Count - 1; i >= 0; i--) if ((l[i].T += dt) > most) l.RemoveAt(i);
        }

        public void Tick(float dt)
        {
            Layout();
            ReadInput();
            foreach (var b in _knobs.Values) b.Press = Mathf.Max(0f, b.Press - dt);
            if (_holdAttack && Mode == Screens.Game && (_holding += dt) > 0.25f) _game.Hero.PressAttack();
            for (int i = _nums.Count - 1; i >= 0; i--) if ((_nums[i].T += dt) > 0.85f) _nums.RemoveAt(i);
            Age(_toasts, dt, 3.4f);
            Age(_gains, dt, 2.6f);
            if (_bannerA != null && (_bannerT += dt) > 3.6f) _bannerA = null;
            if (_cards.Count > 0 && Mode != Screens.Dialog && (_cards[0].T += dt) > 3f) _cards.RemoveAt(0);
            _placeT -= dt;
            _hurt = Mathf.Max(0f, _hurt - dt);
            _hintT -= dt;
            if (Mode == Screens.Dialog) _lineT += dt;
            if (Mode == Screens.Game)
            {
                _shownHp = Mathf.Lerp(_shownHp, G.Hp / G.MaxHp, U.Ease(dt, 6f));
                _nearT -= dt;
                if (_nearT < 0f)
                {
                    _nearT = 0.15f;
                    _near = _game.NearThing();
                }
                // running to the side slowly turns the camera along
                if (_stick.magnitude > 0.2f && !_touch.ContainsValue("look")) _game.Yaw = U.Wrap(_game.Yaw + _stick.x * dt * 0.75f);
            }
            _p.Begin(_k, _origin);
            Draw(dt);
            _p.End();
            var then = _then;
            _then = null;
            then?.Invoke();
        }

        /// done after drawing, so nothing changes halfway through a frame
        Action _then;

        void Draw(float dt)
        {
            if (Mode == Screens.Title) { DrawTitle(); return; }
            if (Mode == Screens.Game || Mode == Screens.Dialog) DrawMarks();
            if (Mode == Screens.Game)
            {
                DrawStatus();
                DrawMap();
                DrawControls();
            }
            if (Mode == Screens.Dialog) DrawDialog();
            if (Mode == Screens.Menu) DrawMenu(dt);
            if (Mode == Screens.Shop) DrawShop(dt);
            DrawMessages();
        }

        // -------------------------------------------------------------- drawing
        void Bar(Rect r, float v, Color c, float ghost = -1f)
        {
            _p.Round(Paint.Grow(r, 1.5f), Night, r.height);
            v = Mathf.Clamp01(v);
            if (ghost > v) _p.Round(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * ghost), r.height), new Color(1f, 0.95f, 0.85f, 0.85f), r.height * 0.5f);
            if (v > 0f) _p.Round(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * v), r.height), c, r.height * 0.5f);
        }

        void Mid(Vector2 p, string s, float size, Color c, float w, float line) { _p.Outlined(p, s, size, c, Paint.Bold, Paint.Side.Middle, w, line, Outline); }
        void Left(Vector2 p, string s, float size, Color c, float line, string font = Paint.Bold) { _p.Outlined(p, s, size, c, font, Paint.Side.Left, 0f, line, Outline); }

        bool Project(Vector3 p, out Vector2 at)
        {
            var s = _game.Cam.WorldToScreenPoint(p);
            at = ToUnits(s);
            return s.z > 0.05f;
        }

        void DrawMarks()
        {
            var hero = _game.Hero;
            foreach (var f in _game.Foes)
            {
                if (!f.Alive || !f.Awake || f.Kind.Boss) continue;
                float ds = (f.Pos - hero.Pos).magnitude;
                if (ds > 22f || (f.BarT <= 0f && !f.Angry && ds > 13f) || !Project(f.Pos + Vector3.up * f.HeadY, out var p)) continue;
                Mid(p + new Vector2(-70, -7), "Lv " + f.Level + "  " + f.Kind.Name, 10, f.Level <= G.Level + 2 ? Color.white : U.Hex("ffb3a8"), 140, 4);
                Bar(new Rect(p.x - 23, p.y, 46, 4), f.Hp / f.MaxHp, f.Cold <= 0f ? U.Hex("ff6b7d") : U.Hex("7fd8ff"));
            }
            if (Mode == Screens.Game)
                foreach (var n in _game.Npcs)
                    if ((n.Pos - hero.Pos).magnitude < 14f && Project(n.Pos + Vector3.up * (n.Body.Height + 0.12f), out var p)) Mid(p + new Vector2(-70, 0), n.Name, 12, U.Hex("fff3c9"), 140, 5);
            foreach (var n in _nums)
            {
                if (!Project(n.P, out var q)) continue;
                float size = (n.Big ? 25 : 18) * (1f + 0.7f * Mathf.Max(0f, 1f - n.T * 9f)), a = Mathf.Clamp01((0.85f - n.T) * 4f);
                _p.Outlined(q + new Vector2(n.Dx - 50, -n.T * 34f), n.S, size, U.Alpha(n.C, a), Paint.Bold, Paint.Side.Middle, 100, 6, new Color(0.22f, 0.13f, 0.3f, 0.85f));
            }
        }

        void DrawStatus()
        {
            var c = new Vector2(38, 40);
            _p.Circle(c, 28, new Color(1, 1, 1, 0.92f));
            _p.Circle(c, 25.5f, U.Hex("ffd3e0"));
            if (G.Hero != "custom") _p.Icon("hero_" + G.Hero, c + Vector2.up, 50);
            else _p.Icon("ui_star", c, 28, Pink);
            _p.Arc(c, 28.5f, -Mathf.PI / 2f, -Mathf.PI / 2f + U.Tau * Mathf.Clamp01((float)G.Xp / G.XpNeed), Gold, 3.5f);
            _p.Round(new Rect(c.x - 17, c.y + 17, 34, 15), Ink, 7);
            _p.Text(c + new Vector2(-17, 28.5f), "Lv " + G.Level, 10, Color.white, Paint.Bold, Paint.Side.Middle, 34);
            float w = Mathf.Min(150f, Size.x - 260f), part = G.Hp / G.MaxHp;
            bool low = part < 0.3f;
            Left(new Vector2(74, 26), G.HeroName, 13, Color.white, 5);
            Bar(new Rect(74, 33, w, 9), part, low ? U.Hex("ff6680") : U.Hex("63d68f"), _shownHp);
            Mid(new Vector2(74, 42), Mathf.CeilToInt(G.Hp) + " / " + Mathf.RoundToInt(G.MaxHp), 9, Color.white, w, 3);
            Bar(new Rect(74, 48, w * 0.8f, 5), G.Mp / G.MaxMp, U.Hex("6db8ff"));
            const float y = 80f;
            if (G.Quest < Data.Quests.Length)
            {
                var q = Data.Quests[G.Quest];
                string s = G.QuestState == 1 ? q.Goal + "  " + G.QuestCount + "/" + q.Need : G.QuestState == 2 ? "Return to the shrine keeper" : "Talk to the shrine keeper";
                _p.Icon("ui_star", new Vector2(19, y), 13, Gold);
                Left(new Vector2(30, y + 4.5f), s, 12, Color.white, 5);
                if (_game.Goal(out var goal)) Left(new Vector2(30, y + 19), Mathf.RoundToInt((U.ToPlan(_game.Hero.Pos) - goal).magnitude) + " m away", 10, U.Hex("ffe9b8"), 4, Paint.Plain);
            }
            foreach (var f in _game.Foes)
            {
                if (!f.Kind.Boss || !f.Alive || !f.Awake || !f.Angry) continue;
                float bw = Mathf.Min(340f, Size.x * 0.6f);
                var r = new Rect(Size.x / 2f - bw / 2f, Tall ? 128f : 34f, bw, 9);
                Mid(new Vector2(r.x, r.y - 7), "Lv " + f.Level + "  " + f.Kind.Name, 13, U.Hex("ffd9d9"), bw, 5);
                Bar(r, f.Hp / f.MaxHp, U.Hex("ff4d6a"));
            }
            if (_hurt <= 0f && !low) return;
            float a = Mathf.Max(_hurt * 0.5f, low ? 0.16f + 0.08f * Mathf.Sin(Time.time * 6f) : 0f);
            Frame(new Color(1f, 0.2f, 0.3f, a * 0.7f), 42f);
        }

        /// a glow along the edges of the whole screen
        void Frame(Color c, float d)
        {
            var clear = U.Alpha(c, 0f);
            _p.Fade(new Rect(_full.x, _full.y, d, _full.height), c, clear);
            _p.Fade(new Rect(_full.xMax - d, _full.y, d, _full.height), clear, c);
            for (int i = 0; i < 6; i++)
            {
                var k = U.Alpha(c, c.a * (1f - i / 6f));
                _p.Fade(new Rect(_full.x, _full.y + i * 6f, _full.width, 6f), k, k);
                _p.Fade(new Rect(_full.x, _full.yMax - (i + 1) * 6f, _full.width, 6f), k, k);
            }
        }

        static Vector2 MapUv(Vector2 plan) { return new Vector2((plan.x + World.Half) / (World.Half * 2f), 1f - (plan.y + World.Half) / (World.Half * 2f)); }

        void DrawMap()
        {
            var c = new Vector2(Size.x - 52, 52);
            const float r = 41f, span = 46f, k = r / span;
            var h = U.ToPlan(_game.Hero.Pos);
            _p.Circle(c, r + 3f, new Color(1, 1, 1, 0.92f));
            _p.RoundPicture(_map, c, r, MapUv(h), span / (World.Half * 2f));
            foreach (var f in _game.Foes)
            {
                if (!f.Alive) continue;
                var d = (U.ToPlan(f.Pos) - h) * k;
                if (d.magnitude < r - 3f) _p.Circle(c + d, f.Kind.Boss ? 4.5f : 2.6f, U.Hex("e5334f"));
            }
            foreach (var q in _game.World.Chests)
            {
                if (G.Opened.Contains(q.Id)) continue;
                var d = (q.At - h) * k;
                if (d.magnitude >= r - 4f) continue;
                _p.Box(new Rect(c.x + d.x - 3f, c.y + d.y - 2.4f, 6f, 4.8f), U.Hex("8a5a2e"));
                _p.Box(new Rect(c.x + d.x - 2.2f, c.y + d.y - 1.6f, 4.4f, 3.2f), U.Hex("ffd257"));
            }
            foreach (var n in _game.Npcs)
            {
                var d = (U.ToPlan(n.Pos) - h) * k;
                if (d.magnitude >= r - 3f) continue;
                _p.Circle(c + d, 3.4f, Color.white);
                _p.Circle(c + d, 2.4f, Blue);
            }
            if (_game.Goal(out var goal))
            {
                var d = Vector2.ClampMagnitude((goal - h) * k, r - 2f);
                _p.Icon("ui_star", c + d, 17, U.Hex("7a4a12"));
                _p.Icon("ui_star", c + d, 13, U.Hex("ffd23f"));
            }
            _p.Icon("ui_arrow", c, 15, Color.white, _game.Hero.Facing);
            _p.Icon("ui_arrow", c + U.Turn(new Vector2(0, 0.5f), _game.Hero.Facing), 11, Pink, _game.Hero.Facing);
            Draw("menu", "bag", new Color(0.2f, 0.19f, 0.33f, 0.62f), 0f, G.Points > 0);
        }

        void Draw(string id, string pic, Color col, float cool = 0f, bool dot = false, string small = null)
        {
            var b = _knobs[id];
            var c = b.At;
            float r = b.R * (b.Press > 0f ? 0.9f : 1f);
            _p.Circle(c, r, col);
            _p.Arc(c, r - 1f, 0f, U.Tau, new Color(1, 1, 1, 0.75f), 1.8f);
            _p.Icon("ui_" + pic, c, r * 1.12f, new Color(1, 1, 1, cool > 0f ? 0.45f : 1f));
            if (cool > 0f) Mid(c + new Vector2(-r, 6), cool.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), 15, Color.white, r * 2f, 5);
            if (dot)
            {
                var d = c + new Vector2(r * 0.72f, -r * 0.72f);
                _p.Circle(d, 6f, Color.white);
                _p.Circle(d, 4.5f, Pink);
            }
            if (small == null) return;
            _p.Round(new Rect(c.x + r * 0.3f, c.y + r * 0.36f, 18, 13), Ink, 6);
            _p.Text(c + new Vector2(r * 0.3f, r * 0.36f + 10f), small, 10, Color.white, Paint.Bold, Paint.Side.Middle, 18);
        }

        void DrawControls()
        {
            bool sword = G.Using == "sword";
            var el = Hero.ElementColor(Data.Item(G.Worn["wand"]).El);
            Draw("attack", sword ? "sword" : "wand", U.Alpha(sword ? Pink : U.Dark(el, 0.25f), 0.82f));
            Draw("skill", "burst", G.Mp >= 22f ? U.Alpha(U.Hex("6f63d9"), 0.8f) : Dark, _game.Hero.SkillCool);
            Draw("dodge", "dodge", Dark);
            Draw("jump", "up", Dark);
            Draw("swap", sword ? "wand" : "sword", Dark);
            Draw("potion", "potion", Dark, 0f, false, G.Potions.ToString());
            _p.Icon("ui_swap", _knobs["swap"].At + new Vector2(15, -15), 13, new Color(1, 1, 1, 0.9f));
            if (_touchUi)
            {
                var c = _stickOn ? _stickAt : new Vector2(86, Size.y - 92);
                float a = _stickOn ? 0.55f : 0.3f;
                _p.Circle(c, 48, new Color(0.2f, 0.19f, 0.33f, a * 0.6f));
                _p.Arc(c, 48, 0f, U.Tau, new Color(1, 1, 1, a + 0.15f), 2f);
                _p.Circle(c + _stick * 34f, 20, new Color(1, 1, 1, a + 0.25f));
            }
            if (!_near.Any) return;
            var u = _knobs["use"].At;
            _p.Round(new Rect(u.x - 46, u.y - 18, 92, 36), Paper, 18, Gold, 2);
            _p.Icon(_near.Npc != null ? "ui_talk" : "ui_chest", u - new Vector2(24, 0), 19, Ink);
            _p.Text(u + new Vector2(-9, 5.5f), _near.Label, 15, Ink, Paint.Bold);
        }

        void DrawMessages()
        {
            float mid = Size.x / 2f;
            if (Mode != Screens.Dialog)
            {
                float y = Size.y * (Tall ? 0.60f : 0.66f);
                if (Mode != Screens.Game && Tall) y = Size.y * 0.36f;
                foreach (var t in _toasts)
                {
                    float a = Mathf.Clamp01(Mathf.Min(t.T * 6f, (3.4f - t.T) * 3f)), size = Mathf.Min(13f, 13f * (Size.x - 50f) / _p.Width(t.S, 13, Paint.Bold));
                    float w = _p.Width(t.S, size, Paint.Bold) + 30f;
                    _p.Round(new Rect(mid - w / 2f, y - 17, w, 26), new Color(0.17f, 0.15f, 0.3f, 0.78f * a), 13);
                    _p.Text(new Vector2(mid - w / 2f, y + 0.5f), t.S, size, new Color(1, 1, 1, a), Paint.Bold, Paint.Side.Middle, w);
                    y += 31f;
                }
            }
            if (Mode == Screens.Menu || Mode == Screens.Shop) { DrawItemCard(mid); return; }
            if (Mode != Screens.Game) return;
            float gy = Size.y * 0.42f;
            foreach (var t in _gains)
            {
                float a = Mathf.Clamp01((2.6f - t.T) * 2f);
                _p.Outlined(new Vector2(18, gy), t.S, 12, new Color(1f, 0.93f, 0.66f, a), Paint.Bold, Paint.Side.Left, 0, 4, new Color(0.2f, 0.14f, 0.3f, 0.7f));
                gy += 17f;
            }
            if (_bannerA != null)
            {
                float t = _bannerT, a = Mathf.Clamp01(Mathf.Min(t * 4f, (3.6f - t) * 2.5f)), y = Size.y * 0.27f;
                float g = Tween.OutCubic(Mathf.Clamp01(t * 3f)) * Mathf.Min(Size.x, 560f);
                Color solid = new Color(0.17f, 0.14f, 0.32f, 0.74f * a), clear = U.Alpha(solid, 0f);
                _p.Fade(new Rect(mid - g * 0.22f, y - 33, g * 0.44f, 62), solid, solid);
                _p.Fade(new Rect(mid - g * 0.5f, y - 33, g * 0.28f, 62), clear, solid);
                _p.Fade(new Rect(mid + g * 0.22f, y - 33, g * 0.28f, 62), solid, clear);
                float big = Mathf.Min(27f, 27f * (Size.x - 24f) / _p.Width(_bannerA, 27, Paint.Serif));
                _p.Text(new Vector2(0, y + 1), _bannerA, big, new Color(1f, 0.93f, 0.72f, a), Paint.Serif, Paint.Side.Middle, Size.x);
                _p.Text(new Vector2(0, y + 20), _bannerB, 13, new Color(1, 1, 1, a), Paint.Plain, Paint.Side.Middle, Size.x);
            }
            else if (_placeT > 0f)
            {
                float a = Mathf.Clamp01(Mathf.Min((3.2f - _placeT) * 3f, _placeT * 1.5f));
                _p.Outlined(new Vector2(0, Size.y * 0.26f), _place, 25, new Color(1, 1, 1, a), Paint.Serif, Paint.Side.Middle, Size.x, 7, new Color(0.2f, 0.2f, 0.42f, 0.55f));
            }
            DrawItemCard(mid);
            if (_hintT <= 0f || _cards.Count > 0 || _bannerA != null) return;
            float ha = Mathf.Clamp01(_hintT), hw = Mathf.Min(Size.x - (Tall ? 28f : 490f), 470f), hh = _p.TextHeight(_hint, 13, Paint.Plain, hw - 24f), hy = Tall ? Size.y * 0.34f : 14f;
            _p.Round(new Rect(mid - hw / 2f, hy, hw, hh + 18f), U.Alpha(Paper, 0.94f * ha), 12);
            _p.Paragraph(new Vector2(mid - hw / 2f + 12f, hy + 9f), _hint, 13, U.Alpha(Ink, ha), Paint.Plain, hw - 24f, Paint.Side.Middle);
        }

        void DrawItemCard(float mid)
        {
            if (_cards.Count == 0) return;
            var it = _cards[0];
            var d = Data.Item(it.Id);
            float t = it.T, a = Mathf.Clamp01(Mathf.Min(t * 6f, (3f - t) * 4f)), w = 252f;
            float y = Mathf.Lerp(-60f, Mode != Screens.Game ? 10f : Tall ? 122f : 78f, Tween.OutCubic(Mathf.Clamp01(t * 3.5f))), x = mid - w / 2f;
            var col = U.Alpha(Data.Rarity[d.Star - 1], a);
            _p.Round(new Rect(x, y, w, 52), U.Alpha(Paper, a), 14, col, 2);
            _p.Round(new Rect(x + 6, y + 6, 40, 40), col, 9);
            _p.Icon(it.Id, new Vector2(x + 26, y + 26), 38, new Color(1, 1, 1, a));
            _p.Text(new Vector2(x + 54, y + 22), d.Title(it.Plus), 14, U.Alpha(Ink, a), Paint.Bold);
            for (int i = 0; i < d.Star; i++) _p.Icon("ui_star", new Vector2(x + 60 + i * 12, y + 36), 11, U.Alpha(Gold, a));
            _p.Text(new Vector2(x + 64 + d.Star * 12, y + 40), it.Note, 11, U.Alpha(Pink, a), Paint.Bold);
        }

        // -------------------------------------------------------------- dialogue
        Game.Npc _who;
        string[] _lines;
        int _line;
        float _lineT;
        Action _done;
        const float Speed = 55f; // letters a second

        public void Dialog(Game.Npc n, string[] lines, Action done)
        {
            ReleaseAll();
            _who = n;
            _lines = lines;
            _line = 0;
            _lineT = 0f;
            _done = done;
            Mode = Screens.Dialog;
            Sfx.Play("ui");
        }

        void DialogNext()
        {
            if (_lineT * Speed < _lines[_line].Length && _lineT > 0.05f) { _lineT = 99f; return; }
            if (_lineT < 0.2f) return;
            _line++;
            _lineT = 0f;
            Sfx.Play("ui");
            if (_line < _lines.Length) return;
            _line = 0;
            ReleaseAll();
            Mode = Screens.Game;
            _who.Body.Play("idle", 0.3f);
            var done = _done;
            _done = null;
            done?.Invoke();
        }

        void DrawDialog()
        {
            float w = Mathf.Min(Size.x - 20f, 620f), h = Tall ? 142f : 118f;
            var r = new Rect(Size.x / 2f - w / 2f, Size.y - h - 16f, w, h);
            _p.Round(r, U.Alpha(Paper, 0.96f), 18, U.Hex("ffd3e0"), 3);
            var pc = new Vector2(r.x + 48, r.y + 14);
            _p.Circle(pc, 41, Paper);
            _p.Circle(pc, 37, U.Hex("ffd3e0"));
            _p.Icon("hero_" + _who.Id, pc + Vector2.up, 74);
            _p.Text(new Vector2(r.x + 98, r.y + 28), _who.Name, 18, Pink, Paint.Bold);
            _p.Text(new Vector2(r.x + 106 + _p.Width(_who.Name, 18, Paint.Bold), r.y + 28), _who.Title, 12, U.Alpha(Ink, 0.6f));
            string s = _lines[_line];
            int shown = Mathf.Min(s.Length, (int)(Mathf.Min(_lineT, 90f) * Speed));
            _p.Paragraph(new Vector2(r.x + 24, r.y + 57), s, 15, Ink, Paint.Plain, w - 48f, Paint.Side.Left, shown);
            if (shown < s.Length) return;
            float y = r.yMax - 22f + Mathf.Sin(Time.time * 6f) * 2f;
            _p.Shape(Pink, new Vector2(r.xMax - 34, y), new Vector2(r.xMax - 20, y), new Vector2(r.xMax - 27, y + 9));
        }
    }
}
