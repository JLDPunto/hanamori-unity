using System;

namespace Hanamori
{
    /// The random numbers Godot uses (PCG32), so the valley grows exactly the same trees as the first version.
    public sealed class Rng
    {
        const ulong Inc = 1442695040888963407UL;
        ulong _state, _inc;

        public Rng(ulong seed)
        {
            _inc = (Inc << 1) | 1UL;
            _state = 0;
            Next();
            _state += seed;
            Next();
        }

        public uint Next()
        {
            ulong old = _state;
            unchecked { _state = old * 6364136223846793005UL + (_inc | 1UL); }
            uint x = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (x >> rot) | (x << ((-rot) & 31));
        }

        static int LeadingZeros(uint v)
        {
            int n = 0;
            while ((v & 0x80000000u) == 0) { v <<= 1; n++; }
            return n;
        }

        /// 0 to 1
        public float F()
        {
            uint e = Next();
            if (e == 0) return 0f;
            float s = (float)(Next() | 0x80000001u);
            return (float)((double)s * Math.Pow(2.0, -32 - LeadingZeros(e)));
        }

        public float Range(float a, float b) { return F() * (b - a) + a; }

        /// bell curve around 0
        public float N()
        {
            float t = F();
            if (t < 0.00001f) t += 0.00001f;
            float c = (float)Math.Cos((float)(Math.PI * 2.0) * F());
            return (float)(c * Math.Sqrt(-2.0 * Math.Log(t)));
        }
    }
}
