using UnityEngine;

namespace Hanamori
{
    /// The player's character: movement, sword combos, spells, dodging.
    public sealed class Hero : ITarget
    {
        public enum Mode { Free, Land, Attack, Skill, Roll, Hit, Dead }
        const float Run = 5.4f, Sprint = 8.6f;

        public readonly Vroid Body;
        public readonly Transform Root;
        public Vector3 Pos;
        public Vector3 Move;            // where the stick points, in the world
        public float Facing;            // turn around the vertical axis, in radians
        public bool OnFloor = true, Sprinting, ShadowOn;
        public Mode State = Mode.Free;
        public float Safe;              // seconds of being untouchable
        public float SkillCool, DodgeCool;
        public bool Alive { get; private set; } = true;
        public Vector3 Center { get { return Pos + Vector3.up * 0.95f; } }
        public Vector3 Forward { get { return new Vector3(Mathf.Sin(Facing), 0, Mathf.Cos(Facing)); } }

        readonly World _world;
        readonly Timeline _hits = new Timeline();
        readonly MeshRenderer _shadow;
        Vector3 _lunge, _knock;
        float _t, _vy, _step;
        int _combo;
        bool _queued;

        static Game Game { get { return Game.Me; } }

        public static Color ElementColor(string el)
        {
            return el == "frost" ? U.Hex("8fe4ff") : el == "fire" ? U.Hex("ff8a4d") : el == "storm" ? U.Hex("ffe27a") : U.Hex("ff9ecf");
        }

        public Hero(Vroid body, World world)
        {
            _world = world;
            Root = new GameObject("Hero").transform;
            Body = body;
            body.transform.SetParent(Root, false);
            body.transform.localPosition = Vector3.zero;
            _shadow = BlobShadow(0.42f, Root);
            Refresh();
            G.Changed += Refresh;
        }

        public void Remove()
        {
            G.Changed -= Refresh;
            Object.Destroy(Root.gameObject);
        }

        /// a soft dark spot on the ground, for when real shadows are off
        public static MeshRenderer BlobShadow(float r, Transform parent)
        {
            if (_blob == null)
            {
                _blob = Mats.Make("FxBlend");
                _blob.SetTexture("_MainTex", Mats.Tex("glow"));
                _blob.SetColor("_Color", new Color(0.12f, 0.14f, 0.32f, 0.75f));
                _blob.renderQueue = 2900; // under everything else that is see-through
                _blobMesh = Fx.FlatQuad();
            }
            var s = Fx.Renderer("Shadow", _blobMesh, _blob, parent);
            s.transform.localPosition = Vector3.up * 0.05f;
            s.transform.localScale = Vector3.one * (r * 2.6f);
            return s;
        }
        static Material _blob;
        static Mesh _blobMesh;

        /// puts on what the bag says
        void Refresh()
        {
            Body.Hold(Gear.Weapon(Data.Item(G.Worn[G.Using]).Model));
            foreach (var s in Data.Slots)
            {
                if (s == "sword" || s == "wand") continue;
                string it = G.Worn[s];
                Body.Wear(s, it != "" ? Data.Item(it).Model : "");
            }
        }

        public void Face(Vector3 p) { Facing = Mathf.Atan2(p.x - Pos.x, p.z - Pos.z); }
        void FaceMove() { if (Move.magnitude > 0.2f) Facing = Mathf.Atan2(Move.x, Move.z); }

        /// stand up straight for the menu, whatever was going on
        public void Rest()
        {
            if (!Alive || !OnFloor || State == Mode.Free || State == Mode.Skill) return;
            Set(Mode.Free, 0f);
            Body.Play(G.Using == "sword" ? "sword_idle" : "idle", 0.15f);
        }

        void Set(Mode s, float t)
        {
            State = s;
            _t = t;
            _hits.Clear();
            _lunge = Vector3.zero;
        }

        public void Busy(float t) { Set(Mode.Land, t); }

