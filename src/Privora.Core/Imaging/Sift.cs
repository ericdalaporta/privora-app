using System;
using System.Collections.Generic;

namespace Privora.Core.Imaging
{
    public sealed class SiftOptions
    {
        public int MaxSide = 512;          // features are computed on a downscaled copy (longest side)
        public int MaxFeatures = 400;      // strongest keypoints kept
        public int OctaveLayers = 3;
        public float ContrastThreshold = 0.04f;
        public float EdgeThreshold = 10f;
        public float Sigma = 1.6f;
        public bool RootSift = true;       // Arandjelović & Zisserman 2012: L1 normalise + square root
        public int AdaptiveMinFeatures = 100; // below this, retry at higher resolution / lower contrast threshold
        public static readonly SiftOptions Default = new SiftOptions();
        internal SiftOptions MemberwiseCloneOptions() { return (SiftOptions)MemberwiseClone(); }
    }

    /// <summary>Keypoints and 128-d descriptors of one picture, plus the grey image they came from.</summary>
    public sealed class SiftFeatures
    {
        public int Count;
        public float[] X, Y, Size, Angle, Response;
        public float[] Desc;     // Count * 128
        public int Width, Height;
        public byte[] Gray;      // 0..255, Width * Height (used by photometric verification)
        public bool Mirrored;
    }

    /// <summary>
    /// Scale-Invariant Feature Transform written from Lowe (IJCV 2004), following the parameter choices of OpenCV's
    /// implementation (Apache-2.0) without copying its code. SIFT's patent expired in March 2020. Pure C#, no native code.
    /// </summary>
    public static class Sift
    {
        private const int DescWidth = 4, DescBins = 8, DescLen = 128;
        private const int OriBins = 36;
        private const float OriSigFactor = 1.5f, OriRadius = 3 * OriSigFactor, OriPeakRatio = 0.8f;
        private const float DescSclFactor = 3f, DescMagThr = 0.2f;
        private const int ImgBorder = 5, MaxInterpSteps = 5;

        /// <summary>
        /// Extracts features at MaxSide; smooth pictures that yield few keypoints are retried at the full canonical
        /// resolution and then with half the contrast threshold (recorded in the version string as "adaptive").
        /// </summary>
        public static SiftFeatures Extract(float[] luma, int w, int h, SiftOptions o, bool mirror)
        {
            o = o ?? SiftOptions.Default;
            var f = ExtractAt(luma, w, h, o, o.MaxSide, o.ContrastThreshold, mirror);
            if (f.Count >= o.AdaptiveMinFeatures) return f;
            if (Math.Max(w, h) > o.MaxSide)
            {
                var g = ExtractAt(luma, w, h, o, Math.Min(Math.Max(w, h), o.MaxSide * 2), o.ContrastThreshold, mirror);
                if (g.Count > f.Count) f = g;
                if (f.Count >= o.AdaptiveMinFeatures) return f;
            }
            var lowC = ExtractAt(luma, w, h, o, f.Width == w && f.Height == h ? Math.Max(w, h) : Math.Max(f.Width, f.Height), o.ContrastThreshold * 0.5f, mirror);
            return lowC.Count > f.Count ? lowC : f;
        }

