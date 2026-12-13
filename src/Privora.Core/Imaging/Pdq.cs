// C# port of the PDQ perceptual hash.
// Derived from the reference implementation in https://github.com/facebook/ThreatExchange (pdq/cpp),
// Copyright (c) Meta Platforms, Inc. and affiliates. Licensed under the BSD License; see
// THIRD_PARTY_NOTICES.txt for the full license text. Deviations are documented in docs/adr/0003.
using System;

namespace Privora.Core.Imaging
{
    public struct PdqResult
    {
        public Hash256 Hash;
        public int Quality;
    }

    public static class Pdq
    {
        public const int MatchThreshold = 31;   // reference README: distance <= 31
        public const int MinQuality = 50;       // reference README: discard quality <= 49
        private const int MinHashableDim = 5;
        private const int JaroszPasses = 2;
        private const int Dim = 64;

        private static readonly float[] DctMatrix = BuildDct(); // 16 x 64

        private static float[] BuildDct()
        {
            var m = new float[16 * 64];
            float scale = (float)Math.Sqrt(2.0 / 64.0);
            for (int i = 0; i < 16; i++)
                for (int j = 0; j < 64; j++)
                    m[i * 64 + j] = (float)(scale * Math.Cos((Math.PI / 2.0 / 64.0) * (i + 1) * (2 * j + 1)));
            return m;
        }

        /// <summary>Converts packed BGR(A) pixels (4 bytes/pixel) to float luminance 0..255.</summary>
        public static float[] LumaFromBgr32(byte[] pixels, int width, int height, int stride)
        {
            var luma = new float[width * height];
            for (int y = 0; y < height; y++)
            {
                int row = y * stride;
                for (int x = 0; x < width; x++)
                {
                    int p = row + x * 4;
                    luma[y * width + x] = 0.299f * pixels[p + 2] + 0.587f * pixels[p + 1] + 0.114f * pixels[p];
                }
            }
            return luma;
        }

        public static PdqResult FromLuma(float[] luma, int numRows, int numCols)
        {
            float[] dct;
            return FromLuma(luma, numRows, numCols, out dct);
        }

        /// <summary>
        /// The 8 dihedral variants (rotations by 90° and mirrors) of the hash, derived from the 16x16 DCT exactly as
        /// the reference implementation does (transpose and sign flips of odd frequencies), each with its own median.
        /// Index 0 is the original orientation. Returns null when the DCT is unavailable.
        /// </summary>
        public static Hash256[] Dihedral(float[] dct)
        {
            if (dct == null) return null;
            var result = new Hash256[8];
            var t = new float[256];
            for (int v = 0; v < 8; v++)
            {
                bool transpose = v >= 4, flipX = (v & 1) != 0, flipY = (v & 2) != 0;
                for (int i = 0; i < 16; i++)
                    for (int j = 0; j < 16; j++)
                    {
                        float x = transpose ? dct[j * 16 + i] : dct[i * 16 + j];
                        // basis index u = j + 1: mirroring multiplies frequency u by (-1)^u, i.e. negative for even j
                        if (flipX && (j & 1) == 0) x = -x;
                        if (flipY && (i & 1) == 0) x = -x;
                        t[i * 16 + j] = x;
                    }
                float median = Median(t);
                var h = new Hash256();
                for (int k = 0; k < 256; k++) if (t[k] > median) h.SetBit(k);
                result[v] = h;
            }
            return result;
        }

        public static PdqResult FromLuma(float[] luma, int numRows, int numCols, out float[] dctOut)
        {
            dctOut = null;
            var result = new PdqResult { Hash = new Hash256(), Quality = 0 };
            if (numRows < MinHashableDim || numCols < MinHashableDim) return result;

            float[] buf64;
            if (numRows == Dim && numCols == Dim)
            {
                buf64 = (float[])luma.Clone();
            }
            else
            {
                var buf1 = (float[])luma.Clone();
                var buf2 = new float[luma.Length];
                int winAlongRows = WindowSize(numCols, Dim);
                int winAlongCols = WindowSize(numRows, Dim);
                Jarosz(buf1, buf2, numRows, numCols, winAlongRows, winAlongCols, JaroszPasses);
                buf64 = Decimate(buf1, numRows, numCols);
            }

            result.Quality = Quality(buf64);
            float[] dct = Dct16(buf64);
            dctOut = dct;
            float median = Median(dct);
            var hash = new Hash256();
            for (int k = 0; k < 256; k++)
                if (dct[k] > median) hash.SetBit(k);
            result.Hash = hash;
            return result;
        }

