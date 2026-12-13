using System;
using System.Collections.Generic;

namespace Privora.Core.Imaging
{
    public sealed class VerifyOptions
    {
        public float RatioTest = 0.75f;        // Lowe ratio on L2 distances
        public bool MutualCheck = true;        // keep only mutual nearest neighbours
        public int RansacIterations = 1500;
        public float ReprojThreshold = 4f;     // pixels at feature resolution (longest side 512)
        public int MinInliers = 12;
        public float MinInlierRatio = 0.25f;   // inliers / putative matches
        public int MinCoverageCells = 3;       // distinct cells of a 4x4 grid on the reference
        public float MinScale = 1f / 8, MaxScale = 8f;
        public float BlockNcc = 0.6f;          // a block agrees when its normalised cross-correlation reaches this
        // Fraction of textured overlapping blocks that must agree. Default 0.50. StrictBlockAgreement (0.70) is optional
        // (ADR-0012): on the 18,376 prior-study pairs it cuts FP 173 -> 38 (hits 561 -> 559), but it loses every copy
        // with a 35% censor box (v2 test: 31/35 -> 0/35), because a flat box over the original and a different flat
        // shape over the same background are the same pixel operation.
        public float MinBlockAgreement = 0.50f;
        public const float StrictBlockAgreement = 0.70f;
        public int MinValidBlocks = 6;
        public static readonly VerifyOptions Default = new VerifyOptions();
    }

    /// <summary>Similarity transform: maps query (x, y) to reference (a*x - b*y + tx, b*x + a*y + ty).</summary>
    public struct Similarity
    {
        public double A, B, Tx, Ty;
        public double Scale { get { return Math.Sqrt(A * A + B * B); } }
        public double RotationDeg { get { return Math.Atan2(B, A) * 180.0 / Math.PI; } }
        public void Map(double x, double y, out double rx, out double ry) { rx = A * x - B * y + Tx; ry = B * x + A * y + Ty; }
        public Similarity Inverse()
        {
            double s2 = A * A + B * B;
            var inv = new Similarity { A = A / s2, B = -B / s2 };
            inv.Tx = -(inv.A * Tx - inv.B * Ty);
            inv.Ty = -(inv.B * Tx + inv.A * Ty);
            return inv;
        }
    }

    /// <summary>Everything the geometric and photometric checks measured. Used as explainable evidence.</summary>
    public sealed class GeometricEvidence
    {
        public int QueryKeypoints, ReferenceKeypoints;
        public int QueryWidth, QueryHeight, ReferenceWidth, ReferenceHeight; // resolution the features were computed at
        public int PutativeMatches;
        public int Inliers;
        public double InlierRatio;
        public double ReprojRmse;
        public int CoverageCells;          // of 16 on the reference
        public double InlierAreaFraction;  // bounding box of inliers / reference area
        public Similarity Transform;
        public bool MirroredQuery;
        public int ValidBlocks, AgreeingBlocks;
        public double BlockAgreement;      // AgreeingBlocks / ValidBlocks
        public double OverlapFraction;     // reference area covered by the mapped query
        public bool GeometryOk, PhotometryOk;
        public bool Verified { get { return GeometryOk && PhotometryOk; } }
    }

    public static class GeometricVerifier
    {
        /// <summary>Best of the query as it is and mirrored (when the mirrored features are given).</summary>
        public static GeometricEvidence Verify(SiftFeatures query, SiftFeatures queryMirrored, SiftFeatures reference, VerifyOptions o)
        {
            var a = VerifyOne(query, reference, o);
            if (queryMirrored == null || a.Verified) return a;
            var b = VerifyOne(queryMirrored, reference, o);
            if (b.Verified) return b;
            return Strength(b) > Strength(a) ? b : a;
        }

        private static double Strength(GeometricEvidence e) { return e.Inliers + (e.GeometryOk ? 1000 : 0) + e.BlockAgreement * 10; }