        // -------------------------------------------------------------- actions
        public void PressAttack()
        {
            if (!Alive) return;
            if (State == Mode.Free || State == Mode.Land) Attack();
            else if (State == Mode.Attack && _t < 0.34f) _queued = true;
            else if ((State == Mode.Roll || State == Mode.Skill || State == Mode.Hit) && _t < 0.2f) _queued = true;
        }

        public void PressSkill()
        {
            if (!Alive || (State != Mode.Free && State != Mode.Attack) || SkillCool > 0f) return;
            if (G.Mp < 22f) { G.Say("Not enough energy yet. Attacks refill it."); return; }
            G.Mp -= 22f;
            SkillCool = 6f;
            _combo = 0;
            if (G.Using == "sword") SwordSkill(); else WandSkill();
        }

        public void PressDodge()
        {
            if (!Alive || DodgeCool > 0f || State == Mode.Roll || State == Mode.Skill || !OnFloor) return;
            Set(Mode.Roll, 0.52f);
            _queued = false;
            Safe = 0.42f;
            DodgeCool = 0.75f;
            if (Move.magnitude > 0.15f) Facing = Mathf.Atan2(Move.x, Move.z);
            _lunge = Forward * 8.6f;
            Body.Play("roll", 0.05f, 2.35f, true);
            Sfx.Play("dodge");
        }

        public void PressJump()
        {
            if (!Alive || !OnFloor || (State != Mode.Free && State != Mode.Land)) return;
            _vy = 7.4f;
            OnFloor = false;
            Body.Play("jump_start", 0.05f, 2.4f, true);
            Body.Skip(0.55f);
            Sfx.Play("jump");
        }

        public void PressSwap()
        {
            if (!Alive || State == Mode.Roll || State == Mode.Skill) return;
            G.Using = G.Using == "sword" ? "wand" : "sword";
            _combo = 0;
            Fx.Me.Pop(Body.BonePos("RightHand"), U.Hex("ffe9a8"), 0.7f);
            Sfx.Play("swap");
            G.Refresh();
        }

        public void PressPotion()
        {
            if (!Alive || !G.Drink()) return;
            Fx.Me.Pillar(Vector3.zero, U.Hex("8df0a8"), 0.55f, 1.8f, 0.8f, Root);
            Sfx.Play("heal");
        }

        Foe Target(float range, float cone = -0.2f)
        {
            Foe best = null;
            float bs = 1e9f;
            var fw = Move.magnitude > 0.2f ? Move.normalized : Forward;
            foreach (var f in Game.Foes)
            {
                if (!f.Alive || !f.Awake) continue;
                var d = f.Pos - Pos;
                d.y = 0;
                float l = d.magnitude - f.Radius;
                if (l > range) continue;
                float c = Vector3.Dot(fw, d.normalized);
                if (c < cone && l > 2.2f) continue;
                float s = l * (1.6f - c);
                if (s < bs) { bs = s; best = f; }
            }
            return best;
        }