        private static SiftFeatures ExtractAt(float[] luma, int w, int h, SiftOptions o, int maxSide, float contrast, bool mirror)
        {
            if (contrast != o.ContrastThreshold)
            {
                var copy = (SiftOptions)o.MemberwiseCloneOptions();
                copy.ContrastThreshold = contrast;
                o = copy;
            }
            int sw, sh;
            float[] gray = Downscale(luma, w, h, maxSide, out sw, out sh);
            if (mirror) gray = FlipH(gray, sw, sh);
            var g8 = new byte[gray.Length];
            for (int i = 0; i < gray.Length; i++) { float v = gray[i]; g8[i] = (byte)(v <= 0 ? 0 : v >= 255 ? 255 : (int)(v + 0.5f)); }
            var f = new SiftFeatures { Width = sw, Height = sh, Gray = g8, Mirrored = mirror };
            if (sw < 16 || sh < 16) { Empty(f); return f; }

            var img = new float[gray.Length];
            for (int i = 0; i < img.Length; i++) img[i] = gray[i] * (1f / 255f);
            int nOct = Math.Max(1, (int)Math.Floor(Math.Log(Math.Min(sw, sh)) / Math.Log(2)) - 3);
            int layers = o.OctaveLayers;
            var sig = new double[layers + 3];
            sig[0] = o.Sigma;
            double k = Math.Pow(2.0, 1.0 / layers);
            for (int i = 1; i < layers + 3; i++)
            {
                double prev = Math.Pow(k, i - 1) * o.Sigma, total = prev * k;
                sig[i] = Math.Sqrt(total * total - prev * prev);
            }

            var kps = new List<Kp>();
            float[] baseImg = Blur(img, sw, sh, Math.Sqrt(Math.Max(o.Sigma * o.Sigma - 0.25, 0.01))); // assume input blur 0.5
            int ow = sw, oh = sh;
            for (int oct = 0; oct < nOct; oct++)
            {
                var gauss = new float[layers + 3][];
                gauss[0] = baseImg;
                for (int i = 1; i < layers + 3; i++) gauss[i] = Blur(gauss[i - 1], ow, oh, sig[i]);
                var dog = new float[layers + 2][];
                for (int i = 0; i < layers + 2; i++)
                {
                    var d = new float[ow * oh];
                    var a = gauss[i + 1]; var b = gauss[i];
                    for (int p = 0; p < d.Length; p++) d[p] = a[p] - b[p];
                    dog[i] = d;
                }
                FindExtrema(dog, gauss, ow, oh, oct, layers, o, kps);
                if (oct + 1 < nOct)
                {
                    int nw = ow / 2, nh = oh / 2;
                    if (nw < 16 || nh < 16) break;
                    var src = gauss[layers];
                    var next = new float[nw * nh];
                    for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) next[y * nw + x] = src[(2 * y) * ow + 2 * x];
                    baseImg = next; ow = nw; oh = nh;
                }
            }

            kps.Sort(delegate(Kp a, Kp b) { return b.Response.CompareTo(a.Response); });
            if (kps.Count > o.MaxFeatures) kps.RemoveRange(o.MaxFeatures, kps.Count - o.MaxFeatures);
            int n = kps.Count;
            f.Count = n;
            f.X = new float[n]; f.Y = new float[n]; f.Size = new float[n]; f.Angle = new float[n]; f.Response = new float[n];
            f.Desc = new float[n * DescLen];
            for (int i = 0; i < n; i++)
            {
                var kp = kps[i];
                f.X[i] = kp.X; f.Y[i] = kp.Y; f.Size[i] = kp.Size; f.Angle[i] = kp.Angle; f.Response[i] = kp.Response;
                Array.Copy(kp.Desc, 0, f.Desc, i * DescLen, DescLen);
                if (o.RootSift) RootSiftInPlace(f.Desc, i * DescLen);
            }
            return f;
        }

        private sealed class Kp
        {
            public float X, Y, Size, Angle, Response;
            public float[] Desc;
        }

        private static void Empty(SiftFeatures f)
        {
            f.Count = 0; f.X = f.Y = f.Size = f.Angle = f.Response = new float[0]; f.Desc = new float[0];
        }

