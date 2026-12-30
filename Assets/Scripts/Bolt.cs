using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    /// something a spell can fly to
    public interface ITarget { bool Alive { get; } Vector3 Center { get; } }

    /// things that happen a little later, counted in game time
    public sealed class Timeline
    {
        sealed class Entry { public float T; public Action Do; }
        readonly List<Entry> _list = new List<Entry>();

        public void Add(float t, Action what) { _list.Add(new Entry { T = t, Do = what }); }
        public void Clear() { _list.Clear(); }

        public void Tick(float dt)
        {
            if (_list.Count == 0) return;
            foreach (var e in _list.ToArray())
            {
                if (!_list.Contains(e)) continue; // cleared by an earlier one
                e.T -= dt;
                if (e.T > 0f) continue;
                _list.Remove(e);
                e.Do();
            }
        }
    }

    /// A flying spell. Homes in on its target; hits enemies (from the hero) or the hero (from an enemy).
    public sealed class Bolt
    {
        public Vector3 Pos, Vel;
        public ITarget Target;
        public bool FromHero = true, Done;
        public float Damage = 10f, Life = 2.2f, Homing = 5f;
        public string Element = "arcane";
        public Color Color = U.Hex("ff9ecf");
        Fx.Bit _core, _star;
        float _t, _trail;

        public void Launch(Vector3 from, Vector3 vel)
        {
            Pos = from;
            Vel = vel;
            _core = Fx.Me.Keep(Fx.Glow, from, 0.75f, Color);
            _star = Fx.Me.Keep(Fx.Star, from, 0.8f, Color.white);
            Game.Me.Bolts.Add(this);
        }

        public void End()
        {
            Done = true;
            _core.Gone = _star.Gone = true;
        }

        public void Tick(float dt)
        {
            var game = Game.Me;
            _t += dt;
            Life -= dt;
            if (Target != null && Homing > 0f && Target.Alive)
            {
                float speed = Vel.magnitude;
                var want = (Target.Center - Pos).normalized * speed;
                Vel = Vector3.Lerp(Vel, want, Mathf.Min(1f, Homing * dt)).normalized * speed;
            }
            Pos += Vel * dt;
            _core.From = _core.To = _star.From = _star.To = Pos;
            _core.Size0 = _core.Size1 = 0.75f + Mathf.Sin(_t * 30f) * 0.1f;
            _trail -= dt;
            if (_trail < 0f)
            {
                _trail = 0.045f;
                Fx.Me.Trail(Pos, 0.42f, U.Alpha(Color, 0.7f), 0.3f);
            }
            if (FromHero)
            {
                foreach (var f in game.Foes)
                    if (f.Alive && f.Awake && (f.Center - Pos).magnitude < f.Radius + 0.45f) { Hit(f); return; }
            }
            else
            {
                var h = game.Hero;
                if (h.Alive && (h.Center - Pos).magnitude < 0.62f)
                {
                    if (h.Take(Damage, Pos - Vel.normalized)) Fx.Me.Burst(Pos, Color, 0.7f);
                    else Fx.Me.Pop(Pos, Color.white, 0.6f);
                    End();
                    return;
                }
            }
            if (Life >= 0f && Pos.y >= game.World.Ground(Pos)) return;
            if (Element == "fire") { Hit(null); return; }
            Fx.Me.Pop(Pos, Color, 0.8f);
            End();
        }

        void Hit(Foe f)
        {
            var game = Game.Me;
            var all = game.Foes.ToArray();
            End();
            switch (Element)
            {
                case "fire":
                    Fx.Me.Burst(Pos, Color, 1.3f);
                    foreach (var o in all)
                        if (o.Alive && o.Awake && (o.Center - Pos).magnitude < 2.4f + o.Radius) game.Strike(o, o == f ? Damage : Damage * 0.6f, Pos, 2.5f, Color);
                    break;
                case "frost":
                    Fx.Me.Pop(Pos, Color, 1.2f);
                    f.Chill(2.5f);
                    game.Strike(f, Damage, Pos, 1f, Color);
                    break;
                case "storm":
                    Fx.Me.Pop(Pos, Color, 1.3f);
                    game.Strike(f, Damage, Pos, 1.5f, Color);
                    int n = 0;
                    foreach (var o in all)
                    {
                        if (o == f || !o.Alive || !o.Awake || n >= 2 || (o.Center - f.Center).magnitude >= 5f) continue;
                        n++;
                        Fx.Me.Lightning(f.Center, o.Center, Color);
                        game.Strike(o, Damage * 0.55f, f.Center, 1f, Color);
                    }
                    break;
                default:
                    Fx.Me.Pop(Pos, Color, 1.1f);
                    game.Strike(f, Damage, Pos, 1.8f, Color);
                    break;
            }
        }
    }
}
