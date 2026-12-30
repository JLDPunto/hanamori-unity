using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Hanamori
{
    /// An enemy: a bouncing slime, or a Kage (shadow copy of a VRoid character).
    public sealed class Foe : ITarget
    {
        public enum Mode { Idle, Hop, Windup, Leap, Strike, Recover, Stagger, Return, Dead }

        public readonly FoeKind Kind;
        public readonly Transform Root;
        public readonly float Radius;
        public readonly bool Extra;     // called by the captain, does not come back
        public Vector3 Pos, Home;
        public int Level;
        public float Hp, MaxHp, BarT;
        public bool Awake, Frozen, Angry; // awake: close enough to be simulated and drawn
        public Mode State = Mode.Idle;
        public Vroid Body;
        public float Cold;
        public bool Alive { get; private set; } = true;
        public bool Gone { get; private set; }

        readonly World _world;
        readonly Timeline _acts = new Timeline();
        GameObject _blob;
        MeshRenderer _shadow;
        Material _skin;
        Vector3 _vel, _wander, _lunge;
        float _t, _facing, _poise, _respawn, _cool, _y, _vy, _strafe = 1f, _squash, _flash;
        int _phase;
        static Mesh _slime, _face;

        static Game Game { get { return Game.Me; } }
        static readonly Color Shade = new Color(0.62f, 0.52f, 0.88f);

        public Foe(FoeKind kind, int level, Vector3 home, World world, Transform parent, bool extra = false)
        {
            Kind = kind;
            Level = level;
            Home = home;
            Extra = extra;
            _world = world;
            Radius = kind.Slime ? 0.55f : 0.4f * kind.Size;
            Root = new GameObject(kind.Name).transform;
            Root.SetParent(parent, false);
            Reset();
        }

        void Reset()
        {
            Alive = true;
            Gone = false;
            MaxHp = Kind.Hp * (1f + 0.30f * (Level - 1));
            Hp = MaxHp;
            Pos = Home;
            Root.position = Pos;
            State = Mode.Idle;
            _t = Random.value * 2f;
            Angry = false;
            Frozen = false;
            Cold = 0f;
            _phase = 0;
            _y = 0f; _vy = 0f; _vel = Vector3.zero;
            _facing = Random.value * U.Tau;
        }

        public float Power { get { return Kind.Atk * (1f + 0.17f * (Level - 1)); } }
        public Vector3 Center { get { return Pos + Vector3.up * (Kind.Slime ? 0.45f : 0.95f * Kind.Size); } }
        public float HeadY { get { return Kind.Slime ? 1.25f : (Body != null ? Body.Height : 1.7f) * Kind.Size + 0.3f; } }
        Vector3 Forward { get { return new Vector3(Mathf.Sin(_facing), 0, Mathf.Cos(_facing)); } }
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        public void Show(bool yes) { if (Root.gameObject.activeSelf != yes) Root.gameObject.SetActive(yes); }
        public void Remove() { Sleep(); Object.Destroy(Root.gameObject); }

        // -------------------------------------------------------------- visuals
        public void Wake()
        {
            if (Awake) return;
            Awake = true;
            Root.position = Pos;
            Show(true);
            _shadow = Hero.BlobShadow(Radius * 1.1f, Root);
            if (Kind.Slime) { MakeSlime(); return; }
            Body = Vroid.Create(Kind.Model, false);
            Body.transform.SetParent(Root, false);
            Body.transform.localPosition = Vector3.zero;
            Body.transform.localScale = Vector3.one * Kind.Size;
            Body.transform.localRotation = Quaternion.Euler(0, _facing * Mathf.Rad2Deg, 0);
            Body.Param("_Tint", Shade);
            Body.Param("_Aura", Kind.Boss ? new Color(1f, 0.18f, 0.35f, 0.95f) : new Color(0.62f, 0.22f, 1f, 0.75f));
            Body.Hold(Gear.Weapon(Data.Item(Kind.Weapon).Model));
            if (Kind.Boss) foreach (var s in new[] { "head", "body", "hands", "feet" }) Body.Wear(s, "dragon");
            else if (Kind.Heavy) Body.Wear("body", "dragon");
        }

        public void Sleep()
        {
            if (!Awake) return;
            Awake = false;
            if (Body != null) Object.Destroy(Body.gameObject);
            Body = null;
            if (_blob != null) { Object.Destroy(_blob); Object.Destroy(_skin); }
            _blob = null;
            if (_shadow != null) Object.Destroy(_shadow.gameObject);
            _shadow = null;
            _acts.Clear();
        }

        static Xf T(float x, float y, float z, float turn, float sx, float sy, float sz) { return Xf.T(new Vector3(x, y, z), new Vector3(0, turn, 0), new Vector3(sx, sy, sz)); }

        static void MakeSlimeMesh()
        {
            var k = new Mk();
            var prof = new Vector2[14];
            var cols = new Color[14];
            prof[0] = new Vector2(0.45f, -0.02f);
            for (int i = 0; i < 13; i++)
            {
                float a = i / 12f * Mathf.PI * 0.5f;
                prof[i + 1] = new Vector2(Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.72f) * 0.62f, Mathf.Sin(a) * 0.82f);
            }
            prof[13] = new Vector2(0, 0.82f);
            for (int i = 0; i < 14; i++) cols[i] = Color.white;
            k.LatheBlend(Xf.One, prof, 20, cols);
            _slime = k.Done("Slime");
            k = new Mk();
            for (int s = -1; s <= 1; s += 2)
            {
                k.Ball(T(s * 0.19f, 0.40f, -0.525f, -s * 20, 0.75f, 1.15f, 0.35f), 0.085f, 10, 8, U.Hex("2b2440"));
                k.Ball(T(s * 0.19f - 0.02f, 0.445f, -0.558f, 0, 1, 1, 0.4f), 0.028f, 8, 5, U.Glow(Color.white));
                k.Ball(T(s * 0.31f, 0.30f, -0.475f, -s * 32, 1.3f, 0.7f, 0.3f), 0.05f, 8, 5, U.Glow(U.Hex("ff8fa8"), 0.6f));
            }
            k.Ball(T(0, 0.33f, -0.575f, 0, 1f, 0.55f, 0.3f), 0.045f, 8, 5, U.Hex("4a2440"));
            _face = k.Done("Slime face");
        }

        void MakeSlime()
        {
            if (_slime == null) MakeSlimeMesh();
            _skin = Mats.Make("Slime");
            _skin.SetColor("_Color", Kind.Color);
            _skin.SetFloat("_Seed", Random.value * 9f);
            var r = Fx.Renderer("Slime", _slime, _skin, Root);
            r.shadowCastingMode = ShadowCastingMode.On;
            _blob = r.gameObject;
            _blob.transform.localScale = Vector3.one * (1f + 0.05f * Level);
            Fx.Renderer("Face", _face, Mats.Prop, _blob.transform);
        }

        // -------------------------------------------------------------- being hit
        public void Chill(float t, bool freeze = false)
        {
            Cold = Mathf.Max(Cold, t);
            if (freeze && !Kind.Boss) Frozen = true;
            if (Body != null) Body.Param("_Tint", new Color(0.6f, 0.85f, 1.15f));
        }

        public void Hurt(float damage, Vector3 from, float push, bool heavy)
        {
            if (!Alive) return;
            Hp -= damage;
            BarT = 5f;
            Angry = true;
            _poise += damage / MaxHp + (heavy ? 0.35f : 0.12f);
            _vel += Flat(Pos - from).normalized * (push * (Kind.Boss ? 0.15f : 1f));
            if (Body != null)
            {
                Body.Flash();
                Body.Express("hurt", 0.35f);
            }
            _flash = 0.8f;
            _squash = 0.7f;
            float hard = Kind.Boss ? 2.2f : 0.45f, harder = Kind.Boss ? 3f : 0.9f;
            if (Hp <= 0f) Die();
            else if ((_poise > hard && State != Mode.Windup) || _poise > harder)
            {
                _poise = 0f;
                Go(Mode.Stagger, Kind.Boss ? 0.9f : 0.5f);
                _acts.Clear();
                if (Body != null) Body.Play(Random.value < 0.5f ? "hit" : "hit_head", 0.05f, 0.9f, true);
            }
        }

        void Die()
        {
            Alive = false;
            State = Mode.Dead;
            _acts.Clear();
            Frozen = false;
            _respawn = Kind.Boss ? 240f : 75f;
            if (Body != null)
            {
                var b = Body;
                b.Pace = 1f;
                b.Play("death", 0.08f, 1.7f, true);
                Tween.Run(b, 0.7f, u => b.Param("_Dissolve", u), Leave, 0.75f);
            }
            else if (_blob != null)
            {
                var t = _blob.transform;
                var s = t.localScale;
                Tween.Run(_blob, 0.22f, u => t.localScale = Vector3.Lerp(s, new Vector3(1.5f, 0.05f, 1.5f), u), Leave);
            }
            else Leave();
            Game.FoeDown(this);
        }

        void Leave()
        {
            Gone = true;
            Sleep();
            Show(false);
        }

        // -------------------------------------------------------------- thinking
        void Go(Mode s, float t) { State = s; _t = t; }

        public void Tick(float dt)
        {
            if (!Alive)
            {
                if (Extra) return;
                _respawn -= dt;
                if (_respawn > 0f || !Gone || (Game.Hero.Pos - Home).magnitude <= 22f) return;
                Level += Kind.Boss ? 3 : Level < G.Level - 1 ? 1 : 0;
                Reset();
                return;
            }
            var hero = Game.Hero;
            var to = Flat(hero.Pos - Pos);
            float dist = to.magnitude;
            if (Cold > 0f)
            {
                Cold -= dt;
                if (Cold <= 0f)
                {
                    Frozen = false;
                    if (Body != null) Body.Param("_Tint", Shade);
                }
            }
            float slow = Frozen ? 0f : Cold > 0f ? 0.5f : 1f;
            if (Body != null) Body.Pace = Frozen ? 0f : 1f;
            BarT -= dt;
            _poise = Mathf.Max(0f, _poise - dt * 0.25f);
            _cool -= dt;
            _flash = Mathf.Max(0f, _flash - dt * 4f);
            if (!Frozen) Think(dt, to, dist, slow);
            else Physics(dt, Vector3.zero);
            if (_skin == null) return;
            _skin.SetFloat("_Chill", Cold > 0f ? 1f : 0f);
            _skin.SetFloat("_Flash", _flash);
            _skin.SetFloat("_Squash", _squash);
        }

        void Think(float dt, Vector3 to, float dist, float slow)
        {
            var hero = Game.Hero;
            _t -= dt * (Cold > 0f ? 0.6f : 1f);
            _acts.Tick(dt);
            if (!Alive || !Awake) return;
            float leash = Kind.Boss ? 24f : 30f, sight = Kind.Slime ? 9f : 13f;
            if (Angry && ((Pos - Home).magnitude > leash || !hero.Alive))
            {
                Angry = false;
                Go(Mode.Return, 6f);
            }
            else if (!Angry && hero.Alive && dist < sight && State != Mode.Return)
            {
                Angry = true;
                if (Body != null) Body.Express("angry", 3f);
                Game.Alert(this);
            }
            var want = Kind.Slime ? ThinkSlime(dt, to, dist) : ThinkKage(dt, to, dist);
            Physics(dt, want * slow);
        }

        void Turn(Vector3 to, float dt, float speed = 8f)
        {
            if (to.magnitude > 0.05f) _facing = U.LerpAngle(_facing, Mathf.Atan2(to.x, to.z), U.Ease(dt, speed));
        }

        /// hop, hop, leap
        Vector3 ThinkSlime(float dt, Vector3 to, float dist)
        {
            _squash = Mathf.MoveTowards(_squash, State == Mode.Windup ? 0.9f : 0f, dt * 4f);
            switch (State)
            {
                case Mode.Stagger:
                    if (_t <= 0f) Go(Mode.Idle, 0.3f);
                    return Vector3.zero;
                case Mode.Windup:
                    Turn(to, dt, 6f);
                    if (_t > 0f) return Vector3.zero;
                    Go(Mode.Leap, 0.55f);
                    _vy = 5.2f;
                    _y = 0.02f;
                    _lunge = to.normalized * Mathf.Clamp(dist / 0.5f, 2f, 9f);
                    Sfx.PlayAt("slime", Pos, 0.8f);
                    return Vector3.zero;
                case Mode.Leap:
                    if (_y > 0f || _t >= 0.4f) return _lunge;
                    Go(Mode.Idle, 0.7f);
                    _cool = Random.Range(1f, 2f);
                    _squash = 1f;
                    if (dist < 1.35f) Game.Hero.Take(Power, Pos);
                    return Vector3.zero;
            }
            if (Angry && dist < 3.6f && _cool <= 0f)
            {
                Go(Mode.Windup, 0.55f);
                return Vector3.zero;
            }
            if (_y <= 0f)
            {
                if (_t > 0f)
                {
                    Turn(Angry ? to : _wander, dt, 5f);
                    return Vector3.zero;
                }
                if (State == Mode.Hop)
                {
                    Go(Mode.Idle, Angry ? 0.28f : Random.Range(0.6f, 2.2f));
                    _squash = 0.7f;
                    return Vector3.zero;
                }
                var goal = Angry ? to : Flat(Home - Pos + new Vector3(Fx.Bell(4f), 0, Fx.Bell(4f)));
                _wander = goal.normalized * (Angry ? Kind.Speed * 1.9f : 1.8f);
                if (Angry && dist < 1.6f) _wander = Vector3.zero;
                Go(Mode.Hop, 0.1f);
                _vy = 3.4f;
                _y = 0.02f;
                if (dist < 14f) Sfx.PlayAt("slime", Pos, Random.Range(1.1f, 1.4f));
            }
            Turn(_wander, dt, 10f);
            return _wander;
        }

        Vector3 ThinkKage(float dt, Vector3 to, float dist)
        {
            switch (State)
            {
                case Mode.Stagger:
                case Mode.Recover:
                    if (_t <= 0f) Go(Mode.Idle, 0f);
                    return Vector3.zero;
                case Mode.Windup:
                    Turn(to, dt, _t > 0.25f ? 5f : 0.8f);
                    if (_t <= 0f) Go(Mode.Strike, 0.6f);
                    return Vector3.zero;
                case Mode.Strike:
                    if (_t <= 0f) Go(Mode.Recover, 0.45f);
                    _lunge *= Mathf.Exp(-dt * 6f);
                    return _lunge;
                case Mode.Return:
                    var h = Flat(Home - Pos);
                    Hp = Mathf.Min(MaxHp, Hp + MaxHp * 0.2f * dt);
                    if (h.magnitude < 1f || _t <= 0f)
                    {
                        Go(Mode.Idle, 1f);
                        return Vector3.zero;
                    }
                    Turn(h, dt);
                    Body.Play("run", 0.2f);
                    return h.normalized * Kind.Speed;
            }
            return Angry ? Fight(dt, to, dist) : Stroll(dt);
        }

        Vector3 Stroll(float dt)
        {
            if (_t <= 0f)
            {
                _t = Random.Range(2f, 5f);
                _wander = Random.value < 0.6f && !Kind.Boss ? Flat(Home + new Vector3(Fx.Bell(2.5f), 0, Fx.Bell(2.5f)) - Pos) : Vector3.zero;
            }
            if (_wander.magnitude > 0.5f && _t > 0.6f)
            {
                Turn(_wander, dt, 4f);
                Body.Play("walk", 0.25f);
                return _wander.normalized * 1.3f;
            }
            Body.Play(Kind.Boss || Kind.Id == "brute" ? "fold_arms" : "idle", 0.3f);
            return Vector3.zero;
        }

        Vector3 Fight(float dt, Vector3 to, float dist)
        {
            Turn(to, dt);
            float reach = (Kind.Heavy ? 2.6f : 2f) * (Kind.Boss ? 1.2f : 1f);
            if (_cool <= 0f && Game.MayAttack())
            {
                if (Kind.Boss)
                {
                    float r = Random.value;
                    if (Hp < MaxHp * 0.5f && _phase == 0)
                    {
                        _phase = 1;
                        CallShadows();
                        return Vector3.zero;
                    }
                    if (dist > 5f || r < 0.3f) { Slam(to, dist); return Vector3.zero; }
                    if (r < 0.55f) { Wave(); return Vector3.zero; }
                }
                if (Kind.Ranged && dist < 13f) { Shoot(); return Vector3.zero; }
                if (!Kind.Ranged && dist < reach + 0.5f) { Cut(reach); return Vector3.zero; }
            }
            var toward = to.normalized;
            var side = new Vector3(to.z, 0, -to.x).normalized * _strafe;
            if (Random.value < dt * 0.4f) _strafe = -_strafe;
            Vector3 goal;
            if (Kind.Ranged) goal = dist < 5f ? -toward * Kind.Speed : dist > 11f ? toward * Kind.Speed : side * 1.5f;
            else if (dist > reach + 0.2f && (_cool < 0.8f || dist > 5f)) goal = toward * (Kind.Speed * (dist > 6f ? 1.25f : 1f));
            else if (dist < reach * 0.7f) goal = -toward * 1.6f + side;
            else goal = side * 1.7f;
            foreach (var o in Game.Foes)
            {
                if (o == this || !o.Alive || !o.Awake) continue;
                var s = Flat(Pos - o.Pos);
                float l = s.magnitude;
                if (l < 1.6f && l > 0.01f) goal += s / l * ((1.6f - l) * 2.5f);
            }
            float sp = goal.magnitude;
            if (sp > 2.6f) Body.Play("run", 0.18f, sp / 4.4f);
            else if (sp > 0.3f) Body.Play("walk", 0.2f, 1.2f);
            else Body.Play("sword_idle", 0.2f);
            return goal;
        }

        void Cut(float reach)
        {
            bool heavy = Kind.Heavy;
            float wind = heavy ? 0.62f : 0.46f;
            Go(Mode.Windup, wind);
            _cool = Kind.Boss ? Random.Range(0.8f, 1.5f) : Random.Range(1.6f, 2.8f);
            _lunge = Vector3.zero;
            Body.Play("sword_idle", 0.08f, 0.6f, true);
            Fx.Me.Pop(Body.BonePos("RightHand"), U.Hex("ff5a5a"));
            Sfx.PlayAt("warn", Pos);
            int n = heavy ? 3 : Random.Range(0, 3);
            string clip = n == 0 ? "slash_a" : n == 1 ? "slash_b" : n == 2 ? "slash_c" : "sword_heavy";
            float lead = n == 0 ? 0.16f : n == 1 ? 0.18f : n == 2 ? 0.34f : 0.42f;
            _acts.Clear();
            _acts.Add(Mathf.Max(0.02f, wind - lead * 0.4f), () => Body.Play(clip, 0.08f, 1.25f, true));
            _acts.Add(wind + lead * 0.5f, () =>
            {
                _lunge = Forward * 3.5f;
                Fx.Me.Slash(Center, _facing, Random.Range(-0.4f, 0.4f), reach, heavy ? U.Hex("ff6a5c") : U.Hex("c07bff"), Random.value < 0.5f);
                Sfx.PlayAt(heavy ? "swing_heavy" : "swing", Pos);
                var t = Flat(Game.Hero.Pos - Pos);
                if (t.magnitude < reach + 0.35f && Vector3.Dot(Forward, t.normalized) > 0.15f) Game.Hero.Take(Power * (heavy ? 1.25f : 1f), Pos, heavy);
            });
        }

        static Vector3 Spread(Vector3 v, float a) { return Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up) * v; }

        void Shoot()
        {
            Go(Mode.Windup, 0.6f);
            _cool = Random.Range(2.2f, 3.6f);
            Body.Play("spell_enter", 0.1f, 1f, true);
            Fx.Me.Circle(Pos, 0.9f, Kind.Bolt, 0.6f);
            Sfx.PlayAt("warn", Pos);
            _acts.Clear();
            _acts.Add(0.6f, () =>
            {
                Body.Play("spell_shoot", 0.05f, 1.1f, true);
                int n = Level < 6 ? 1 : 3;
                var from = Body.BonePos("RightHand") + Forward * 0.4f;
                for (int i = 0; i < n; i++)
                {
                    var b = new Bolt { FromHero = false, Color = Kind.Bolt, Damage = Power, Target = Game.Hero, Homing = 0.9f, Life = 3f };
                    b.Launch(from, Spread((Game.Hero.Center - from).normalized, (i - (n - 1) / 2f) * 0.35f) * 9.5f);
                }
                Sfx.PlayAt("cast_arcane", Pos, 0.8f);
            });
        }

        void Slam(Vector3 to, float dist)
        {
            var spot = Game.Hero.Pos;
            var toward = to.normalized;
            Go(Mode.Windup, 1f);
            _cool = Random.Range(1.2f, 2.2f);
            Body.Play("ninja_start", 0.1f, 0.9f, true);
            Fx.Me.Circle(spot, 3.6f, U.Hex("ff3b3b"), 1f, true);
            Sfx.PlayAt("warn", Pos, 0.7f);
            _acts.Clear();
            _acts.Add(0.45f, () =>
            {
                _vy = 8f;
                _y = 0.02f;
                _vel = toward * (Mathf.Clamp(dist, 0f, 14f) * 2.4f);
            });
            _acts.Add(0.72f, () => Body.Play("sword_heavy", 0.05f, 1.6f, true));
            _acts.Add(1f, () =>
            {
                Pos.x = spot.x - toward.x * 1.2f;
                Pos.z = spot.z - toward.z * 1.2f;
                _y = 0f;
                _vy = 0f;
                _vel = Vector3.zero;
                Fx.Me.Circle(spot, 4.2f, U.Hex("ff8a5c"), 0.5f);
                Fx.Me.Burst(spot + Vector3.up * 0.4f, U.Hex("ff6a4d"), 2.2f);
                Game.Shake(0.5f);
                Sfx.PlayAt("boom", spot);
                if ((Game.Hero.Pos - spot).magnitude < 3.7f && Game.Hero.OnFloor) Game.Hero.Take(Power * 1.5f, spot, true);
            });
        }

        void Wave()
        {
            Go(Mode.Windup, 0.8f);
            _cool = Random.Range(1.4f, 2.4f);
            Body.Play("sword_idle", 0.1f, 0.5f, true);
            Fx.Me.Pop(Center, U.Hex("ff5a5a"), 1.6f);
            Sfx.PlayAt("warn", Pos, 0.8f);
            _acts.Clear();
            _acts.Add(0.7f, () => Body.Play("slash_c", 0.05f, 1.3f, true));
            _acts.Add(0.85f, () =>
            {
                Fx.Me.Slash(Center, _facing, 0f, 3.2f, U.Hex("ff5a7a"));
                Sfx.PlayAt("swing_heavy", Pos, 0.8f);
                int n = _phase == 0 ? 3 : 5;
                for (int i = 0; i < n; i++)
                {
                    var b = new Bolt { FromHero = false, Color = U.Hex("ff5a7a"), Damage = Power * 0.8f, Homing = 0f, Life = 2f };
                    b.Launch(Center + Forward * 0.8f, Spread(Forward, (i - (n - 1) / 2f) * 0.32f) * 12f);
                }
            });
        }

        void CallShadows()
        {
            Go(Mode.Windup, 1.2f);
            _cool = 1.5f;
            Body.Play("spell_enter", 0.1f, 0.6f, true);
            Body.Express("angry", 4f);
            Fx.Me.Pillar(Pos, U.Hex("ff4d6a"), 1.2f, 5f, 1.4f);
            Fx.Me.Circle(Pos, 6f, U.Hex("ff4d6a"), 0.8f);
            Game.Shake(0.4f);
            Sfx.PlayAt("boom", Pos, 0.7f);
            G.Say("The Captain calls for shadows");
            _acts.Clear();
            _acts.Add(0.9f, () =>
            {
                for (int i = 0; i < 2; i++)
                {
                    float a = Random.value * U.Tau;
                    Game.SpawnExtra(i == 0 ? "ronin" : "dancer", Math.Max(1, Level - 2), Pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4f);
                }
            });
        }

        // -------------------------------------------------------------- moving
        void Physics(float dt, Vector3 want)
        {
            _vel *= Mathf.Exp(-dt * 6.5f);
            var p = _world.Slide(Pos, Pos + (want + _vel) * dt, Radius * 0.8f);
            if (Kind.Slime || _world.Ground(p) >= World.WaterY - 0.5f) { Pos.x = p.x; Pos.z = p.z; }
            if (_y > 0f || _vy > 0f)
            {
                _vy -= 17f * dt;
                _y = Mathf.Max(0f, _y + _vy * dt);
                if (_y <= 0f) _vy = 0f;
            }
            float fl = Mathf.Max(_world.Floor(Pos + Vector3.up * 0.3f), World.WaterY - 0.1f);
            Pos.y = Mathf.Lerp(Pos.y, fl, U.Ease(dt, 20f));
            Root.position = Pos;
            if (Body != null)
            {
                var t = Body.transform;
                t.localPosition = Vector3.up * _y;
                t.localRotation = Quaternion.Euler(0, U.LerpAngle(t.localEulerAngles.y * Mathf.Deg2Rad, _facing, U.Ease(dt, 14f)) * Mathf.Rad2Deg, 0);
            }
            if (_blob == null) return;
            _blob.transform.localPosition = Vector3.up * _y;
            _blob.transform.localRotation = Quaternion.Euler(0, _facing * Mathf.Rad2Deg, 0);
        }
    }
}
