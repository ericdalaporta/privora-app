using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Privora.Core.Imaging;
using Privora.Core.Providers;

namespace Privora.Tests
{
    public static class CanonicalTests
    {
        [Test]
        public static void SniffsRealFormatIndependentlyOfExtension()
        {
            var img = SyntheticImages.Render(5, 64, 48);
            Assert.Equal(ImageFormatKind.Png, ImageFormatSniffer.Detect(SyntheticImages.Png(img)), "PNG");
            Assert.Equal(ImageFormatKind.Jpeg, ImageFormatSniffer.Detect(SyntheticImages.Jpeg(img, 80)), "JPEG");
            var webp = new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 0, 0, 0, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50, 0x38, 0x20 };
            Assert.Equal(ImageFormatKind.Webp, ImageFormatSniffer.Detect(webp), "WebP pela assinatura RIFF/WEBP");
            Assert.Equal(ImageFormatKind.Avif, ImageFormatSniffer.Detect(Ftyp("avif")), "AVIF pela marca ftyp");
            Assert.Equal(ImageFormatKind.Heif, ImageFormatSniffer.Detect(Ftyp("heic")), "HEIC pela marca ftyp");
            Assert.Equal(ImageFormatKind.Unknown, ImageFormatSniffer.Detect(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }), "bytes quaisquer");