        private static void FindExtrema(float[][] dog, float[][] gauss, int w, int h, int oct, int layers, SiftOptions o, List<Kp> outList)
        {
            float thr = (float)(0.5 * o.ContrastThreshold / layers);
            for (int s = 1; s <= layers; s++)
            {
                float[] prev = dog[s - 1], cur = dog[s], next = dog[s + 1];
                for (int y = ImgBorder; y < h - ImgBorder; y++)
                {
                    for (int x = ImgBorder; x < w - ImgBorder; x++)
                    {
                        int p = y * w + x;
                        float v = cur[p];
                        if (Math.Abs(v) <= thr) continue;
                        if (!IsExtremum(prev, cur, next, p, w, v)) continue;
                        int ix = x, iy = y, il = s;
                        float xc, xr, xs, contr;
                        if (!Interpolate(dog, w, h, layers, ref ix, ref iy, ref il, o, out xc, out xr, out xs, out contr)) continue;
                        double scale = 1 << oct;
                        float kx = (float)((ix + xc) * scale), ky = (float)((iy + xr) * scale);
                        double sclOct = o.Sigma * Math.Pow(2.0, (il + xs) / layers);
                        float size = (float)(sclOct * scale * 2);
                        // orientation(s) on the gaussian image of this layer
                        var hist = OrientationHist(gauss[il], w, h, ix, iy, (int)Math.Round(OriRadius * sclOct), (float)(OriSigFactor * sclOct));
                        float maxv = 0;
                        for (int b = 0; b < OriBins; b++) if (hist[b] > maxv) maxv = hist[b];
                        float mag = maxv * OriPeakRatio;
                        for (int b = 0; b < OriBins; b++)
                        {
                            int l = b > 0 ? b - 1 : OriBins - 1, r = b < OriBins - 1 ? b + 1 : 0;
                            if (hist[b] > hist[l] && hist[b] > hist[r] && hist[b] >= mag)
                            {
                                float bin = b + 0.5f * (hist[l] - hist[r]) / (hist[l] - 2 * hist[b] + hist[r]);
                                bin = bin < 0 ? OriBins + bin : bin >= OriBins ? bin - OriBins : bin;
                                float angle = 360f - (360f / OriBins) * bin;
                                if (Math.Abs(angle - 360f) < 1e-3f) angle = 0;
                                var kp = new Kp { X = kx, Y = ky, Size = size, Angle = angle, Response = Math.Abs(contr) };
                                kp.Desc = Descriptor(gauss[il], w, h, ix + xc, iy + xr, angle, (float)sclOct);
                                outList.Add(kp);
                            }
                        }
                    }
                }
            }
        }