        public static GeometricEvidence VerifyOne(SiftFeatures q, SiftFeatures r, VerifyOptions o)
        {
            o = o ?? VerifyOptions.Default;
            var ev = new GeometricEvidence { QueryKeypoints = q.Count, ReferenceKeypoints = r.Count, MirroredQuery = q.Mirrored,
                                             QueryWidth = q.Width, QueryHeight = q.Height, ReferenceWidth = r.Width, ReferenceHeight = r.Height };
            if (q.Count < 4 || r.Count < 4) return ev;
            var matches = Match(q, r, o);
            ev.PutativeMatches = matches.Count;
            if (matches.Count < Math.Max(4, o.MinInliers)) return ev;

            Similarity best; int[] inl;
            if (!Ransac(q, r, matches, o, out best, out inl)) return ev;
            ev.Transform = best;
            ev.Inliers = inl.Length;
            ev.InlierRatio = (double)inl.Length / matches.Count;
            double se = 0;
            int cellMask = 0;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (int m in inl)
            {
                int qi = matches[m][0], ri = matches[m][1];
                double rx, ry;
                best.Map(q.X[qi], q.Y[qi], out rx, out ry);
                se += (rx - r.X[ri]) * (rx - r.X[ri]) + (ry - r.Y[ri]) * (ry - r.Y[ri]);
                int cx = Math.Min(3, Math.Max(0, (int)(4 * r.X[ri] / r.Width))), cy = Math.Min(3, Math.Max(0, (int)(4 * r.Y[ri] / r.Height)));
                cellMask |= 1 << (cy * 4 + cx);
                minX = Math.Min(minX, r.X[ri]); maxX = Math.Max(maxX, r.X[ri]); minY = Math.Min(minY, r.Y[ri]); maxY = Math.Max(maxY, r.Y[ri]);
            }
            ev.ReprojRmse = Math.Sqrt(se / Math.Max(1, inl.Length));
            ev.CoverageCells = Bits.PopCount((uint)cellMask);
            ev.InlierAreaFraction = (double)Math.Max(0, maxX - minX) * Math.Max(0, maxY - minY) / ((double)r.Width * r.Height);
            double s = best.Scale;
            ev.GeometryOk = ev.Inliers >= o.MinInliers && ev.InlierRatio >= o.MinInlierRatio && ev.CoverageCells >= o.MinCoverageCells
                            && s >= o.MinScale && s <= o.MaxScale;
            if (ev.GeometryOk) Photometric(q, r, best, o, ev); // pixels are only compared where the geometry already agrees
            return ev;
        }

        /// <summary>Brute-force 2-NN with Lowe's ratio test and optional mutual check. Returns [queryIndex, refIndex] pairs.</summary>
        public static List<int[]> Match(SiftFeatures q, SiftFeatures r, VerifyOptions o)
        {
            const int L = 128;
            int nq = q.Count, nr = r.Count;
            var best1 = new int[nq];
            var d1 = new float[nq];
            var d2 = new float[nq];
            var rBest = new int[nr];
            var rBestD = new float[nr];
            for (int j = 0; j < nr; j++) { rBest[j] = -1; rBestD[j] = float.MaxValue; }
            float[] qd = q.Desc, rd = r.Desc;
            for (int i = 0; i < nq; i++)
            {
                float b1 = float.MaxValue, b2 = float.MaxValue; int bi = -1;
                int qo = i * L;
                for (int j = 0; j < nr; j++)
                {
                    int ro = j * L;
                    float acc = 0;
                    for (int k = 0; k < L; k += 4)
                    {
                        float e0 = qd[qo + k] - rd[ro + k], e1 = qd[qo + k + 1] - rd[ro + k + 1];
                        float e2 = qd[qo + k + 2] - rd[ro + k + 2], e3 = qd[qo + k + 3] - rd[ro + k + 3];
                        acc += e0 * e0 + e1 * e1 + e2 * e2 + e3 * e3;
                        if (acc >= b2 && acc >= rBestD[j]) break; // cannot improve either list
                    }
                    if (acc < b1) { b2 = b1; b1 = acc; bi = j; } else if (acc < b2) b2 = acc;
                    if (acc < rBestD[j]) { rBestD[j] = acc; rBest[j] = i; }
                }
                best1[i] = bi; d1[i] = b1; d2[i] = b2;
            }
            var res = new List<int[]>();
            float r2 = o.RatioTest * o.RatioTest;
            for (int i = 0; i < nq; i++)
            {
                if (best1[i] < 0 || d1[i] >= r2 * d2[i]) continue;
                if (o.MutualCheck && rBest[best1[i]] != i) continue;
                res.Add(new[] { i, best1[i] });
            }
            return res;
        }