            using (var t = new TempDir())
            {
                // a PNG renamed to .jpg is fingerprinted as PNG: support is never inferred from the extension
                string p = t.File("disfarcado.jpg");
                File.WriteAllBytes(p, SyntheticImages.Png(img));
                var fp = ImageLoader.Fingerprint(p);
                Assert.True(fp.Error == null, "decodifica");
                Assert.Equal(ImageFormatKind.Png, fp.Format, "formato real");
            }
        }

        private static byte[] Ftyp(string brand)
        {
            var b = new byte[24];
            b[3] = 24; b[4] = (byte)'f'; b[5] = (byte)'t'; b[6] = (byte)'y'; b[7] = (byte)'p';
            for (int i = 0; i < 4; i++) b[8 + i] = (byte)brand[i];
            return b;
        }

        [Test]
        public static void AppliesExifOrientationBeforeHashing()
        {
            var upright = SyntheticImages.Render(11, 320, 200);
            var sideways = new TransformedBitmap(upright, new RotateTransform(-90)); // stored rotated; EXIF 6 = rotate 90° clockwise to display
            sideways.Freeze();
            var md = new BitmapMetadata("jpg");
            md.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);
            var enc = new JpegBitmapEncoder { QualityLevel = 92 };
            enc.Frames.Add(BitmapFrame.Create(sideways, null, md, null));
            byte[] withExif;
            using (var ms = new MemoryStream()) { enc.Save(ms); withExif = ms.ToArray(); }

            var c = Canonicalizer.Load(withExif, DecodeLimits.Default);
            Assert.Equal(6, c.Orientation, "orientação lida");
            Assert.True(c.Width > c.Height, "imagem endireitada fica na horizontal");
            using (var t = new TempDir())
            {
                File.WriteAllBytes(t.File("exif.jpg"), withExif);
                File.WriteAllBytes(t.File("reta.jpg"), SyntheticImages.Jpeg(upright, 92));
                var a = ImageLoader.Fingerprint(t.File("exif.jpg"));
                var b = ImageLoader.Fingerprint(t.File("reta.jpg"));
                Assert.True(a.Pdq.Distance(b.Pdq) <= 15, "PDQ da imagem endireitada coincide sem precisar de variantes (" + a.Pdq.Distance(b.Pdq) + ")");
            }
        }

        [Test]
        public static void CompositesAlphaOverWhiteDeterministically()
        {
            var px = new byte[] { 0, 0, 255, 0, 0, 0, 255, 255, 255, 0, 0, 128, 10, 20, 30, 255 };
            var bmp = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, px, 8);
            var bytes = SyntheticImages.Png(bmp);
            var a = Canonicalizer.Load(bytes, DecodeLimits.Default);
            var b = Canonicalizer.Load(bytes, DecodeLimits.Default);
            Assert.True(a.HadAlpha, "alfa detectado");
            Assert.Equal(255, (int)a.Bgr32[0], "transparente vira branco (B)");
            Assert.Equal(255, (int)a.Bgr32[2], "transparente vira branco (R)");
            Assert.Equal(255, (int)a.Bgr32[3], "alfa final opaco");
            Assert.Equal(a.PixelSha256, b.PixelSha256, "resultado determinístico");
        }

        [Test]
        public static void PixelHashIgnoresMetadataAndDetectsExactVisualCopy()
        {
            var img = SyntheticImages.Render(21, 200, 150);
            var md = new BitmapMetadata("png");
            md.SetQuery("/tEXt/{str=Comment}", "metadado sintético");
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(img, null, md, null));
            byte[] withMeta;
            using (var ms = new MemoryStream()) { enc.Save(ms); withMeta = ms.ToArray(); }
            using (var t = new TempDir())
            {
                File.WriteAllBytes(t.File("a.png"), SyntheticImages.Png(img));
                File.WriteAllBytes(t.File("b.png"), withMeta);
                var o = new EngineOptions();
                var a = EngineImage.Load(t.File("a.png"), o, false);
                var b = EngineImage.Load(t.File("b.png"), o, true);
                Assert.True(a.Fp.Sha256 != b.Fp.Sha256, "bytes diferentes");
                Assert.Equal(a.Fp.PixelSha256, b.Fp.PixelSha256, "pixels iguais");
                Assert.Equal(MatchState.ExactVisualMatch, VisualEngine.Classify(a, b, o).State, "estado");
                File.Copy(t.File("a.png"), t.File("c.png"));
                Assert.Equal(MatchState.ExactBinaryMatch, VisualEngine.Classify(a, EngineImage.Load(t.File("c.png"), o, true), o).State, "cópia de bytes");
            }
        }

        [Test]
        public static void RejectsOversizedImagesBeforeDecoding()
        {
            var bytes = SyntheticImages.Png(SyntheticImages.Render(3, 200, 200));
            var tooManyPixels = new DecodeLimits { MaxPixels = 10000 };
            Assert.Throws<ImageRejectedException>(() => Canonicalizer.Load(bytes, tooManyPixels), "limite de pixels (bomba de descompressão)");
            var tooBig = new DecodeLimits { MaxFileBytes = 100 };
            Assert.Throws<ImageRejectedException>(() => Canonicalizer.Load(bytes, tooBig), "limite de bytes");
            Assert.Throws<ImageRejectedException>(() => Canonicalizer.Load(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 }, DecodeLimits.Default), "formato desconhecido");
        }
    }

    public static class SiftTests
    {
        private static EngineImage Make(TempDir t, string name, BitmapSource img, EngineOptions o, bool mirror)
        {
            File.WriteAllBytes(t.File(name), SyntheticImages.Jpeg(img, 90));
            return EngineImage.Load(t.File(name), o, mirror);
        }

        [Test]
        public static void ExtractionIsDeterministic()
        {
            var img = SyntheticImages.Render(31, 400, 300);
            float[] luma; int rows, cols;
            ImageLoader.ToLuma(img, out luma, out rows, out cols);
            var a = Sift.Extract(luma, cols, rows, SiftOptions.Default, false);
            var b = Sift.Extract(luma, cols, rows, SiftOptions.Default, false);
            Assert.True(a.Count >= 30, "pontos suficientes em cena sintética (" + a.Count + ")");
            Assert.Equal(a.Count, b.Count, "mesma contagem");
            Assert.True(a.Desc.SequenceEqual(b.Desc), "mesmos descritores");
        }

        [Test]
        public static void VerifiesCropMirrorAndResizeButRejectsUnrelated()
        {
            var o = new EngineOptions();
            using (var t = new TempDir())
            {
                var src = SyntheticImages.Textured(41, 800, 600);
                var reference = Make(t, "ref.jpg", src, o, false);
                var modified = SyntheticImages.Resize(SyntheticImages.Mirror(SyntheticImages.CropBorders(src, 0.15)), 0.6);
                var copy = Make(t, "copia.jpg", modified, o, true);
                var v = VisualEngine.Classify(reference, copy, o);
                Assert.True(v.IsCopy, "cópia modificada reconhecida (" + v.State + ": " + string.Join(" / ", v.Positive.Concat(v.Negative)) + ")");

                var g = GeometricVerifier.Verify(copy.Sift, copy.SiftMirror, reference.Sift, o.Verify);
                Assert.True(g.Verified && g.MirroredQuery, "geometria via consulta espelhada");
                Assert.True(Math.Abs(g.Transform.Scale - 1 / 0.6) < 0.1, "escala estimada ~1,67 (" + g.Transform.Scale + ")");

                var other = Make(t, "outra.jpg", SyntheticImages.Textured(999, 800, 600), o, true);
                var w = VisualEngine.Classify(reference, other, o);
                Assert.Equal(MatchState.Rejected, w.State, "cena diferente rejeitada");
                Assert.True(w.Negative.Count > 0, "evidência negativa registrada");
            }
        }

        [Test]
        public static void SevereCropIsPartialCopyNeedingReview()
        {
            var o = new EngineOptions();
            using (var t = new TempDir())
            {
                var src = SyntheticImages.Textured(51, 900, 700);
                var reference = Make(t, "ref.jpg", src, o, false);
                var crop = new CroppedBitmap(src, new System.Windows.Int32Rect(40, 40, 330, 300));
                crop.Freeze();
                var q = Make(t, "recorte.jpg", crop, o, true);
                var v = VisualEngine.Classify(reference, q, o);
                Assert.True(v.IsCopy, "recorte severo encontrado (" + v.State + ": " + string.Join(" / ", v.Positive.Concat(v.Negative)) + ")");
                Assert.True(v.NeedsReview, "pede revisão humana");
                Assert.True(v.Transforms.Any(x => x.StartsWith("recortada")), "transformação descrita");
            }
        }

        [Test]
        public static void FlatPicturesAreNeverReportedAsCopies()
        {
            var o = new EngineOptions();
            using (var t = new TempDir())
            {
                var a = Make(t, "a.jpg", SyntheticImages.Solid(Color.FromRgb(120, 120, 120), 400, 300), o, false);
                var b = Make(t, "b.jpg", SyntheticImages.Solid(Color.FromRgb(30, 200, 90), 300, 300), o, true);
                var v = VisualEngine.Classify(a, b, o);
                Assert.False(v.IsCopy, "planas diferentes não são cópia (" + v.State + ")");
                Assert.Equal(MatchState.InsufficientInformation, v.State, "pouca informação declarada");
            }
        }

        private static BitmapSource Compose(BitmapSource baseImg, Action<DrawingContext, int, int> draw)
        {
            int w = baseImg.PixelWidth, h = baseImg.PixelHeight;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) { dc.DrawImage(baseImg, new System.Windows.Rect(0, 0, w, h)); draw(dc, w, h); }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        /// <summary>
        /// ADR-0012: the default (50% of textured blocks must agree) keeps a censor box as a copy; the optional strict
        /// mode (70%) does not verify the same background with 45% of the picture replaced by other textured content
        /// (repeated backgrounds were most of the prior study's false positives) and never makes it high confidence.
        /// </summary>
        [Test]
        public static void DefaultKeepsCensorBoxStrictModeStopsRepeatedBackground()
        {
            var o = new EngineOptions();
            Assert.True(Math.Abs(o.Verify.MinBlockAgreement - 0.50f) < 1e-6, "padrão 0,50");
            using (var t = new TempDir())
            {
                var src = SyntheticImages.Textured(61, 800, 600);
                var reference = Make(t, "ref.jpg", src, o, false);
                var censored = Compose(src, (dc, w, h) => dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(128, 128, 128)), null, new System.Windows.Rect(w * 0.3, h * 0.3, w * 0.45, h * 0.45)));
                var v = VisualEngine.Classify(reference, Make(t, "tarja.jpg", censored, o, true), o);
                Assert.True(v.IsCopy, "tarja chapada de 20% continua cópia (" + v.State + ": " + string.Join(" / ", v.Positive.Concat(v.Negative)) + ")");

                var other = SyntheticImages.Textured(62, 800, 600);
                var sameBackground = Compose(src, (dc, w, h) => dc.DrawImage(new CroppedBitmap(other, new System.Windows.Int32Rect(0, 0, 360, 600)), new System.Windows.Rect(0, 0, 360, 600)));
                var q = Make(t, "fundo.jpg", sameBackground, o, true);
                var strict = new EngineOptions();
                strict.Verify.MinBlockAgreement = VerifyOptions.StrictBlockAgreement;
                var g = GeometricVerifier.Verify(q.Sift, q.SiftMirror, reference.Sift, strict.Verify);
                Assert.True(g.BlockAgreement < VerifyOptions.StrictBlockAgreement && !g.PhotometryOk, "modo rigoroso: blocos em conflito na parte trocada (concordância " + g.BlockAgreement + ")");
                var w2 = VisualEngine.Classify(reference, q, strict);
                Assert.True(w2.State > MatchState.HighConfidenceCopy, "fundo repetido não vira alta confiança (" + w2.State + ")");
                var w3 = VisualEngine.Classify(reference, q, o);
                Assert.True(w3.State > MatchState.HighConfidenceCopy, "nem no padrão (" + w3.State + ")");
            }
        }

        [Test]
        public static void SimilarityInverseRoundTrips()
        {
            var s = new Similarity { A = 1.3, B = -0.4, Tx = 12, Ty = -7 };
            double x, y, bx, by;
            s.Map(33, 44, out x, out y);
            s.Inverse().Map(x, y, out bx, out by);
            Assert.True(Math.Abs(bx - 33) < 1e-9 && Math.Abs(by - 44) < 1e-9, "inversa");
        }
    }

    public static class IndexTests
    {
        [Test]
        public static void MultiIndexFindsEverythingBruteForceFinds()
        {
            var rnd = new Random(3);
            var hashes = new List<Hash256>();
            var ix = new PdqMultiIndex();
            for (int i = 0; i < 3000; i++)
            {
                var w = new ushort[16];
                for (int k = 0; k < 16; k++) w[k] = (ushort)rnd.Next(65536);
                var h = Hash256.FromWords(w);
                hashes.Add(h); ix.Add(i, h);
            }
            for (int q = 0; q < 200; q++)
            {
                int target = rnd.Next(hashes.Count);
                var w = new ushort[16];
                for (int k = 0; k < 16; k++) w[k] = hashes[target].Word(k);
                int flips = rnd.Next(0, 32);
                var used = new HashSet<int>();
                while (used.Count < flips) used.Add(rnd.Next(256));
                foreach (int b in used) w[b >> 4] ^= (ushort)(1 << (b & 15));
                var query = Hash256.FromWords(w);
                var got = new HashSet<int>(ix.Query(query, 31).Select(kv => kv.Key));
                var expected = Enumerable.Range(0, hashes.Count).Where(i => hashes[i].Distance(query) <= 31).ToList();
                Assert.True(expected.All(got.Contains), "nenhuma perda com " + flips + " bits trocados");
                Assert.True(got.Contains(target), "alvo encontrado");
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => ix.Query(hashes[0], 32), "garantia só até 31");
        }

        [Test]
        public static void FingerprintCacheRoundTripsEncryptedAndInvalidatesChanges()
        {
            using (var t = new TempDir())
            {
                string img = t.File("a.png");
                File.WriteAllBytes(img, SyntheticImages.Png(SyntheticImages.Render(61, 300, 200)));
                string cacheFile = t.File("cache\\fp.cache");
                var fp = ImageLoader.Fingerprint(img);
                var fi = new FileInfo(img);
                var c = FingerprintCache.Open(cacheFile);
                c.Put(fi.FullName, fi.Length, fi.LastWriteTimeUtc.Ticks, fp);
                c.Save();
                string onDisk = System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(cacheFile));
                Assert.False(onDisk.Contains(fp.Sha256.Substring(0, 16)), "hash não aparece em claro (DPAPI)");
                var c2 = FingerprintCache.Open(cacheFile);
                var got = c2.TryGet(fi.FullName, fi.Length, fi.LastWriteTimeUtc.Ticks);
                Assert.True(got != null, "entrada recuperada");
                Assert.Equal(fp.Pdq.ToHex(), got.Pdq.ToHex(), "PDQ preservado");
                Assert.Equal(fp.Variants[2][5].ToHex(), got.Variants[2][5].ToHex(), "variantes preservadas");
                Assert.True(c2.TryGet(fi.FullName, fi.Length + 1, fi.LastWriteTimeUtc.Ticks) == null, "arquivo alterado não usa cache");
                File.WriteAllBytes(cacheFile, new byte[] { 1, 2, 3 });
                Assert.Equal(0, FingerprintCache.Open(cacheFile).Count, "cache corrompido recomeça vazio");
            }
        }
    }

    public static class ProviderTests
    {
        private sealed class FakeClock : IClock { public DateTime Now = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc); public DateTime UtcNow { get { return Now; } } }

        [Test]
        public static void QuotaReservesCommitsAndResetsMonthly()
        {
            using (var t = new TempDir())
            {
                var clock = new FakeClock();
                var q = new QuotaManager(clock, t.File("q.dat"));
                q.SetPolicy("p", new QuotaPolicy { MonthlyLimit = 3, MaxPerMinute = 100 });
                QuotaReservation r; string why;
                Assert.True(q.TryReserve("p", 2, "k1", out r, out why), "reserva");
                Assert.Equal(1, q.Remaining("p"), "reservado conta como usado");
                q.Commit(r, true);
                Assert.Equal(2, q.Used("p"), "uso contabilizado");
                Assert.False(q.TryReserve("p", 1, "k1", out r, out why), "mesma chave de idempotência não repete");
                Assert.False(q.TryReserve("p", 2, "k2", out r, out why), "acima da cota");
                Assert.True(q.TryReserve("p", 1, "k3", out r, out why), "cabe 1");
                q.Release(r);
                Assert.Equal(1, q.Remaining("p"), "liberação devolve a reserva");
                var q2 = new QuotaManager(clock, t.File("q.dat"));
                q2.SetPolicy("p", new QuotaPolicy { MonthlyLimit = 3 });
                Assert.Equal(2, q2.Used("p"), "persistido (DPAPI)");
                clock.Now = clock.Now.AddDays(3); // January
                Assert.Equal(0, q2.Used("p"), "zera no mês seguinte");
            }
        }

        [Test]
        public static void QuotaBlocksSpendingRateAndOpensCircuit()
        {
            var clock = new FakeClock();
            var q = new QuotaManager(clock, null);
            QuotaReservation r; string why;
            Assert.False(q.TryReserve("sem-politica", 1, null, out r, out why), "sem política = bloqueado");
            q.SetPolicy("pago", new QuotaPolicy { MonthlyLimit = 0, CostPerUnitAboveFree = 0.02m, HardBudget = 0 });
            Assert.False(q.TryReserve("pago", 1, null, out r, out why), "orçamento zero impede cobrança");
            Assert.True(why.Contains("R$ 0"), "motivo explícito");
            q.SetPolicy("lento", new QuotaPolicy { MonthlyLimit = 100, MaxPerMinute = 2, FailuresToOpenCircuit = 2, CircuitOpenFor = TimeSpan.FromMinutes(5) });
            Assert.True(q.TryReserve("lento", 1, null, out r, out why), "1ª");
            q.Commit(r, false);
            Assert.True(q.TryReserve("lento", 1, null, out r, out why), "2ª");
            q.Commit(r, false);
            clock.Now = clock.Now.AddMinutes(2);
            Assert.False(q.TryReserve("lento", 1, null, out r, out why), "circuito aberto após 2 falhas");
            clock.Now = clock.Now.AddMinutes(6);
            Assert.True(q.TryReserve("lento", 1, null, out r, out why), "circuito fecha depois do intervalo");
            Assert.True(q.TryReserve("lento", 1, null, out r, out why), "2 no minuto");
            Assert.False(q.TryReserve("lento", 1, null, out r, out why), "limite por minuto");
            var d = QuotaManager.Backoff(10, TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(30), new Random(1));
            Assert.True(d <= TimeSpan.FromSeconds(30), "backoff limitado");
        }

        [Test]
        public static void RegistryOnlyRunsImplementedLocalProviders()
        {
            var reg = ProviderRegistry.Default;
            string why;
            Assert.True(reg.CanRunAutomatically("local-engine", out why), "motor local");
            Assert.True(reg.CanRunAutomatically("local-folder", out why), "pastas locais");
            foreach (var p in reg.All.Where(x => x.ProviderId != "local-engine" && x.ProviderId != "local-folder"))
            {
                Assert.False(reg.CanRunAutomatically(p.ProviderId, out why), p.ProviderId + " não pode rodar sozinho");
                Assert.False(p.ImplementedInThisBuild, p.ProviderId + " não se declara implementado");
            }
            Assert.True(reg.All.Where(p => p.RequiresExternalUpload).All(p => p.OperationalStatus != ProviderStatus.Available), "nada que envia imagem está disponível");
        }

        [Test]
        public static void NormalizesAndDeduplicatesUrls()
        {
            Assert.Equal("https://exemplo.test/a/b?x=1", UrlTools.Normalize(" HTTPS://Exemplo.TEST:443/a/b?x=1#frag "), "normaliza");
            Assert.True(UrlTools.Normalize("javascript:alert(1)") == null, "rejeita esquemas não http");
            var refs = new[]
            {
                new DiscoveredReference { PageUrl = "https://exemplo.test/p/1" },
                new DiscoveredReference { PageUrl = "https://EXEMPLO.test/p/1#c" },
                new DiscoveredReference { PageUrl = "https://exemplo.test/p/2" }
            };
            Assert.Equal(2, UrlTools.Dedupe(refs).Count, "duas páginas distintas");
        }
    }
    public static class ReferenceSearchTests
    {
        private static string Folder(TempDir t, out string reference)
        {
            var src = SyntheticImages.Textured(41, 800, 600);
            reference = t.File("ref.jpg");
            byte[] jpg = SyntheticImages.Jpeg(src, 90);
            File.WriteAllBytes(reference, jpg);
            File.WriteAllBytes(t.File("copia-exata.jpg"), jpg);
            File.WriteAllBytes(t.File("recodificada.png"), SyntheticImages.Png(src));
            File.WriteAllBytes(t.File("recorte-espelho.jpg"), SyntheticImages.Jpeg(SyntheticImages.Resize(SyntheticImages.Mirror(SyntheticImages.CropBorders(src, 0.15)), 0.6), 80));
            File.WriteAllBytes(t.File("outra.jpg"), SyntheticImages.Jpeg(SyntheticImages.Textured(999, 800, 600), 90));
            File.WriteAllBytes(t.File("lisa.png"), SyntheticImages.Png(SyntheticImages.Solid(Color.FromRgb(90, 140, 200), 320, 240)));
            return t.Path;
        }

        [Test]
        public static void DeepSearchFindsCopiesExplainsAndSeparatesUndecided()
        {
            using (var t = new TempDir())
            {
                string reference;
                string dir = Folder(t, out reference);
                bool truncated;
                var files = ImageComparer.ListImages(dir, new CompareOptions(), out truncated);
                var report = ReferenceSearch.Run(reference, files, new EngineOptions(), System.Threading.CancellationToken.None, null, 2);
                Assert.Equal(6, report.FilesScanned, "referência + 5 arquivos (a referência não é comparada consigo)");
                Assert.False(report.ReferenceLowInformation, "referência com textura");
                Assert.Equal(3, report.Hits.Count, "cópia exata, recodificada e recorte espelhado");
                Assert.Equal(MatchState.ExactBinaryMatch, report.Hits[0].Verdict.State, "a cópia exata vem primeiro");
                var crop = report.Hits.Single(h => h.Image.Path.EndsWith("recorte-espelho.jpg"));
                Assert.True(crop.Verdict.IsCopy && crop.Verdict.Positive.Count > 0, "recorte espelhado achado com evidência");
                Assert.True(crop.Verdict.Transforms.Any(x => x.StartsWith("espelhada")), "espelho explicado: " + string.Join("; ", crop.Verdict.Transforms));
                Assert.Equal(1, report.Undecided.Count, "imagem lisa vai para 'não dá para decidir', não para 'não é cópia'");
                Assert.True(report.Undecided[0].Image.Path.EndsWith("lisa.png"), "a lisa é a indecisa");
                Assert.Equal(1, report.Rejected, "outra cena rejeitada");
                Assert.Equal(VisualEngine.Version, report.AlgorithmVersion, "versão registrada");
            }
        }

        [Test]
        public static void FlatReferenceIsReportedAsLowInformation()
        {
            using (var t = new TempDir())
            {
                string reference = t.File("lisa-ref.png");
                File.WriteAllBytes(reference, SyntheticImages.Png(SyntheticImages.Solid(Color.FromRgb(200, 60, 60), 300, 200)));
                File.WriteAllBytes(t.File("lisa-copia.png"), File.ReadAllBytes(reference));
                bool truncated;
                var report = ReferenceSearch.Run(reference, ImageComparer.ListImages(t.Path, new CompareOptions(), out truncated), new EngineOptions(), System.Threading.CancellationToken.None, null, 1);
                Assert.True(report.ReferenceLowInformation, "referência lisa sinalizada");
                Assert.Equal(1, report.Hits.Count, "a cópia exata continua sendo achada");
                Assert.Equal(MatchState.ExactBinaryMatch, report.Hits[0].Verdict.State, "por SHA-256");
            }
        }

        [Test]
        public static void CancelledSearchThrowsAndUnreadableReferenceIsAFailure()
        {
            using (var t = new TempDir())
            {
                string reference;
                string dir = Folder(t, out reference);
                bool truncated;
                var files = ImageComparer.ListImages(dir, new CompareOptions(), out truncated);
                var cts = new System.Threading.CancellationTokenSource();
                cts.Cancel();
                Assert.Throws<OperationCanceledException>(() => ReferenceSearch.Run(reference, files, new EngineOptions(), cts.Token, null, 2), "cancelamento");
                string bad = t.File("quebrada.jpg");
                File.WriteAllBytes(bad, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 });
                var r = ReferenceSearch.Run(bad, files, new EngineOptions(), System.Threading.CancellationToken.None, null, 2);
                Assert.Equal(1, r.Failures.Count, "referência ilegível vira falha");
                Assert.Equal(0, r.Hits.Count, "sem resultados inventados");
            }
        }

        [Test]
        public static void EveryStateHasDistinctPlainText()
        {
            var titles = new HashSet<string>();
            foreach (MatchState s in Enum.GetValues(typeof(MatchState)))
            {
                Assert.True(titles.Add(VerdictText.Title(s)), "título repetido: " + s);
                Assert.True(VerdictText.Explain(s).Length > 10, "explicação: " + s);
            }
            Assert.Equal(0, VerdictText.Level(MatchState.HighConfidenceCopy), "forte");
            Assert.Equal(1, VerdictText.Level(MatchState.PossiblePartialCopy), "revisar");
            Assert.Equal(2, VerdictText.Level(MatchState.InsufficientInformation), "neutro");
        }

        [Test]
        public static void OrdersClosestVersionFirstAndUsesBrazilianNumbers()
        {
            var pdqOnly = new ReferenceHit { Image = new ImageFingerprint { Path = "b.jpg" }, Verdict = new MatchVerdict { State = MatchState.HighConfidenceCopy, PdqDistance = 6 } };
            var edited = new ReferenceHit { Image = new ImageFingerprint { Path = "a.jpg" }, Verdict = new MatchVerdict { State = MatchState.HighConfidenceCopy, PdqDistance = 20 } };
            edited.Verdict.Transforms.Add("espelhada");
            edited.Verdict.Transforms.Add("escala 0.83");
            var partial = new ReferenceHit { Image = new ImageFingerprint { Path = "c.jpg" }, Verdict = new MatchVerdict { State = MatchState.PossiblePartialCopy, PdqDistance = 3 } };
            var list = new List<ReferenceHit> { partial, edited, pdqOnly };
            list.Sort(ReferenceSearch.CompareHits);
            Assert.Equal("b.jpg", list[0].Image.Path, "quase idêntica antes da editada no mesmo estado");
            Assert.Equal("c.jpg", list[2].Image.Path, "cópia parcial por último");
            Assert.Equal("Alterações prováveis: espelhada, mudança de tamanho (fator 0,83).", VerdictText.Transforms(edited.Verdict), "vírgula decimal");
        }
    }
}