        void Attack()
        {
            _queued = false;
            if (G.Using == "sword")
            {
                bool big = G.Worn["sword"] == "greatsword";
                var t = Target(5.5f);
                if (t != null) Face(t.Pos); else FaceMove();
                float gap = t != null ? (t.Pos - Pos).magnitude - t.Radius - 1f : 0.5f;
                int i = _combo;
                _combo = (_combo + 1) % 3;
                float sp = big ? 0.86f : 1f, reach = big ? 2.65f : 2.2f, lift = Body.Height * 0.55f;
                var col = big ? U.Hex("ff9a6b") : G.Worn["sword"] == "katana" ? U.Hex("a9b8ff") : U.Hex("bfe6ff");
                if (i == 0)
                {
                    Set(Mode.Attack, 0.40f / sp);
                    Body.Play("slash_a", 0.07f, 1.25f * sp, true);
                    _hits.Add(0.15f / sp, () => Swing(reach, 1f, 0.25f, col, false, lift, false));
                }
                else if (i == 1)
                {
                    Set(Mode.Attack, 0.44f / sp);
                    Body.Play("slash_b", 0.07f, 1.3f * sp, true);
                    _hits.Add(0.17f / sp, () => Swing(reach, 1.1f, -0.2f, col, true, lift, false));
                }
                else
                {
                    Set(Mode.Attack, 0.72f / sp);
                    Body.Play("slash_c", 0.08f, 1.45f * sp, true);
                    _hits.Add(0.30f / sp, () => Swing(reach + 0.3f, 1.7f, 0.9f, col, false, lift, true));
                }
                _lunge = Forward * (Mathf.Clamp(gap, 0f, 2.4f) / 0.2f);
            }
            else
            {
                var t = Target(17f, -0.4f);
                if (t != null) Face(t.Pos); else FaceMove();
                _combo = (_combo + 1) % 3;
                Set(Mode.Attack, 0.40f);
                Body.Play("spell_shoot", 0.06f, 1.3f, true);
                _hits.Add(0.13f, () => Cast(t, 1f, Vector3.zero));
            }
        }

        void Swing(float reach, float mult, float tilt, Color col, bool flip, float lift, bool heavy)
        {
            Sfx.Play(heavy ? "swing_heavy" : "swing", Random.Range(0.92f, 1.1f));
            Fx.Me.Slash(Pos + Vector3.up * lift + Forward * 0.15f, Facing, tilt, reach, col, flip);
            int n = 0;
            foreach (var f in Game.Foes.ToArray())
            {
                if (!f.Alive || !f.Awake) continue;
                var d = f.Pos - Pos;
                if (Mathf.Abs(d.y) > 2.2f) continue;
                d.y = 0;
                if (d.magnitude >= reach + f.Radius || (Vector3.Dot(Forward, d.normalized) <= 0.05f && d.magnitude >= 1f)) continue;
                Game.Strike(f, G.Attack * mult, Pos, heavy ? 5f : 2.4f, col, heavy);
                n++;
            }
            if (n == 0) return;
            G.Mp = Mathf.Min(G.MaxMp, G.Mp + 3f);
            Game.Shake(heavy ? 0.16f : 0.07f);
            Game.HitStop(heavy ? 0.055f : 0.03f);
        }

        Vector3 Tip { get { return Body.BonePos("RightHand") + Forward * 0.35f + Vector3.up * 0.12f; } }

        void Cast(Foe t, float mult, Vector3 dir)
        {
            string el = Data.Item(G.Worn["wand"]).El;
            var p = Tip;
            var d = dir != Vector3.zero ? dir : t != null ? (t.Center - p).normalized : Forward;
            var b = new Bolt { Element = el, Color = ElementColor(el), Damage = G.MagicPower * 0.85f * mult, Target = t };
            b.Launch(p, d * 17f);
            Fx.Me.Pop(p, b.Color, 0.7f);
            Sfx.Play("cast_" + el, Random.Range(0.95f, 1.08f));
            G.Mp = Mathf.Min(G.MaxMp, G.Mp + 1.2f);
        }

        void SwordSkill()
        {
            var t = Target(6f);
            if (t != null) Face(t.Pos);
            Set(Mode.Skill, 1.15f);
            Safe = 1f;
            Body.Express("angry", 1f);
            Body.Play("slash_combo", 0.06f, 2.3f, true);
            _lunge = Forward * 3.4f;
            var col = G.Worn["sword"] == "greatsword" ? U.Hex("ff9a6b") : U.Hex("ffb3d1");
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                _hits.Add(0.12f + k * 0.24f, () =>
                {
                    bool last = k == 3;
                    float r = last ? 4.2f : 3.1f;
                    int arcs = last ? 3 : 2;
                    for (int q = 0; q < arcs; q++)
                        Fx.Me.Slash(Center - Vector3.up * 0.1f, Facing - q * U.Tau / arcs - k, 0.25f * (k % 2 == 1 ? 1 : -1), r, col, k % 2 == 1, 0.34f);
                    if (last)
                    {
                        Fx.Me.Circle(Pos, r, col, 0.45f);
                        Game.Shake(0.3f);
                    }
                    Sfx.Play(last ? "swing_heavy" : "swing", 1f + k * 0.08f);
                    for (int s = 0; s < 6; s++) Fx.Me.PopStar(Pos + new Vector3(Fx.Bell(1.4f), Random.Range(0.3f, 1.6f), Fx.Bell(1.4f)), col);
                    foreach (var f in Game.Foes.ToArray())
                        if (f.Alive && f.Awake && (f.Pos - Pos).magnitude < r + f.Radius) Game.Strike(f, G.Attack * (last ? 1.9f : 0.8f), Pos, last ? 6f : 0.8f, col, last);
                    Game.HitStop(0.05f);
                });
            }
        }