        private static bool Ransac(SiftFeatures q, SiftFeatures r, List<int[]> m, VerifyOptions o, out Similarity best, out int[] inliers)
        {
            best = new Similarity(); inliers = new int[0];
            int n = m.Count;
            var rnd = new Random(12345); // deterministic results
            double thr2 = o.ReprojThreshold * o.ReprojThreshold;
            int bestCount = 0;
            int iters = o.RansacIterations;
            for (int it = 0; it < iters; it++)
            {
                int i = rnd.Next(n), j = rnd.Next(n);
                if (i == j) continue;
                Similarity s;
                if (!FromTwo(q.X[m[i][0]], q.Y[m[i][0]], r.X[m[i][1]], r.Y[m[i][1]], q.X[m[j][0]], q.Y[m[j][0]], r.X[m[j][1]], r.Y[m[j][1]], out s)) continue;
                double sc = s.Scale;
                if (sc < o.MinScale || sc > o.MaxScale) continue;
                int cnt = 0;
                for (int k = 0; k < n; k++)
                {
                    double rx, ry;
                    s.Map(q.X[m[k][0]], q.Y[m[k][0]], out rx, out ry);
                    double dx = rx - r.X[m[k][1]], dy = ry - r.Y[m[k][1]];
                    if (dx * dx + dy * dy <= thr2) cnt++;
                }
                if (cnt > bestCount)
                {
                    bestCount = cnt; best = s;
                    double w = (double)cnt / n;
                    double p = 1 - Math.Pow(w, 2);
                    if (p <= 1e-9) break;
                    int need = (int)Math.Ceiling(Math.Log(0.001) / Math.Log(p));
                    if (need < iters) iters = Math.Max(it + 1, need);
                }
            }
            if (bestCount < 2) return false;
            // refine twice by least squares on the inliers
            for (int pass = 0; pass < 2; pass++)
            {
                var idx = Inliers(q, r, m, best, thr2);
                if (idx.Length < 2) break;
                Similarity refined;
                if (LeastSquares(q, r, m, idx, out refined)) best = refined;
            }
            inliers = Inliers(q, r, m, best, thr2);
            return inliers.Length >= 2;
        }

        private static int[] Inliers(SiftFeatures q, SiftFeatures r, List<int[]> m, Similarity s, double thr2)
        {
            var l = new List<int>();
            for (int k = 0; k < m.Count; k++)
            {
                double rx, ry;
                s.Map(q.X[m[k][0]], q.Y[m[k][0]], out rx, out ry);
                double dx = rx - r.X[m[k][1]], dy = ry - r.Y[m[k][1]];
                if (dx * dx + dy * dy <= thr2) l.Add(k);
            }
            return l.ToArray();
        }

        private static bool FromTwo(double x1, double y1, double u1, double v1, double x2, double y2, double u2, double v2, out Similarity s)
        {
            s = new Similarity();
            double dx = x2 - x1, dy = y2 - y1, du = u2 - u1, dv = v2 - v1;
            double den = dx * dx + dy * dy;
            if (den < 4) return false; // points closer than 2 px give unstable models
            s.A = (du * dx + dv * dy) / den;
            s.B = (dv * dx - du * dy) / den;
            s.Tx = u1 - (s.A * x1 - s.B * y1);
            s.Ty = v1 - (s.B * x1 + s.A * y1);
            return true;
        }