        internal static int WindowSize(int oldDim, int newDim)
        {
            return (oldDim + 2 * newDim - 1) / (2 * newDim);
        }

        private static void Jarosz(float[] buf1, float[] buf2, int rows, int cols, int winAlongRows, int winAlongCols, int reps)
        {
            for (int r = 0; r < reps; r++)
            {
                for (int i = 0; i < rows; i++) Box1D(buf1, buf2, i * cols, cols, 1, winAlongRows);
                for (int j = 0; j < cols; j++) Box1D(buf2, buf1, j, rows, cols, winAlongCols);
            }
        }

        // Port of box1DFloat: running-sum box filter with clipped edges.
        internal static void Box1D(float[] inv, float[] outv, int offset, int length, int stride, int fullWindow)
        {
            int half = (fullWindow + 2) / 2;
            int p1 = half - 1;
            int p2 = fullWindow - half + 1;
            int p3 = length - fullWindow;
            int p4 = half - 1;
            int li = offset, ri = offset, oi = offset;
            float sum = 0f;
            int cur = 0;
            for (int i = 0; i < p1; i++) { sum += inv[ri]; cur++; ri += stride; }
            for (int i = 0; i < p2; i++) { sum += inv[ri]; cur++; outv[oi] = sum / cur; ri += stride; oi += stride; }
            for (int i = 0; i < p3; i++) { sum += inv[ri]; sum -= inv[li]; outv[oi] = sum / cur; li += stride; ri += stride; oi += stride; }
            for (int i = 0; i < p4; i++) { sum -= inv[li]; cur--; outv[oi] = sum / cur; li += stride; oi += stride; }
        }

        private static float[] Decimate(float[] inBuf, int inRows, int inCols)
        {
            var o = new float[Dim * Dim];
            for (int i = 0; i < Dim; i++)
            {
                int ini = (int)(((i + 0.5) * inRows) / Dim);
                for (int j = 0; j < Dim; j++)
                {
                    int inj = (int)(((j + 0.5) * inCols) / Dim);
                    o[i * Dim + j] = inBuf[ini * inCols + inj];
                }
            }
            return o;
        }

        private static int Quality(float[] b)
        {
            int gradientSum = 0;
            for (int i = 0; i < Dim - 1; i++)
                for (int j = 0; j < Dim; j++)
                {
                    float u = b[i * Dim + j], v = b[(i + 1) * Dim + j];
                    int d = (int)(((u - v) * 100) / 255);
                    gradientSum += Math.Abs(d);
                }
            for (int i = 0; i < Dim; i++)
                for (int j = 0; j < Dim - 1; j++)
                {
                    float u = b[i * Dim + j], v = b[i * Dim + j + 1];
                    int d = (int)(((u - v) * 100) / 255);
                    gradientSum += Math.Abs(d);
                }
            int q = gradientSum / 90;
            return q > 100 ? 100 : q;
        }

        private static float[] Dct16(float[] a)
        {
            var t = new float[16 * 64];
            for (int i = 0; i < 16; i++)
                for (int j = 0; j < 64; j++)
                {
                    float s = 0f;
                    for (int k = 0; k < 64; k++) s += DctMatrix[i * 64 + k] * a[k * 64 + j];
                    t[i * 64 + j] = s;
                }
            var b = new float[256];
            for (int i = 0; i < 16; i++)
                for (int j = 0; j < 16; j++)
                {
                    float s = 0f;
                    for (int k = 0; k < 64; k++) s += t[i * 64 + k] * DctMatrix[j * 64 + k];
                    b[i * 16 + j] = s;
                }
            return b;
        }

        // Torben's median returns the ((n+1)/2)-th smallest value, i.e. the lower median for n = 256.
        private static float Median(float[] v)
        {
            var c = (float[])v.Clone();
            Array.Sort(c);
            return c[(c.Length + 1) / 2 - 1];
        }
    }
}