        void WandSkill()
        {
            string el = Data.Item(G.Worn["wand"]).El;
            var col = ElementColor(el);
            var t = Target(18f, -1f);
            if (t != null) Face(t.Pos);
            Set(Mode.Skill, 0.95f);
            Safe = 0.7f;
            Body.Express("joy", 1f);
            Body.Play("spell_enter", 0.08f, 1.3f, true);
            Fx.Me.Circle(Pos, 1.6f, col, 0.6f);
            Fx.Me.Pillar(Vector3.zero, col, 0.6f, 2.2f, 0.8f, Root);
            Sfx.Play("charge");
            float mp = G.MagicPower;
            switch (el)
            {
                case "frost":
                    _hits.Add(0.38f, () =>
                    {
                        Body.Play("spell_shoot", 0.05f, 0.9f, true);
                        Fx.Me.Circle(Pos, 6.5f, col, 0.6f);
                        Game.Shake(0.25f);
                        Sfx.Play("ice");
                        for (int i = 0; i < 14; i++)
                        {
                            float a = U.Tau * i / 14f;
                            var p = Pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(1.8f, 5.8f);
                            p.y = _world.Floor(p + Vector3.up);
                            Game.Crystal(p);
                        }
                        foreach (var f in Game.Foes.ToArray())
                        {
                            if (!f.Alive || !f.Awake || (f.Pos - Pos).magnitude >= 6.8f + f.Radius) continue;
                            f.Chill(4f, true);
                            Game.Strike(f, mp * 1.9f, Pos, 1f, col, true);
                        }
                    });
                    break;
                case "fire":
                    var spot = t != null ? t.Pos : Pos + Forward * 6f;
                    spot.y = _world.Floor(spot + Vector3.up);
                    Fx.Me.Circle(spot, 4.2f, col, 0.75f, true);
                    _hits.Add(0.32f, () =>
                    {
                        Body.Play("spell_shoot", 0.05f, 0.9f, true);
                        Game.Meteor(spot, 0.45f, () =>
                        {
                            foreach (var f in Game.Foes.ToArray())
                                if (f.Alive && f.Awake && (f.Pos - spot).magnitude < 4.4f + f.Radius) Game.Strike(f, mp * 2.7f, spot, 7f, col, true);
                        });
                    });
                    break;
                case "storm":
                    _hits.Add(0.35f, () =>
                    {
                        Body.Play("spell_shoot", 0.05f, 0.9f, true);
                        int n = 0;
                        foreach (var f in Game.Foes.ToArray())
                        {
                            if (!f.Alive || !f.Awake || n >= 6 || (f.Pos - Pos).magnitude >= 13f) continue;
                            n++;
                            Fx.Me.Lightning(f.Pos + new Vector3(Fx.Bell(), 11, Fx.Bell()), f.Pos, col);
                            Fx.Me.Lightning(f.Pos + new Vector3(Fx.Bell(), 11, Fx.Bell()), f.Pos, Color.white);
                            Fx.Me.Burst(f.Pos + Vector3.up * 0.3f, col, 1.3f);
                            Game.Strike(f, mp * 2.4f, f.Pos - Forward, 3f, col, true);
                        }
                        Game.Shake(0.35f);
                        Sfx.Play("thunder");
                    });
                    break;
                default:
                    for (int i = 0; i < 7; i++)
                    {
                        int k = i;
                        _hits.Add(0.3f + k * 0.07f, () =>
                        {
                            if (k == 0) Body.Play("spell_shoot", 0.05f, 0.9f, true);
                            float a = Facing + Mathf.Lerp(-1.1f, 1.1f, k / 6f);
                            Cast(Target(18f, -1f), 0.8f, new Vector3(Mathf.Sin(a), 0.55f, Mathf.Cos(a)).normalized);
                        });
                    }
                    break;
            }
        }