        private static bool LeastSquares(SiftFeatures q, SiftFeatures r, List<int[]> m, int[] idx, out Similarity s)
        {
            s = new Similarity();
            double mx = 0, my = 0, mu = 0, mv = 0;
            foreach (int k in idx) { mx += q.X[m[k][0]]; my += q.Y[m[k][0]]; mu += r.X[m[k][1]]; mv += r.Y[m[k][1]]; }
            int n = idx.Length; mx /= n; my /= n; mu /= n; mv /= n;
            double sxx = 0, sab = 0, sba = 0;
            foreach (int k in idx)
            {
                double x = q.X[m[k][0]] - mx, y = q.Y[m[k][0]] - my, u = r.X[m[k][1]] - mu, v = r.Y[m[k][1]] - mv;
                sxx += x * x + y * y; sab += x * u + y * v; sba += x * v - y * u;
            }
            if (sxx < 1e-9) return false;
            s.A = sab / sxx; s.B = sba / sxx;
            s.Tx = mu - (s.A * mx - s.B * my);
            s.Ty = mv - (s.B * mx + s.A * my);
            return true;
        }

        /// <summary>
        /// Region-based photometric check: the reference is split into 16x16 blocks; for each textured block covered by the
        /// mapped query, the normalised cross-correlation of grey levels is computed. Tolerates brightness/contrast changes
        /// and partial occlusion (only a fraction of blocks must agree), unlike a global pixel-difference test.
        /// </summary>
        private static void Photometric(SiftFeatures q, SiftFeatures r, Similarity s, VerifyOptions o, GeometricEvidence ev)
        {
            const int B = 16;
            var inv = s.Inverse();
            int textured = 0, valid = 0, agree = 0, covered = 0, total = 0;
            var rv = new float[B * B]; var qv = new float[B * B];
            for (int by = 0; by + B <= r.Height; by += B)
            {
                for (int bx = 0; bx + B <= r.Width; bx += B)
                {
                    total++;
                    int nIn = 0; bool inside = true;
                    for (int y = 0; y < B && inside; y++)
                        for (int x = 0; x < B; x++)
                        {
                            double qx, qy;
                            inv.Map(bx + x, by + y, out qx, out qy);
                            if (qx < 0 || qy < 0 || qx > q.Width - 1.001 || qy > q.Height - 1.001) { inside = false; break; }
                            rv[nIn] = r.Gray[(by + y) * r.Width + bx + x];
                            qv[nIn] = Bilinear(q.Gray, q.Width, qx, qy);
                            nIn++;
                        }
                    if (!inside) continue;
                    covered++;
                    double rm, rs, qm, qs;
                    Stats(rv, nIn, out rm, out rs);
                    if (rs < 4) continue; // flat block: carries no evidence
                    textured++;
                    Stats(qv, nIn, out qm, out qs);
                    valid++;
                    if (qs < 1) continue;
                    double acc = 0;
                    for (int i = 0; i < nIn; i++) acc += (rv[i] - rm) * (qv[i] - qm);
                    double ncc = acc / (nIn * rs * qs);
                    if (ncc >= o.BlockNcc) agree++;
                }
            }
            ev.ValidBlocks = valid;
            ev.AgreeingBlocks = agree;
            ev.BlockAgreement = valid == 0 ? 0 : (double)agree / valid;
            ev.OverlapFraction = total == 0 ? 0 : (double)covered / total;
            ev.PhotometryOk = valid >= o.MinValidBlocks && ev.BlockAgreement >= o.MinBlockAgreement;
        }

        private static void Stats(float[] v, int n, out double mean, out double sd)
        {
            double s = 0, s2 = 0;
            for (int i = 0; i < n; i++) { s += v[i]; s2 += v[i] * v[i]; }
            mean = s / n;
            sd = Math.Sqrt(Math.Max(0, s2 / n - mean * mean));
        }

        private static float Bilinear(byte[] img, int w, double x, double y)
        {
            int x0 = (int)x, y0 = (int)y;
            double fx = x - x0, fy = y - y0;
            int p = y0 * w + x0;
            double a = img[p] + (img[p + 1] - img[p]) * fx;
            double b = img[p + w] + (img[p + w + 1] - img[p + w]) * fx;
            return (float)(a + (b - a) * fy);
        }
    }
}
