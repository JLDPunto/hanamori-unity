using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Hanamori
{
    /// Ties everything together: title screen, camera, enemies, villagers, quests, combat results.
    public sealed class Game : MonoBehaviour
    {
        public sealed class Npc { public string Role, Name, Title, Id; public Vroid Body; public Vector3 Pos { get { return Body.transform.position; } } }
        sealed class Loot { public Transform Node; public string Id; public float T; public Fx.Bit Star, Glow; }
        sealed class Chest { public World.ChestSpot Spot; public Vector3 Pos; public Transform Lid; public bool Open; }
        /// what the hero can use right now
        public struct Near { public Npc Npc; public string Chest, Label; public bool Any { get { return Label != null; } } }

        static readonly Vector2 TitleSpot = new Vector2(-1.2f, 22.5f), Keeper = new Vector2(1.7f, 36.8f), Stall = new Vector2(9.4f, 46.6f), Start = new Vector2(0, 41);

        public static Game Me;
        public World World;
        public Hero Hero;
        public Hud Hud;
        public Camera Cam;
        public readonly List<Foe> Foes = new List<Foe>();
        public readonly List<Npc> Npcs = new List<Npc>();
        public readonly List<Bolt> Bolts = new List<Bolt>();
        public float Yaw, Pitch = -0.22f, Zoom = 5.2f;
        public bool Paused, Title = true;

        readonly Dictionary<string, Chest> _chests = new Dictionary<string, Chest>();
        readonly List<Loot> _loot = new List<Loot>();
        readonly Dictionary<string, Vroid> _titleHeroes = new Dictionary<string, Vroid>();
        readonly List<Foe> _order = new List<Foe>();
        Petals _petals;
        Transform _people, _marker;
        Vroid _custom;
        Vector3 _camPos, _look;
        float _shake, _slow, _down, _fight, _fpsT, _fps = 60f;
        int _fpsBad, _titleI, _width, _height;
        string _place = "";
        bool _wasMenu;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Me == null) new GameObject("Hanamori").AddComponent<Game>();
        }

        void Awake()
        {
            Me = this;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Tween.Clear();
            G.Unhook();
            G.LoadSettings();
            Mats.Setup();
            var valley = new GameObject("Valley").transform;
            valley.SetParent(transform, false);
            World = new World();
            World.Build(valley);
            _people = new GameObject("People").transform;
            _people.SetParent(transform, false);
            Fx.Setup(transform);
            Sfx.Setup(gameObject);
            MakeCamera();
            _petals = Petals.Make(transform);
            foreach (var c in World.Chests) MakeChest(c);
            Hud = Hud.Make(this);
            G.GotItem += (id, plus, note) => { Hud.ItemCard(id, plus, note); Sfx.Play("item"); };
            G.Leveled += OnLevel;
            G.Toast += Hud.Say;
            ApplyQuality();
            ShowTitle();
        }

        void MakeCamera()
        {
            // an empty scene has no camera; a scene with one keeps it
            Cam = Camera.main;
            if (Cam == null)
            {
                var g = new GameObject("Camera");
                g.tag = "MainCamera";
                Cam = g.AddComponent<Camera>();
            }
            if (Cam.GetComponent<AudioListener>() == null) Cam.gameObject.AddComponent<AudioListener>();
            Cam.fieldOfView = 58f;
            Cam.nearClipPlane = 0.08f;
            Cam.farClipPlane = 420f;
            Cam.clearFlags = CameraClearFlags.Skybox;
            Cam.allowHDR = false;
        }

        // -------------------------------------------------------------- title
        public void ShowTitle()
        {
            Title = true;
            Paused = false;
            _titleI = 0;
            var saved = G.Peek();
            string hero = saved["hero"].Text();
            for (int i = 0; i < Data.Heroes.Length; i++) if (Data.Heroes[i].Id == hero) _titleI = i;
            Hud.ShowTitle();
            if (hero == "custom" && _custom == null) _custom = VrmFile.LoadSaved();
            if (hero == "custom" && _custom != null) UseCustom(_custom); else Pick(0);
            var spot = Spot(TitleSpot);
            Shader.SetGlobalVector("_HeroPos", new Vector4(spot.x, spot.y, spot.z, 1f));
        }

        Vector3 Spot(Vector2 plan) { return U.Plan(plan.x, World.Ground(plan.x, plan.y), plan.y); }
        Vector3 Stand(Vector2 plan) { return U.Plan(plan.x, World.Floor(plan.x, plan.y), plan.y); }

        public void Pick(int step)
        {
            int n = Data.Heroes.Length + (_custom != null ? 1 : 0);
            _titleI = ((_titleI + step) % n + n) % n;
            foreach (var h in _titleHeroes.Values) h.Show(false);
            if (_custom != null) _custom.Show(false);
            Vroid v;
            if (_titleI == Data.Heroes.Length)
            {
                v = _custom;
                Hud.TitleHero("Your VRoid", "Loaded from your own file.");
            }
            else
            {
                var h = Data.Heroes[_titleI];
                if (!_titleHeroes.TryGetValue(h.Id, out v))
                {
                    v = Vroid.Create(h.Id);
                    v.transform.SetParent(_people, false);
                    _titleHeroes[h.Id] = v;
                }
                Hud.TitleHero(h.Name, h.Line);
            }
            v.Hold(Gear.Weapon("blade"));
            v.Show(true);
            v.transform.position = Spot(TitleSpot);
            v.transform.rotation = Quaternion.Euler(0, 180f - 0.25f * Mathf.Rad2Deg, 0);
            v.Play("sword_idle", 0f, 1f, true);
            v.Express("joy", 1.6f);
        }

        public void UseCustom(Vroid v)
        {
            if (_custom != null && _custom != v) Destroy(_custom.gameObject);
            _custom = v;
            v.transform.SetParent(_people, false);
            _titleI = Data.Heroes.Length;
            Pick(0);
        }

        public void StartNew()
        {
            if (_titleI == Data.Heroes.Length) G.Reset("custom", "Hero");
            else G.Reset(Data.Heroes[_titleI].Id, Data.Heroes[_titleI].Name);
            Begin();
            Hud.Intro();
        }

        public void Resume() { if (G.Load()) Begin(); }

        void Begin()
        {
            Vroid v = null;
            if (G.Hero == "custom")
            {
                v = _custom != null ? _custom : VrmFile.LoadSaved();
                _custom = null;
            }
            if (v == null) v = Vroid.Create(G.Hero != "custom" ? G.Hero : "vita");
            v.Show(true);
            foreach (var h in _titleHeroes.Values) Destroy(h.gameObject);
            _titleHeroes.Clear();
            Title = false;
            Hero = new Hero(v, World);
            Hero.Root.SetParent(_people, false);
            Hero.ShadowOn = World.Sun.shadows != LightShadows.None;
            Hero.Pos = Stand(G.HasPos ? G.Pos : Start);
            Hero.Root.position = Hero.Pos;
            Yaw = 0f;
            Pitch = -0.22f;
            _look = Hero.Pos + Vector3.up * 1.3f;
            _camPos = Hero.Pos + new Vector3(0, 2.5f, -6f);
            G.Playing = true;
            if (G.Hp <= 0f) G.Hp = G.MaxHp;
            _fight = 0f; _down = 0f; _slow = 0f; _place = "";
            SpawnAll();
            MakeNpcs();
            foreach (var c in _chests.Values) SetLid(c, G.Opened.Contains(c.Spot.Id));
            Hud.ShowGame();
            Sfx.Mood("explore");
            G.Refresh();
            G.Save();
        }

        /// saves and leaves the adventure
        public void BackToTitle()
        {
            G.Save();
            G.Playing = false;
            Sfx.Mood("");
            if (G.Hero == "custom") Hero.Body.transform.SetParent(_people, true);
            var body = Hero.Body;
            foreach (var s in new[] { "head", "body", "hands", "feet" }) body.Wear(s, "");
            Hero.Remove();
            if (G.Hero == "custom") _custom = body;
            Hero = null;
            foreach (var f in Foes) f.Remove();
            Foes.Clear();
            foreach (var b in Bolts) b.End();
            Bolts.Clear();
            foreach (var n in Npcs) Destroy(n.Body.gameObject);
            Npcs.Clear();
            foreach (var l in _loot) DropLoot(l);
            _loot.Clear();
            if (_marker != null) Destroy(_marker.gameObject);
            _wasMenu = false;
            Vroid.AllPace = 1f;
            foreach (var c in _chests.Values) SetLid(c, false);
            ShowTitle();
        }

        // -------------------------------------------------------------- people and things
        void SpawnAll()
        {
            var r = new Rng(5);
            foreach (var c in Data.Camps)
                for (int i = 0; i < c.Count; i++)
                {
                    var p = Vector2.zero;
                    for (int t = 0; t < 12; t++)
                    {
                        float x = c.X + r.N() * c.Spread * 0.6f, s = c.S + r.N() * c.Spread * 0.6f;
                        p = new Vector2(x, s);
                        if (World.Ground(p.x, p.y) > World.WaterY + 0.1f) break;
                    }
                    Foes.Add(new Foe(Data.Foe(c.Foe), c.Level + (c.Foe == "captain" ? G.BossWins * 3 : 0), Stand(p), World, _people));
                }
        }

        public void SpawnExtra(string kind, int level, Vector3 p)
        {
            p.y = World.Floor(p.x, -p.z);
            Foes.Add(new Foe(Data.Foe(kind), level, p, World, _people, true) { Angry = true });
            Fx.Me.Pillar(p, U.Hex("a45cff"), 0.8f, 3.5f, 0.9f);
        }

        void MakeNpcs()
        {
            for (int i = 0; i < 2; i++)
            {
                bool keeper = i == 0;
                string id = keeper ? (G.Hero != "shino" ? "shino" : "shibu") : (G.Hero != "vivi" ? "vivi" : "victoria");
                var v = Vroid.Create(id);
                v.transform.SetParent(_people, false);
                v.transform.position = Spot(keeper ? Keeper : Stall) + Vector3.up * (keeper ? 0f : 0.02f);
                v.transform.rotation = Quaternion.Euler(0, keeper ? -180f + 0.3f * Mathf.Rad2Deg : -90f - 0.3f * Mathf.Rad2Deg, 0);
                v.Play(keeper ? "idle" : "talk");
                string name = "";
                foreach (var h in Data.Heroes) if (h.Id == id) name = h.Name;
                Npcs.Add(new Npc { Role = keeper ? "keeper" : "merchant", Body = v, Name = name, Title = keeper ? "Shrine keeper" : "Merchant", Id = id });
                if (!_blocked) World.AddBlock(keeper ? Keeper.x : Stall.x, keeper ? Keeper.y : Stall.y, 0.35f);
            }
            _blocked = true;
            var k = new Mk();
            k.Gem(Xf.At(0, 0.12f, 0), 0.1f, 0.2f, U.Glow(U.Hex("ffd54a"), 0.9f), 4);
            _marker = Fx.Renderer("Quest marker", k.Done("Marker"), Mats.Prop, _people).transform;
        }
        bool _blocked;

        void MakeChest(World.ChestSpot c)
        {
            Color wood = U.Hex("8a5a3e"), gold = U.Hex("f0bd4f");
            var n = new GameObject("Chest " + c.Id).transform;
            n.SetParent(_people, false);
            n.localPosition = U.Plan(c.At.x, c.Y, c.At.y);
            n.localRotation = Quaternion.Euler(0, -0.4f * Mathf.Rad2Deg, 0);
            var k = new Mk();
            k.Box(Xf.At(0, 0.25f, 0), new Vector3(0.95f, 0.5f, 0.6f), wood);
            for (int i = -1; i <= 1; i++) k.Box(Xf.At(i * 0.4f, 0.25f, 0), new Vector3(0.1f, 0.52f, 0.64f), gold);
            Fx.Renderer("Box", k.Done("Chest"), Gear.Metal, n).shadowCastingMode = ShadowCastingMode.On;
            k = new Mk();
            var side = Xf.T(new Vector3(0, 0, 0.3f), new Vector3(0, 0, 90));
            k.Lathe(side * Xf.At(0, -0.475f, -0.3f), new[] { new Vector2(0, 0), new Vector2(0.31f, 0), new Vector2(0.31f, 0.95f), new Vector2(0, 0.95f) }, 10, wood, Mathf.PI);
            for (int i = -1; i <= 1; i++)
                k.Lathe(side * Xf.At(0, -i * 0.4f - 0.05f, -0.3f), new[] { new Vector2(0.33f, 0), new Vector2(0.33f, 0.1f), new Vector2(0.3f, 0.1f) }, 10, gold, Mathf.PI);
            k.Gem(Xf.At(0, -0.02f, 0.63f), 0.07f, 0.09f, U.Glow(U.Hex("7fe4ff"), 0.7f), 4);
            var lid = Fx.Renderer("Lid", k.Done("Chest lid"), Gear.Metal, n);
            lid.shadowCastingMode = ShadowCastingMode.On;
            lid.transform.localPosition = new Vector3(0, 0.5f, 0.3f);
            _chests[c.Id] = new Chest { Spot = c, Pos = n.localPosition, Lid = lid.transform };
            World.AddBlock(c.At.x, c.At.y, 0.5f);
        }

        static void SetLid(Chest c, bool open)
        {
            c.Open = open;
            c.Lid.localRotation = Quaternion.Euler(open ? 1.7f * Mathf.Rad2Deg : 0f, 0, 0);
        }

        // -------------------------------------------------------------- combat results
        public void Strike(Foe f, float damage, Vector3 from, float push, Color col, bool heavy = false)
        {
            bool c = Random.value < G.Crit;
            float v = damage * Random.Range(0.9f, 1.12f) * (c ? 1.75f : 1f) * (f.Frozen ? 1.25f : 1f);
            f.Hurt(v, from, push, heavy || c);
            Number(f.Center + new Vector3(Fx.Bell(0.2f), f.HeadY * 0.45f, 0), v, c ? U.Hex("ffd34d") : Color.white, c);
            Fx.Me.Pop(f.Center + (from - f.Pos).normalized * 0.3f + Vector3.up * 0.1f, col, c || heavy ? 1.35f : 0.95f);
            Sfx.Play(heavy || c ? "hit_heavy" : "hit", Random.Range(0.92f, 1.1f));
            _fight = 5f;
        }

        public void Number(Vector3 p, float v, Color col, bool big) { Hud.Number(p, Mathf.RoundToInt(v).ToString(), col, big); }

        public void FoeDown(Foe f)
        {
            int gap = Mathf.Clamp(f.Level - G.Level, -6, 6);
            int xp = Mathf.RoundToInt(f.Kind.Xp * (1f + 0.32f * (f.Level - 1)) * Mathf.Clamp(1f + gap * 0.1f, 0.25f, 1.6f));
            int gold = Mathf.RoundToInt(f.Kind.Gold * (1f + 0.2f * (f.Level - 1)) * Random.Range(0.8f, 1.25f));
            Hud.Gain(xp, gold);
            G.Gold += gold;
            G.Killed(f.Kind.Id);
            Fx.Me.Burst(f.Center, f.Kind.Slime ? f.Kind.Color : U.Hex("c79bff"), 1.2f);
            Sfx.Play("gold");
            var drops = f.Kind.Drops;
            if (f.Kind.Boss)
            {
                Shake(0.7f);
                G.Give(drops[(G.BossWins - 1) % drops.Length]);
                Hud.Banner("Mirror Captain defeated", G.BossWins == 1 ? "The valley can breathe again" : "He will return stronger");
            }
            else if (Random.value < f.Kind.Rate) Drop(f.Pos, drops[Random.Range(0, drops.Length)]);
            else if (Random.value < 0.22f) Drop(f.Pos, "potion");
            G.AddXp(xp);
        }

        void Drop(Vector3 p, string id)
        {
            var n = new GameObject("Loot " + id).transform;
            n.SetParent(_people, false);
            n.position = p;
            var col = id == "potion" ? U.Hex("ff8fa8") : Data.Rarity[Data.Item(id).Star - 1];
            Fx.Me.Pillar(Vector3.zero, col, 0.16f, 3.4f, 900f, n);
            _loot.Add(new Loot { Node = n, Id = id, Star = Fx.Me.Keep(Fx.Star, p + Vector3.up * 0.7f, 0.9f, col), Glow = Fx.Me.Keep(Fx.Glow, p + Vector3.up * 0.7f, 1.3f, U.Alpha(col, 0.8f)) });
        }

        static void DropLoot(Loot l)
        {
            l.Star.Gone = l.Glow.Gone = true;
            Destroy(l.Node.gameObject);
        }

        public void Alert(Foe f)
        {
            Hud.Number(f.Pos + Vector3.up * (f.HeadY + 0.2f), "!", U.Hex("ff5a5a"), true);
            if (f.Kind.Slime && _fight <= 0f) _fight = 2f;
        }

        /// only a couple of enemies may start a swing at the same time, so fights stay readable
        public bool MayAttack()
        {
            int busy = 0;
            foreach (var f in Foes) if (f.Alive && f.Awake && (f.State == Foe.Mode.Windup || f.State == Foe.Mode.Strike)) busy++;
            return busy < 2;
        }

        public bool InFight { get { return _fight > 0f; } }
        public void Shake(float a) { _shake = Mathf.Max(_shake, a); }
        public void HitStop(float t) { _slow = Mathf.Max(_slow, t); }

        /// ice that shoots out of the ground and melts
        public void Crystal(Vector3 p)
        {
            var k = new Mk();
            for (int i = 0; i < 3; i++)
                k.Gem(Xf.T(new Vector3(Fx.Bell(0.15f), 0.2f, Fx.Bell(0.15f)), new Vector3(Fx.Bell(14f), Random.value * 90f, Fx.Bell(14f))), Random.Range(0.12f, 0.22f), Random.Range(0.6f, 1.3f), U.Glow(U.Hex("bdf2ff"), 0.6f), 5);
            var mesh = k.Done("Crystal");
            var r = Fx.Renderer("Crystal", mesh, Mats.Prop, transform);
            var t = r.transform;
            t.localPosition = p;
            t.localScale = new Vector3(1, 0.05f, 1);
            Tween.Run(r, 0.12f, u => t.localScale = new Vector3(1, Mathf.Lerp(0.05f, 1f, u), 1),
                () => Tween.Run(r, 0.25f, u => t.localScale = Vector3.Lerp(Vector3.one, new Vector3(0.6f, 0.02f, 0.6f), u), () => { Destroy(r.gameObject); Destroy(mesh); }, 1.5f), Random.value * 0.12f);
        }

        public void Meteor(Vector3 p, float time, Action land)
        {
            var k = new Mk();
            k.Ball(Xf.One, 0.75f, 9, 7, U.Glow(U.Hex("ff7a3c"), 0.9f), U.Glow(U.Hex("ffd98a"), 1f));
            var mesh = k.Done("Meteor");
            var r = Fx.Renderer("Meteor", mesh, Mats.Prop, transform);
            var a = p + new Vector3(5, 13, -4);
            r.transform.localPosition = a;
            var glow = Fx.Me.Keep(Fx.Glow, a, 4f, U.Hex("ff8a4d"));
            Tween.Run(r, time, u =>
            {
                var q = Vector3.Lerp(a, p, u * u);
                r.transform.localPosition = q;
                glow.From = glow.To = q;
                Fx.Me.PopStar(q + new Vector3(Fx.Bell(0.4f), Fx.Bell(0.4f), Fx.Bell(0.4f)), U.Hex("ffb35c"), 1.2f);
            }, () =>
            {
                glow.Gone = true;
                Destroy(r.gameObject);
                Destroy(mesh);
                Fx.Me.Burst(p + Vector3.up * 0.5f, U.Hex("ff7a3c"), 3.4f);
                Fx.Me.Circle(p, 5f, U.Hex("ffb35c"), 0.5f);
                Shake(0.55f);
                Sfx.Play("boom");
                if (Hero != null) land();
            });
        }

        void OnLevel(int l)
        {
            Hud.Banner("Level " + l, "+3 points to spend in the menu");
            Sfx.Play("levelup");
            var gold = U.Hex("ffd36b");
            Fx.Me.Pillar(Vector3.zero, U.Alpha(gold, 0.45f), 0.8f, 4f, 1.5f, Hero.Root);
            Fx.Me.Circle(Hero.Pos, 2.4f, U.Alpha(gold, 0.55f), 0.9f);
            Hero.Body.Express("joy", 2f);
        }

        public void HeroDown()
        {
            _down = 2.6f;
            Hud.Say("You were knocked out");
        }

        // -------------------------------------------------------------- talking and picking up
        public Near NearThing()
        {
            if (Hero == null || !Hero.Alive) return default;
            foreach (var n in Npcs) if ((n.Pos - Hero.Pos).magnitude < 3.2f) return new Near { Npc = n, Label = "Talk" };
            foreach (var c in _chests.Values) if (!G.Opened.Contains(c.Spot.Id) && (c.Pos - Hero.Pos).magnitude < 2.3f) return new Near { Chest = c.Spot.Id, Label = "Open" };
            return default;
        }

        public void Interact()
        {
            var t = NearThing();
            if (!t.Any || Hero.State != Hero.Mode.Free) return;
            if (t.Npc != null) { Talk(t.Npc); return; }
            var c = _chests[t.Chest];
            G.Opened.Add(t.Chest);
            c.Open = true;
            Hero.Face(c.Pos);
            Hero.Body.Play("interact", 0.1f, 1.6f, true);
            Hero.Busy(0.9f);
            Sfx.Play("chest");
            Tween.Run(c.Lid, 0.45f, u => c.Lid.localRotation = Quaternion.Euler(1.7f * Mathf.Rad2Deg * Tween.OutBack(u), 0, 0), () =>
            {
                if (Hero == null) return;
                Fx.Me.Burst(c.Pos + Vector3.up * 0.6f, U.Hex("ffe08a"), 1.5f);
                var r = Data.Chests[t.Chest];
                G.Gold += r.Value;
                G.Potions++;
                G.Give(r.Key);
            }, 0.25f);
        }

        void Talk(Npc n)
        {
            Hero.Face(n.Pos);
            var to = Hero.Pos - n.Pos;
            n.Body.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0);
            n.Body.Express("joy", 1.5f);
            if (n.Role == "merchant") { Hud.OpenShop(n); return; }
            n.Body.Play("talk");
            if (G.Quest >= Data.Quests.Length)
            {
                Hud.Dialog(n, new[] { "The mirror still hums at night. Keep training, " + G.HeroName + ".", "The Mirror Captain comes back stronger every time you beat him. Good. So do you." }, null);
                return;
            }
            var q = Data.Quests[G.Quest];
            if (G.QuestState == 1)
            {
                Hud.Dialog(n, new[] { q.Goal + ": " + G.QuestCount + " of " + q.Need + " so far. The marker on your map shows the way." }, null);
                return;
            }
            if (G.QuestState == 2)
            {
                Hud.Dialog(n, q.Done, () =>
                {
                    G.Quest++;
                    G.QuestState = 0;
                    G.QuestCount = 0;
                    G.Gold += q.Gold;
                    G.Potions += 2;
                    Sfx.Play("quest");
                    G.Give(q.Item);
                    G.AddXp(q.Xp);
                    G.Save();
                });
                return;
            }
            var lines = new List<string>(q.Ask);
            if (G.Quest == 0) lines.Insert(0, "Welcome to Hanamori, " + G.HeroName + ".");
            Hud.Dialog(n, lines.ToArray(), () =>
            {
                G.QuestState = 1;
                G.QuestCount = 0;
                Hud.Banner(q.Name, q.Goal + " (" + q.Need + ")");
                Sfx.Play("quest");
                G.Refresh();
                G.Save();
            });
        }

        /// where the quest marker points, on the plan of the valley
        public bool Goal(out Vector2 at)
        {
            at = Keeper;
            if (G.Quest >= Data.Quests.Length) return false;
            if (G.QuestState == 1) at = Data.Quests[G.Quest].At;
            return true;
        }

        // -------------------------------------------------------------- every frame
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (Screen.width != _width || Screen.height != _height) ApplyQuality();
            Hud.Tick(dt);
            Tween.Tick(dt);
            G.Tick(dt);
            if (Title) TitleCamera();
            else Play(dt);
            World.Draw(Cam.transform.position, HighQuality);
        }

        void Play(float dt)
        {
            AutoQuality(dt);
            Vroid.AllPace = 1f;
            if (Paused)
            {
                if (Hud.Mode == Hud.Screens.Menu || Hud.Mode == Hud.Screens.Shop)
                {
                    MenuCamera(dt);
                    if (Hero.State == Hero.Mode.Free && Hero.OnFloor) Hero.Body.Play(G.Using == "sword" ? "sword_idle" : "idle", 0.2f);
                }
                else FollowCamera(dt);
                return;
            }
            float s = dt;
            if (_slow > 0f)
            {
                _slow -= dt;
                s = dt * 0.08f;
                Vroid.AllPace = 0.08f;
            }
            if (_wasMenu)
            {
                _wasMenu = false;
                Hero.Body.Show(true);
                foreach (var f in Foes) if (f.Awake && f.Alive) f.Show(true);
            }
            Hero.Move = Hud.StickWorld(Yaw);
            if (Hud.Mode == Hud.Screens.Dialog) Hero.Safe = 0.5f;
            Hero.Tick(s);
            for (int i = 0; i < Bolts.Count; i++) if (!Bolts[i].Done) Bolts[i].Tick(s);
            Bolts.RemoveAll(b => b.Done);
            TickFoes(s, dt);
            TickDown(dt);
            TickLoot(dt);
            G.Pos = new Vector2(Mathf.Round(Hero.Pos.x * 10f) / 10f, Mathf.Round(-Hero.Pos.z * 10f) / 10f);
            G.HasPos = true;
            Places();
            foreach (var n in Npcs)
            {
                bool near = (n.Pos - Hero.Pos).magnitude < 60f;
                n.Body.Show(near);
                if (n.Role != "keeper") continue;
                _marker.position = n.Pos + Vector3.up * (n.Body.Height + 0.35f + Mathf.Sin(Time.time * 4f) * 0.06f);
                _marker.localRotation = Quaternion.Euler(0, Time.time * -115f, 0);
                bool show = near && G.QuestState != 1 && G.Quest < Data.Quests.Length;
                if (_marker.gameObject.activeSelf != show) _marker.gameObject.SetActive(show);
            }
            _petals.Middle = Hero.Pos + new Vector3(-3f, 6f, 2f);
            FollowCamera(dt);
        }

        void TickFoes(float s, float dt)
        {
            float nearest = 99f;
            int seen = 0, cap = HighQuality ? 8 : 5;
            var at = Hero.Pos;
            _order.Clear();
            _order.AddRange(Foes);
            _order.Sort((a, b) => (a.Pos - at).sqrMagnitude.CompareTo((b.Pos - at).sqrMagnitude));
            foreach (var f in _order)
            {
                float ds = (f.Pos - at).magnitude;
                bool kage = !f.Kind.Slime;
                if (f.Alive && ds < (kage ? 46f : 55f) && (!kage || seen < cap))
                {
                    if (kage) seen++;
                    f.Wake();
                }
                else if (f.Alive && f.Awake && (ds > 52f || kage)) { f.Sleep(); f.Show(false); }
                if (f.Awake || !f.Alive) f.Tick(s);
                if (f.Alive && f.Awake && f.Angry)
                {
                    nearest = Mathf.Min(nearest, ds);
                    _fight = Mathf.Max(_fight, 2.5f);
                }
                if (!f.Extra || !f.Gone) continue;
                Foes.Remove(f);
                f.Remove();
            }
            _fight -= dt;
            if (_fight > 0f && nearest < 26f) Sfx.Mood("battle");
            else if (_fight <= 0f) Sfx.Mood("explore");
        }

        void TickDown(float dt)
        {
            if (_down <= 0f) return;
            _down -= dt;
            if (_down > 0f) return;
            int lost = G.Gold / 10;
            G.Gold -= lost;
            Hero.Revive(Stand(Start));
            foreach (var f in Foes) f.Angry = false;
            _fight = 0f;
            Hud.Say("You woke up in the village. You lost " + lost + " gold.");
            G.Refresh();
        }

        void TickLoot(float dt)
        {
            for (int i = _loot.Count - 1; i >= 0; i--)
            {
                var l = _loot[i];
                l.T += dt;
                l.Star.From = l.Star.To = l.Node.position + Vector3.up * (0.7f + Mathf.Sin(l.T * 3f) * 0.12f);
                if (l.T <= 0.5f || (l.Node.position - Hero.Pos).magnitude >= 1.5f) continue;
                _loot.RemoveAt(i);
                DropLoot(l);
                if (l.Id != "potion") { G.Give(l.Id); continue; }
                G.Potions++;
                Hud.Say("Picked up a potion");
                Sfx.Play("item");
                G.Refresh();
            }
        }

        void Places()
        {
            string here = "";
            foreach (var q in Data.Places) if ((G.Pos - q.At).magnitude < q.R) { here = q.Name; break; }
            if (here == _place) return;
            _place = here;
            if (here != "") Hud.Place(here);
        }

        // -------------------------------------------------------------- camera
        void Aim(Vector3 at)
        {
            var d = at - Cam.transform.position;
            if (d.sqrMagnitude > 0.0001f) Cam.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }

        void TitleCamera()
        {
            float t = Time.time;
            bool tall = Hud.Tall;
            var spot = Spot(TitleSpot);
            Cam.transform.position = spot + (tall ? new Vector3(0.9f, 1.25f, -4.4f) : new Vector3(1f, 1.15f, -3.6f)) + new Vector3(Mathf.Sin(t * 0.3f) * 0.18f, Mathf.Sin(t * 0.4f) * 0.05f, 0);
            Cam.fieldOfView = tall ? 52f : 42f;
            Aim(spot + (tall ? new Vector3(0.05f, 1.30f, 0) : new Vector3(0.95f, 1.08f, 0)));
            _petals.Middle = spot + new Vector3(-3f, 4f, 0);
        }

        public void TurnCamera(Vector2 d)
        {
            Yaw = U.Wrap(Yaw + d.x);
            Pitch = Mathf.Clamp(Pitch - d.y, -1.15f, 0.45f);
        }

        static Vector3 Flat(float yaw) { return new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); }

        /// turns to look at the hero from the front, next to the open panel
        void MenuCamera(float dt)
        {
            _wasMenu = true;
            bool tall = Hud.Tall, shop = Hud.Mode == Hud.Screens.Shop;
            Vector3 p, l;
            if (shop)
            {
                var b = Hud.ShopNpc.Body.transform;
                var o = b.forward;
                p = b.position + Vector3.up * 1.45f + o * (tall ? 2.7f : 2f);
                l = b.position + (tall ? Vector3.up * 0.55f : Vector3.up * 1.05f + Vector3.Cross(o, Vector3.up) * 0.95f);
            }
            else
            {
                float h = Hero.Body.Height;
                var a = Flat(Hero.Facing - 0.35f);
                p = Hero.Pos + Vector3.up * (h * 0.72f) + a * (tall ? 3.9f : 2.9f);
                l = Hero.Pos + (tall ? Vector3.up * (h * 0.12f) : Vector3.up * (h * 0.56f) + Vector3.Cross(a, Vector3.up) * 1.3f);
                foreach (var n in Npcs) n.Body.Show((n.Pos - Hero.Pos).magnitude > 5.5f);
                foreach (var e in Foes) if (e.Awake && e.Alive) e.Show((e.Pos - Hero.Pos).magnitude > 5.5f);
            }
            Hero.Body.Show(!shop);
            p.y = Mathf.Max(p.y, World.Ground(p) + 0.4f);
            float k = U.Ease(dt, 9f);
            _camPos = Vector3.Lerp(Cam.transform.position, p, k);
            Cam.transform.position = _camPos;
            _look = Vector3.Lerp(_look, l, k);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, 48f, k);
            Aim(_look);
        }

        void FollowCamera(float dt)
        {
            _look = Vector3.Lerp(_look, Hero.Pos + Vector3.up * (Hero.Body.Height * 0.86f), U.Ease(dt, 14f));
            float z = Zoom * (Hud.Tall ? 1.18f : 1f), cp = Mathf.Cos(Pitch);
            var dir = new Vector3(-Mathf.Sin(Yaw) * cp, -Mathf.Sin(Pitch), -Mathf.Cos(Yaw) * cp);
            float dist = z;
            for (int i = 1; i <= 10; i++)
            {
                var q = _look + dir * (z * i / 10f);
                if (World.Ground(q) <= q.y - 0.3f) continue;
                dist = Mathf.Max(1.2f, z * (i - 1) / 10f);
                break;
            }
            var p = _look + dir * dist;
            p.y = Mathf.Max(p.y, World.Ground(p) + 0.3f);
            _camPos = Vector3.Lerp(_camPos, p, U.Ease(dt, 18f));
            _shake = Mathf.Max(0f, _shake - dt * 1.4f);
            float t = Time.time * 30f;
            var off = new Vector3(Mathf.Sin(t * 1.7f), Mathf.Sin(t * 2.3f + 1f), Mathf.Sin(t * 1.9f + 2f)) * (_shake * 0.28f);
            Cam.transform.position = _camPos + off;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, (Hud.Tall ? 66f : 56f) + (Hero.Sprinting ? 5f : 0f), U.Ease(dt, 5f));
            Aim(_look + off * 0.5f);
        }

        // -------------------------------------------------------------- quality
        public bool HighQuality { get { return G.Quality >= 0 ? G.Quality == 1 : _fpsBad == 0; } }

        public void ApplyQuality()
        {
            bool hi = HighQuality;
            _width = Screen.width;
            _height = Screen.height;
            // phones have more pixels than they can fill: draw the 3D view at about 800 lines
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipe)
            {
                pipe.renderScale = Mathf.Clamp((hi ? 800f : 540f) / Mathf.Max(1, Mathf.Min(_width, _height)), 0.4f, 1f);
                pipe.msaaSampleCount = hi ? 2 : 1;
                pipe.shadowDistance = 42f;
            }
            World.Sun.shadows = hi ? LightShadows.Hard : LightShadows.None;
            if (Hero != null) Hero.ShadowOn = hi;
            _petals.Count = hi ? 46 : 24;
        }

        void AutoQuality(float dt)
        {
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.05f);
            if (G.Quality >= 0 || _fpsBad >= 1) return;
            _fpsT += dt;
            if (_fpsT <= 5f) return;
            _fpsT = 2f;
            if (_fps >= 27f) return;
            _fpsBad++;
            ApplyQuality();
        }

        /// the file picker on Android answers here
        public void OnVrmPicked(string result) { VrmFile.Picked(result); }

        void OnApplicationPause(bool away) { if (away) G.Save(); }
        void OnApplicationFocus(bool here) { if (!here) G.Save(); }
        void OnApplicationQuit() { G.Save(); }
    }

    /// blossom petals drifting around the hero
    public sealed class Petals : MonoBehaviour
    {
        const int Most = 46;
        struct One { public Vector3 P, V, Axis; public float Age, Turn, Spin, Size; }
        readonly One[] _all = new One[Most];
        readonly Vector3[] _v = new Vector3[Most * 4];
        Mesh _mesh;
        public Vector3 Middle;
        public int Count = Most;
        bool _started;

        public static Petals Make(Transform parent)
        {
            var mat = Mats.Make("FxBlend");
            mat.SetTexture("_MainTex", Mats.Tex("petal"));
            mat.SetColor("_Color", U.Hex("ffc4d8"));
            var mesh = new Mesh { name = "Petals" };
            mesh.MarkDynamic();
            var p = Fx.Renderer("Petals", mesh, mat, parent).gameObject.AddComponent<Petals>();
            p._mesh = mesh;
            var uv = new Vector2[Most * 4];
            var c = new Color32[Most * 4];
            var ix = new int[Most * 6];
            for (int i = 0; i < Most; i++)
            {
                int a = i * 4, b = i * 6;
                uv[a] = new Vector2(0, 0); uv[a + 1] = new Vector2(0, 1); uv[a + 2] = new Vector2(1, 0); uv[a + 3] = new Vector2(1, 1);
                for (int k = 0; k < 4; k++) c[a + k] = new Color32(255, 255, 255, 255);
                ix[b] = a; ix[b + 1] = a + 1; ix[b + 2] = a + 2; ix[b + 3] = a + 1; ix[b + 4] = a + 3; ix[b + 5] = a + 2;
            }
            mesh.vertices = p._v;
            mesh.uv = uv;
            mesh.colors32 = c;
            mesh.triangles = ix;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            return p;
        }

        void Fresh(ref One o, float age)
        {
            o.Age = age;
            o.V = new Vector3(1f, -0.6f, -0.5f).normalized * Random.Range(0.5f, 1.2f) + Random.insideUnitSphere * 0.3f;
            o.P = Middle + new Vector3(Random.Range(-11f, 11f), Random.Range(-1f, 1f), Random.Range(-11f, 11f)) + o.V * age;
            o.Axis = Random.onUnitSphere;
            o.Turn = Random.value * 360f;
            o.Spin = Random.Range(-160f, 160f);
            o.Size = Random.Range(0.7f, 1.3f) * 0.045f;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!_started)
            {
                _started = true;
                for (int i = 0; i < Most; i++) Fresh(ref _all[i], Random.value * 7f);
            }
            for (int i = 0; i < Most; i++)
            {
                ref var o = ref _all[i];
                o.Age += dt;
                if (o.Age > 7f) Fresh(ref o, 0f);
                o.V += new Vector3(0.15f, -0.22f, -0.05f) * dt;
                o.P += o.V * dt;
                o.Turn += o.Spin * dt;
                var q = Quaternion.AngleAxis(o.Turn, o.Axis);
                float s = i < Count ? o.Size : 0f;
                Vector3 x = q * new Vector3(s, 0, 0), y = q * new Vector3(0, s, 0);
                int a = i * 4;
                _v[a] = o.P - x - y; _v[a + 1] = o.P - x + y; _v[a + 2] = o.P + x - y; _v[a + 3] = o.P + x + y;
            }
            _mesh.vertices = _v;
            _mesh.bounds = new Bounds(Middle, Vector3.one * 60f);
        }
    }
}