        private static bool IsExtremum(float[] a, float[] b, float[] c, int p, int w, float v)
        {
            if (v > 0)
            {
                for (int dy = -w; dy <= w; dy += w)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int q = p + dy + dx;
                        if (a[q] > v || c[q] > v || (q != p && b[q] > v)) return false;
                    }
            }
            else
            {
                for (int dy = -w; dy <= w; dy += w)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int q = p + dy + dx;
                        if (a[q] < v || c[q] < v || (q != p && b[q] < v)) return false;
                    }
            }
            return true;
        }

        private static bool Interpolate(float[][] dog, int w, int h, int layers, ref int c, ref int r, ref int layer, SiftOptions o,
            out float xc, out float xr, out float xs, out float contr)
        {
            xc = xr = xs = contr = 0;
            int i = 0;
            double dx = 0, dy = 0, ds = 0;
            double gx = 0, gy = 0, gs = 0;
            for (; i < MaxInterpSteps; i++)
            {
                float[] img = dog[layer], prv = dog[layer - 1], nxt = dog[layer + 1];
                int p = r * w + c;
                gx = (img[p + 1] - img[p - 1]) * 0.5;
                gy = (img[p + w] - img[p - w]) * 0.5;
                gs = (nxt[p] - prv[p]) * 0.5;
                double v2 = img[p] * 2;
                double dxx = img[p + 1] + img[p - 1] - v2;
                double dyy = img[p + w] + img[p - w] - v2;
                double dss = nxt[p] + prv[p] - v2;
                double dxy = (img[p + w + 1] - img[p + w - 1] - img[p - w + 1] + img[p - w - 1]) * 0.25;
                double dxs = (nxt[p + 1] - nxt[p - 1] - prv[p + 1] + prv[p - 1]) * 0.25;
                double dys = (nxt[p + w] - nxt[p - w] - prv[p + w] + prv[p - w]) * 0.25;
                if (!Solve3(dxx, dxy, dxs, dxy, dyy, dys, dxs, dys, dss, -gx, -gy, -gs, out dx, out dy, out ds)) return false;
                if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5 && Math.Abs(ds) < 0.5) break;
                if (Math.Abs(dx) > 1e6 || Math.Abs(dy) > 1e6 || Math.Abs(ds) > 1e6) return false;
                c += (int)Math.Round(dx); r += (int)Math.Round(dy); layer += (int)Math.Round(ds);
                if (layer < 1 || layer > layers || c < ImgBorder || c >= w - ImgBorder || r < ImgBorder || r >= h - ImgBorder) return false;
            }
            if (i >= MaxInterpSteps) return false;
            {
                float[] img = dog[layer];
                int p = r * w + c;
                double t = gx * dx + gy * dy + gs * ds;
                contr = (float)(img[p] + t * 0.5);
                if (Math.Abs(contr) * layers < o.ContrastThreshold) return false;
                double v2 = img[p] * 2;
                double dxx = img[p + 1] + img[p - 1] - v2;
                double dyy = img[p + w] + img[p - w] - v2;
                double dxy = (img[p + w + 1] - img[p + w - 1] - img[p - w + 1] + img[p - w - 1]) * 0.25;
                double tr = dxx + dyy, det = dxx * dyy - dxy * dxy;
                if (det <= 0 || tr * tr * o.EdgeThreshold >= (o.EdgeThreshold + 1) * (o.EdgeThreshold + 1) * det) return false;
            }
            xc = (float)dx; xr = (float)dy; xs = (float)ds;
            return true;
        }

        private static bool Solve3(double a, double b, double c, double d, double e, double f, double g, double h, double i,
            double r0, double r1, double r2, out double x, out double y, out double z)
        {
            double det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
            x = y = z = 0;
            if (Math.Abs(det) < 1e-12) return false;
            x = (r0 * (e * i - f * h) - b * (r1 * i - f * r2) + c * (r1 * h - e * r2)) / det;
            y = (a * (r1 * i - f * r2) - r0 * (d * i - f * g) + c * (d * r2 - r1 * g)) / det;
            z = (a * (e * r2 - r1 * h) - b * (d * r2 - r1 * g) + r0 * (d * h - e * g)) / det;
            return true;
        }

        private static float[] OrientationHist(float[] img, int w, int h, int cx, int cy, int radius, float sigma)
        {
            var raw = new float[OriBins];
            float expf = -1f / (2f * sigma * sigma);
            for (int i = -radius; i <= radius; i++)
            {
                int y = cy + i;
                if (y <= 0 || y >= h - 1) continue;
                for (int j = -radius; j <= radius; j++)
                {
                    int x = cx + j;
                    if (x <= 0 || x >= w - 1) continue;
                    int p = y * w + x;
                    float dx = img[p + 1] - img[p - 1];
                    float dy = img[p - w] - img[p + w];
                    float wgt = (float)Math.Exp((i * i + j * j) * expf);
                    float ori = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                    float mag = (float)Math.Sqrt(dx * dx + dy * dy);
                    int bin = (int)Math.Round((OriBins / 360f) * ori);
                    if (bin >= OriBins) bin -= OriBins;
                    if (bin < 0) bin += OriBins;
                    raw[bin] += wgt * mag;
                }
            }
            var hist = new float[OriBins];
            for (int b = 0; b < OriBins; b++)
            {
                float m2 = raw[(b - 2 + OriBins) % OriBins], m1 = raw[(b - 1 + OriBins) % OriBins];
                float p1 = raw[(b + 1) % OriBins], p2 = raw[(b + 2) % OriBins];
                hist[b] = (m2 + p2) * (1f / 16f) + (m1 + p1) * (4f / 16f) + raw[b] * (6f / 16f);
            }
            return hist;
        }

        private static float[] Descriptor(float[] img, int w, int h, float ptx, float pty, float angle, float scl)
        {
            int d = DescWidth, n = DescBins;
            float ori = 360f - angle;
            if (Math.Abs(ori - 360f) < 1e-3f) ori = 0;
            double rad = ori * Math.PI / 180.0;
            float cosT = (float)Math.Cos(rad), sinT = (float)Math.Sin(rad);
            float binsPerRad = n / 360f;
            float expScale = -1f / (d * d * 0.5f);
            float histWidth = DescSclFactor * scl;
            int radius = (int)Math.Round(histWidth * 1.4142135623730951 * (d + 1) * 0.5);
            radius = Math.Min(radius, (int)Math.Sqrt((double)w * w + (double)h * h));
            cosT /= histWidth; sinT /= histWidth;
            int px = (int)Math.Round(ptx), py = (int)Math.Round(pty);
            var hist = new float[(d + 2) * (d + 2) * (n + 2)];
            for (int i = -radius; i <= radius; i++)
            {
                for (int j = -radius; j <= radius; j++)
                {
                    float cRot = j * cosT - i * sinT, rRot = j * sinT + i * cosT;
                    float rbin = rRot + d / 2f - 0.5f, cbin = cRot + d / 2f - 0.5f;
                    int r = py + i, c = px + j;
                    if (rbin <= -1 || rbin >= d || cbin <= -1 || cbin >= d || r <= 0 || r >= h - 1 || c <= 0 || c >= w - 1) continue;
                    int p = r * w + c;
                    float dx = img[p + 1] - img[p - 1], dy = img[p - w] - img[p + w];
                    float gori = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                    if (gori < 0) gori += 360f;
                    float mag = (float)Math.Sqrt(dx * dx + dy * dy) * (float)Math.Exp((cRot * cRot + rRot * rRot) * expScale);
                    float obin = (gori - ori) * binsPerRad;
                    int r0 = (int)Math.Floor(rbin), c0 = (int)Math.Floor(cbin), o0 = (int)Math.Floor(obin);
                    float rf = rbin - r0, cf = cbin - c0, of = obin - o0;
                    if (o0 < 0) o0 += n;
                    if (o0 >= n) o0 -= n;
                    float v1 = mag * rf, v0 = mag - v1;
                    float v11 = v1 * cf, v10 = v1 - v11, v01 = v0 * cf, v00 = v0 - v01;
                    float v111 = v11 * of, v110 = v11 - v111, v101 = v10 * of, v100 = v10 - v101;
                    float v011 = v01 * of, v010 = v01 - v011, v001 = v00 * of, v000 = v00 - v001;
                    int idx = ((r0 + 1) * (d + 2) + c0 + 1) * (n + 2) + o0;
                    hist[idx] += v000; hist[idx + 1] += v001;
                    hist[idx + (n + 2)] += v010; hist[idx + (n + 3)] += v011;
                    hist[idx + (d + 2) * (n + 2)] += v100; hist[idx + (d + 2) * (n + 2) + 1] += v101;
                    hist[idx + (d + 3) * (n + 2)] += v110; hist[idx + (d + 3) * (n + 2) + 1] += v111;
                }
            }
            var dst = new float[DescLen];
            for (int i = 0; i < d; i++)
                for (int j = 0; j < d; j++)
                {
                    int idx = ((i + 1) * (d + 2) + (j + 1)) * (n + 2);
                    hist[idx] += hist[idx + n];
                    hist[idx + 1] += hist[idx + n + 1];
                    for (int k = 0; k < n; k++) dst[(i * d + j) * n + k] = hist[idx + k];
                }
            double nrm2 = 0;
            for (int k = 0; k < DescLen; k++) nrm2 += dst[k] * dst[k];
            float thr = (float)Math.Sqrt(nrm2) * DescMagThr;
            nrm2 = 0;
            for (int k = 0; k < DescLen; k++) { if (dst[k] > thr) dst[k] = thr; nrm2 += dst[k] * dst[k]; }
            float inv = nrm2 > 0 ? (float)(1.0 / Math.Sqrt(nrm2)) : 0;
            for (int k = 0; k < DescLen; k++) dst[k] *= inv;
            return dst;
        }

        private static void RootSiftInPlace(float[] d, int off)
        {
            double s = 0;
            for (int k = 0; k < DescLen; k++) s += Math.Abs(d[off + k]);
            if (s <= 0) return;
            for (int k = 0; k < DescLen; k++) d[off + k] = (float)Math.Sqrt(Math.Abs(d[off + k]) / s);
        }

        // ---------------------------------------------------------------- image helpers

        /// <summary>Area-average downscale so the longest side is at most maxSide (no upscaling).</summary>
        public static float[] Downscale(float[] src, int w, int h, int maxSide, out int nw, out int nh)
        {
            int m = Math.Max(w, h);
            if (maxSide <= 0 || m <= maxSide) { nw = w; nh = h; return (float[])src.Clone(); }
            double s = (double)maxSide / m;
            nw = Math.Max(1, (int)Math.Round(w * s)); nh = Math.Max(1, (int)Math.Round(h * s));
            var dst = new float[nw * nh];
            for (int y = 0; y < nh; y++)
            {
                int y0 = y * h / nh, y1 = Math.Max(y0 + 1, (y + 1) * h / nh);
                for (int x = 0; x < nw; x++)
                {
                    int x0 = x * w / nw, x1 = Math.Max(x0 + 1, (x + 1) * w / nw);
                    double acc = 0; int cnt = 0;
                    for (int yy = y0; yy < y1; yy++) { int row = yy * w; for (int xx = x0; xx < x1; xx++) { acc += src[row + xx]; cnt++; } }
                    dst[y * nw + x] = (float)(acc / cnt);
                }
            }
            return dst;
        }

        public static float[] FlipH(float[] src, int w, int h)
        {
            var d = new float[src.Length];
            for (int y = 0; y < h; y++) { int row = y * w; for (int x = 0; x < w; x++) d[row + x] = src[row + w - 1 - x]; }
            return d;
        }

        /// <summary>Separable Gaussian blur with reflected borders.</summary>
        public static float[] Blur(float[] src, int w, int h, double sigma)
        {
            if (sigma < 0.05) return (float[])src.Clone();
            int r = Math.Max(1, (int)Math.Ceiling(sigma * 4));
            var k = new float[2 * r + 1];
            double sum = 0;
            for (int i = -r; i <= r; i++) { double v = Math.Exp(-(i * i) / (2 * sigma * sigma)); k[i + r] = (float)v; sum += v; }
            for (int i = 0; i < k.Length; i++) k[i] = (float)(k[i] / sum);
            var tmp = new float[src.Length];
            var dst = new float[src.Length];
            int kl = k.Length;
            // reflected index tables: no per-tap branching in the inner loops
            var mx = new int[w + 2 * r];
            for (int i = 0; i < mx.Length; i++) mx[i] = Reflect(i - r, w);
            var my = new int[h + 2 * r];
            for (int i = 0; i < my.Length; i++) my[i] = Reflect(i - r, h) * w;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float acc = 0;
                    for (int i = 0; i < kl; i++) acc += k[i] * src[row + mx[x + i]];
                    tmp[row + x] = acc;
                }
            }
            var accRow = new float[w];
            for (int y = 0; y < h; y++)
            {
                Array.Clear(accRow, 0, w);
                for (int i = 0; i < kl; i++)
                {
                    int off = my[y + i];
                    float kv = k[i];
                    for (int x = 0; x < w; x++) accRow[x] += kv * tmp[off + x];
                }
                Array.Copy(accRow, 0, dst, y * w, w);
            }
            return dst;
        }

        private static int Reflect(int i, int n)
        {
            if (n == 1) return 0;
            while (i < 0 || i >= n) { if (i < 0) i = -i - 1; if (i >= n) i = 2 * n - i - 1; }
            return i;
        }
    }
}