        // -------------------------------------------------------------- damage
        /// false when the hero dodged it
        public bool Take(float damage, Vector3 from, bool heavy = false)
        {
            if (!Alive || Safe > 0f || Game.Paused) return false;
            float d = Mathf.Max(1f, damage * 100f / (100f + G.Defense * 2.6f) * Random.Range(0.9f, 1.1f));
            G.Hp -= d;
            Game.Number(Center + Vector3.up * 0.6f, d, U.Hex("ff6b6b"), false);
            Body.Flash(new Color(1f, 0.45f, 0.45f));
            Body.Express("hurt", 0.5f);
            Sfx.Play("hurt");
            Game.Shake(heavy ? 0.22f : 0.12f);
            Game.Hud.Hurt();
            var k = Pos - from;
            k.y = 0;
            _knock = k.normalized * (heavy ? 7f : 3f);
            if (State != Mode.Skill && (heavy || State == Mode.Free))
            {
                Set(Mode.Hit, heavy ? 0.42f : 0.24f);
                _queued = false;
                Body.Play("hit", 0.05f, 1.1f, true);
            }
            Safe = 0.45f;
            if (G.Hp > 0f) return true;
            G.Hp = 0f;
            Alive = false;
            Set(Mode.Dead, 9f);
            Body.Play("death", 0.1f, 1.2f, true);
            Sfx.Play("fall");
            Game.HeroDown();
            return true;
        }

        public void Revive(Vector3 p)
        {
            Pos = p;
            Alive = true;
            OnFloor = true;
            G.Hp = G.MaxHp;
            G.Mp = G.MaxMp;
            Safe = 2f;
            _vy = 0f;
            _knock = Vector3.zero;
            Set(Mode.Free, 0f);
        }

        // -------------------------------------------------------------- every frame
        public void Tick(float dt)
        {
            SkillCool = Mathf.Max(0f, SkillCool - dt);
            DodgeCool = Mathf.Max(0f, DodgeCool - dt);
            Safe = Mathf.Max(0f, Safe - dt);
            if (Alive)
            {
                G.Mp = Mathf.Min(G.MaxMp, G.Mp + dt * 2.6f);
                if (!Game.InFight) G.Hp = Mathf.Min(G.MaxHp, G.Hp + dt * G.MaxHp * 0.018f);
            }
            _t -= dt;
            _hits.Tick(dt);
            if (State != Mode.Free && State != Mode.Dead && _t <= 0f) NextState();
            var v = Vector3.zero;
            float m = Move.magnitude;
            if (State == Mode.Free && Alive)
            {
                if (m > 0.08f) v = Walk(dt, m); else Stand();
            }
            else if (State == Mode.Roll || State == Mode.Attack || State == Mode.Skill)
            {
                v = _lunge;
                _lunge *= Mathf.Exp(-dt * (State == Mode.Roll ? 3.2f : 11f));
                if (State == Mode.Attack && m > 0.2f && G.Using == "wand") v += Move * 2.2f;
            }
            _knock *= Mathf.Exp(-dt * 8f);
            v += _knock;
            if (_world.Floor(Pos) < World.WaterY - 0.4f) v *= 0.62f; // wading
            Step(v * dt);
            Fall(dt);
            Root.position = Pos;
            float now = Body.transform.localEulerAngles.y * Mathf.Deg2Rad;
            Body.transform.localRotation = Quaternion.Euler(0, U.LerpAngle(now, Facing, U.Ease(dt, 24f)) * Mathf.Rad2Deg, 0);
            Shader.SetGlobalVector("_HeroPos", new Vector4(Pos.x, Pos.y, Pos.z, 1f));
        }

