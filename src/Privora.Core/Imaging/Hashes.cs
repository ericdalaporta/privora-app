using System;
using System.Text;

namespace Privora.Core.Imaging
{
    /// <summary>256-bit hash stored as 16 little 16-bit words, bit k in word k/16 at position k%16.</summary>
    public sealed class Hash256
    {
        private readonly ushort[] _w = new ushort[16];

        public void SetBit(int k) { _w[k >> 4] |= (ushort)(1 << (k & 15)); }
        public ushort Word(int i) { return _w[i]; }
        public static Hash256 FromWords(ushort[] words)
        {
            var h = new Hash256();
            Array.Copy(words, h._w, 16);
            return h;
        }
        public bool GetBit(int k) { return (_w[k >> 4] & (1 << (k & 15))) != 0; }

        public int Distance(Hash256 other)
        {
            int d = 0;
            for (int i = 0; i < 16; i++) d += Bits.PopCount((uint)(_w[i] ^ other._w[i]));
            return d;
        }

        public int BitCount()
        {
            int d = 0;
            for (int i = 0; i < 16; i++) d += Bits.PopCount(_w[i]);
            return d;
        }

        /// <summary>64 lowercase hex chars, words from 15 down to 0 (see ADR-0003 on unverified order).</summary>
        public string ToHex()
        {
            var sb = new StringBuilder(64);
            for (int i = 15; i >= 0; i--) sb.Append(_w[i].ToString("x4"));
            return sb.ToString();
        }

        public static Hash256 FromHex(string hex)
        {
            if (hex == null || hex.Length != 64) throw new FormatException("PDQ hex must have 64 characters.");
            var h = new Hash256();
            for (int i = 0; i < 16; i++)
                h._w[15 - i] = Convert.ToUInt16(hex.Substring(i * 4, 4), 16);
            return h;
        }
    }

    public static class Bits
    {
        public static int PopCount(uint v)
        {
            v = v - ((v >> 1) & 0x55555555u);
            v = (v & 0x33333333u) + ((v >> 2) & 0x33333333u);
            return (int)((((v + (v >> 4)) & 0x0F0F0F0Fu) * 0x01010101u) >> 24);
        }

        public static int PopCount(ulong v)
        {
            return PopCount((uint)v) + PopCount((uint)(v >> 32));
        }
    }

    /// <summary>Difference hash (64 bits) over a 9x8 area-averaged luminance grid.</summary>
    public static class DHash
    {
        public static ulong FromLuma(float[] luma, int rows, int cols)
        {
            if (rows < 2 || cols < 2) return 0;
            const int W = 9, H = 8;
            var grid = new double[W * H];
            for (int gy = 0; gy < H; gy++)
            {
                int y0 = gy * rows / H, y1 = Math.Max(y0 + 1, (gy + 1) * rows / H);
                for (int gx = 0; gx < W; gx++)
                {
                    int x0 = gx * cols / W, x1 = Math.Max(x0 + 1, (gx + 1) * cols / W);
                    double s = 0; int n = 0;
                    for (int y = y0; y < y1 && y < rows; y++)
                        for (int x = x0; x < x1 && x < cols; x++) { s += luma[y * cols + x]; n++; }
                    grid[gy * W + gx] = n > 0 ? s / n : 0;
                }
            }
            ulong h = 0;
            int bit = 0;
            for (int gy = 0; gy < H; gy++)
                for (int gx = 0; gx < W - 1; gx++, bit++)
                    if (grid[gy * W + gx] > grid[gy * W + gx + 1]) h |= 1UL << bit;
            return h;
        }

        public static int Distance(ulong a, ulong b) { return Bits.PopCount(a ^ b); }
    }
}