        void NextState()
        {
            var was = State;
            if (_queued && (was == Mode.Attack || was == Mode.Roll || was == Mode.Hit || was == Mode.Skill))
            {
                State = Mode.Free;
                Attack();
                return;
            }
            Set(Mode.Free, 0f);
            Sprinting = was == Mode.Roll && Move.magnitude > 0.3f;
            if (was == Mode.Attack) _combo = 0;
        }

        Vector3 Walk(float dt, float m)
        {
            Facing = U.LerpAngle(Facing, Mathf.Atan2(Move.x, Move.z), U.Ease(dt, 13f));
            float sp = (Sprinting ? Sprint : Run) * Mathf.Clamp(m, 0.3f, 1f);
            if (OnFloor)
            {
                if (Sprinting) Body.Play("sprint", 0.18f, 1.15f);
                else if (m > 0.5f) Body.Play("run", 0.16f, Mathf.Clamp(sp / 4.4f, 0.8f, 1.3f) / Mathf.Clamp(Body.Height / 1.65f, 0.85f, 1.15f));
                else Body.Play("walk", 0.2f, 1.25f);
                _step -= dt * sp;
                if (_step < 0f)
                {
                    _step = 2.1f;
                    Sfx.Play("step", Random.Range(0.85f, 1.15f));
                }
            }
            return Move / m * sp;
        }

        void Stand()
        {
            Sprinting = false;
            if (!OnFloor) return;
            if (Game.InFight) Body.Play(G.Using == "sword" ? "sword_idle" : "spell_idle", 0.25f);
            else Body.Play("idle", 0.3f);
        }

        void Step(Vector3 by)
        {
            var to = _world.Slide(Pos, Pos + by, 0.34f);
            foreach (var f in Game.Foes)
            {
                if (!f.Alive || !f.Awake || State == Mode.Roll || Mathf.Abs(f.Pos.y - to.y) >= 1.5f) continue;
                float dx = to.x - f.Pos.x, dz = to.z - f.Pos.z, d = Mathf.Sqrt(dx * dx + dz * dz), rr = f.Radius + 0.3f;
                if (d >= rr || d <= 0.01f) continue;
                to.x = f.Pos.x + dx / d * rr;
                to.z = f.Pos.z + dz / d * rr;
            }
            Pos.x = to.x;
            Pos.z = to.z;
        }

        void Fall(float dt)
        {
            float fl = Mathf.Max(_world.Floor(Pos), World.WaterY - 0.75f);
            if (OnFloor)
            {
                if (fl < Pos.y - 0.7f)
                {
                    OnFloor = false;
                    _vy = 0f;
                    if (State == Mode.Free) Body.Play("jump_loop", 0.2f);
                }
                else Pos.y = Mathf.Lerp(Pos.y, fl, U.Ease(dt, 22f));
            }
            else
            {
                _vy -= 21f * dt;
                Pos.y += _vy * dt;
                if (State == Mode.Free && _vy < 1f) Body.Play("jump_loop", 0.25f);
                if (Pos.y <= fl && _vy < 0f)
                {
                    Pos.y = fl;
                    OnFloor = true;
                    _vy = 0f;
                    if (State == Mode.Free && Move.magnitude < 0.2f)
                    {
                        Set(Mode.Land, 0.22f);
                        Body.Play("jump_land", 0.06f, 2.2f, true);
                    }
                    Sfx.Play("land");
                }
            }
            _shadow.enabled = !ShadowOn;
            _shadow.transform.position = new Vector3(Pos.x, fl + 0.05f, Pos.z);
        }
    }
}
