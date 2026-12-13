using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Privora.Core;
using Privora.Core.Imaging;

namespace Privora.Tests
{
    public static class StorageTests
    {
        private static AppData Sample()
        {
            var d = new AppData();
            var inc = new Incident { Title = "Perfil falso sintetico ZZQX", Platform = "RedeExemplo", Type = IncidentType.ImpersonationProfile, DiscoveredOn = new DateTime(2026, 11, 30) };
            inc.Links.Add("https://exemplo.invalid/perfil/123");
            inc.Timeline.Add(new TimelineEntry { Kind = TimelineKind.Communication, Text = "Contato com a plataforma" });
            inc.Requests.Add(new RemovalRequest { Channel = "Formulário", Protocol = "ABC-1", SubmittedOn = new DateTime(2026, 12, 1), DueOn = new DateTime(2026, 12, 5), Status = RequestStatus.Submitted });
            d.Incidents.Add(inc);
            d.Settings.OnboardingCompleted = true;
            return d;
        }

        [Test]
        public static void RoundTripPersistsAllFields()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                store.Save(Sample());
                var back = new SecureStore(t.Path).Load();
                Assert.Equal(1, back.Incidents.Count, "quantidade de incidentes");
                var inc = back.Incidents[0];
                Assert.Equal("Perfil falso sintetico ZZQX", inc.Title, "título");
                Assert.Equal(IncidentType.ImpersonationProfile, inc.Type, "tipo");
                Assert.Equal(new DateTime(2026, 11, 30), inc.DiscoveredOn.Value, "data");
                Assert.Equal("ABC-1", inc.Requests[0].Protocol, "protocolo");
                Assert.Equal(1, inc.Timeline.Count, "linha do tempo");
                Assert.True(back.Settings.OnboardingCompleted, "configuração");
            }
        }

        [Test]
        public static void FileOnDiskIsNotPlainText()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                store.Save(Sample());
                byte[] raw = File.ReadAllBytes(store.FilePath);
                string asText = Encoding.UTF8.GetString(raw) + Encoding.Unicode.GetString(raw);
                Assert.False(asText.Contains("ZZQX"), "título não pode aparecer em texto claro");
                Assert.False(asText.Contains("exemplo.invalid"), "link não pode aparecer em texto claro");
                Assert.False(File.Exists(store.FilePath + ".tmp"), "temporário removido");
            }
        }

        [Test]
        public static void MissingFileLoadsEmptyData()
        {
            using (var t = new TempDir())
            {
                var d = new SecureStore(t.File("nao-existe")).Load();
                Assert.Equal(0, d.Incidents.Count, "vazio");
                Assert.False(d.Settings.OnboardingCompleted, "onboarding pendente");
            }
        }

        [Test]
        public static void CorruptFileRaisesTypedErrorAndCanBeQuarantined()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                File.WriteAllBytes(store.FilePath, Encoding.ASCII.GetBytes("PRV1garbage-garbage"));
                var ex = Assert.Throws<StoreException>(delegate { store.Load(); }, "deve falhar");
                Assert.Equal(StoreErrorCode.Corrupted, ex.Code, "código");
                string moved = store.QuarantineCorruptFile();
                Assert.True(File.Exists(moved), "arquivo preservado em quarentena");
                Assert.False(store.Exists, "original movido");
            }
        }

        [Test]
        public static void UnknownFormatRaisesCorrupted()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                File.WriteAllText(store.FilePath, "{ \"json\": true }");
                var ex = Assert.Throws<StoreException>(delegate { store.Load(); }, "deve falhar");
                Assert.Equal(StoreErrorCode.Corrupted, ex.Code, "código");
            }
        }

        [Test]
        public static void WipeAllRemovesDataAndLogs()
        {
            using (var t = new TempDir())
            {
                string dir = t.File("dados");
                var store = new SecureStore(dir);
                store.Save(Sample());
                Directory.CreateDirectory(Path.Combine(dir, "logs"));
                File.WriteAllText(Path.Combine(dir, "logs", "privora.log"), "x");
                store.WipeAll();
                Assert.False(File.Exists(store.FilePath), "dados apagados");
                Assert.False(Directory.Exists(dir), "pasta vazia removida");
            }
        }

        [Test]
        public static void WipeAllAlsoRemovesQuarantinedCopies()
        {
            using (var t = new TempDir())
            {
                string dir = t.File("dados");
                var store = new SecureStore(dir);
                store.Save(Sample());
                string q = store.QuarantineCorruptFile();
                store.Save(Sample());
                Assert.True(File.Exists(q), "quarentena criada");
                store.WipeAll();
                Assert.False(File.Exists(q), "quarentena apagada");
                Assert.False(Directory.Exists(dir), "pasta removida");
            }
        }

        [Test]
        public static void DataDirOverrideRequiresTestMode()
        {
            string oldDir = Environment.GetEnvironmentVariable(AppPaths.DataDirEnv);
            string oldMode = Environment.GetEnvironmentVariable(AppPaths.TestModeEnv);
            try
            {
                string fake = Path.Combine(Path.GetTempPath(), "privora-override-x");
                Environment.SetEnvironmentVariable(AppPaths.DataDirEnv, fake);
                Environment.SetEnvironmentVariable(AppPaths.TestModeEnv, null);
                Assert.True(AppPaths.DataDir.EndsWith("\\" + AppPaths.DataFolderName), "sem modo de teste usa a pasta padrão");
                Environment.SetEnvironmentVariable(AppPaths.TestModeEnv, "1");
                Assert.Equal(Path.GetFullPath(fake), AppPaths.DataDir, "modo de teste aceita a pasta");
            }
            finally
            {
                Environment.SetEnvironmentVariable(AppPaths.DataDirEnv, oldDir);
                Environment.SetEnvironmentVariable(AppPaths.TestModeEnv, oldMode);
            }
        }

        [Test]
        public static void NormalizeRepairsNulls()
        {
            var d = new AppData { Settings = null, Incidents = null };
            d.Normalize();
            Assert.True(d.Settings != null && d.Incidents != null, "listas criadas");
            var inc = new Incident { Links = null, Requests = null, Timeline = null, Evidence = null, Title = null };
            d.Incidents.Add(inc);
            d.Incidents.Add(null);
            d.Normalize();
            Assert.Equal(1, d.Incidents.Count, "nulos removidos");
            Assert.True(inc.Links != null && inc.Requests != null && inc.Title == "", "campos reparados");
        }
    }

    public static class DeadlineTests
    {
        [Test]
        public static void ClassifiesOverdueTodayUpcomingAndIgnoresClosed()
        {
            var d = new AppData();
            var inc = new Incident { Title = "x" };
            var today = new DateTime(2026, 12, 11);
            inc.Requests.Add(new RemovalRequest { Channel = "a", DueOn = today.AddDays(-2), Status = RequestStatus.Submitted });
            inc.Requests.Add(new RemovalRequest { Channel = "b", DueOn = today, Status = RequestStatus.Acknowledged });
            inc.Requests.Add(new RemovalRequest { Channel = "c", DueOn = today.AddDays(3), Status = RequestStatus.Submitted });
            inc.Requests.Add(new RemovalRequest { Channel = "d", DueOn = today.AddDays(30), Status = RequestStatus.Submitted });
            inc.Requests.Add(new RemovalRequest { Channel = "e", DueOn = today.AddDays(-9), Status = RequestStatus.Removed });
            inc.Requests.Add(new RemovalRequest { Channel = "f", DueOn = null, Status = RequestStatus.Submitted });
            d.Incidents.Add(inc);
            var list = Deadlines.Compute(d, today, 7);
            Assert.Equal(4, list.Count, "apenas pendentes com prazo");
            Assert.Equal(DeadlineState.Overdue, list[0].State, "vencido primeiro");
            Assert.Equal("Vencido há 2 dias", Deadlines.Describe(list[0]), "descrição");
            Assert.Equal(DeadlineState.DueToday, list[1].State, "hoje");
            Assert.Equal(DeadlineState.Upcoming, list[2].State, "próximo");
            Assert.Equal(DeadlineState.Later, list[3].State, "depois");
        }

        [Test]
        public static void ClosedOrResolvedCasesDoNotRaiseAlertsAndAreCounted()
        {
            // Regressão: caso encerrado continuava com alerta de prazo pendente sem explicação.
            var today = new DateTime(2026, 12, 11);
            var d = new AppData();
            foreach (var st in new[] { IncidentStatus.Open, IncidentStatus.Closed, IncidentStatus.Resolved })
            {
                var inc = new Incident { Title = st.ToString(), Status = st };
                inc.Requests.Add(new RemovalRequest { Channel = "x", DueOn = today.AddDays(-1), Status = RequestStatus.Submitted });
                d.Incidents.Add(inc);
            }
            var list = Deadlines.Compute(d, today, 7);
            Assert.Equal(1, list.Count, "apenas o caso aberto gera alerta");
            Assert.Equal(IncidentStatus.Open, list[0].Incident.Status, "caso aberto");
            Assert.Equal(2, Deadlines.PausedByClosedCases(d), "pendências pausadas contadas para explicar ao usuário");
            d.Incidents[1].Status = IncidentStatus.InProgress; // reabrir
            Assert.Equal(2, Deadlines.Compute(d, today, 7).Count, "reabrir volta a alertar");
        }
    }

    public static class EvidenceTests
    {
        [Test]
        public static void RegistersKnownSha256WithoutCopying()
        {
            using (var t = new TempDir())
            {
                string f = t.File("prova.txt");
                File.WriteAllText(f, "abc", new UTF8Encoding(false));
                var e = EvidenceService.Register(f, "nota");
                Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", e.Sha256, "SHA-256 de 'abc'");
                Assert.Equal(3L, e.SizeBytes, "tamanho");
                Assert.Equal(1, Directory.GetFiles(t.Path).Length, "nenhuma cópia criada");
                Assert.Equal(EvidenceService.VerifyResult.Matches, EvidenceService.Verify(e), "confere");
                File.WriteAllText(f, "abd");
                Assert.Equal(EvidenceService.VerifyResult.Changed, EvidenceService.Verify(e), "alterado");
                File.Delete(f);
                Assert.Equal(EvidenceService.VerifyResult.Missing, EvidenceService.Verify(e), "ausente");
            }
        }

        [Test]
        public static void MissingEvidenceFileThrows()
        {
            Assert.Throws<FileNotFoundException>(delegate { EvidenceService.Register(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".x"), null); }, "arquivo inexistente");
        }
    }

    public static class ReportTests
    {
        [Test]
        public static void HtmlEscapesInjectedMarkupAndHasNoLinks()
        {
            var inc = new Incident { Title = "<script>alert(1)</script>", Description = "linha1\nlinha2 & \"aspas\"" };
            inc.Links.Add("javascript:alert('x')");
            inc.Evidence.Add(new EvidenceRef { FileName = "<img src=x onerror=1>.png", Sha256 = "00" });
            string html = ReportExporter.Html(inc, new DateTime(2026, 12, 11, 10, 0, 0));
            Assert.False(html.Contains("<script>"), "script escapado");
            Assert.False(html.Contains("<img"), "img escapado");
            Assert.False(html.Contains("<a "), "nenhum link clicável");
            Assert.True(html.Contains("&lt;script&gt;"), "texto preservado");
            Assert.True(html.Contains("linha1<br>linha2 &amp; &quot;aspas&quot;"), "quebras e entidades");
            Assert.True(html.Contains("Content-Security-Policy"), "CSP restritiva");
        }

        [Test]
        public static void JsonExportOmitsLocalPathsAndIds()
        {
            var inc = new Incident { Title = "Teste JSON" };
            inc.Evidence.Add(new EvidenceRef { FileName = "captura.png", FullPath = @"C:\Users\PessoaSintetica\Desktop\captura.png", Sha256 = "ab" });
            string json = ReportExporter.Json(inc);
            Assert.True(json.Contains("Teste JSON") && json.Contains("captura.png"), "conteúdo exportado");
            Assert.False(json.Contains("PessoaSintetica") || json.Contains("\\\\Users"), "caminho local omitido");
            Assert.False(json.Contains(inc.Id), "id interno omitido");
            Assert.Equal(@"C:\Users\PessoaSintetica\Desktop\captura.png", inc.Evidence[0].FullPath, "original intacto");
        }

        [Test]
        public static void WriteFileReplacesAndLeavesNoTemp()
        {
            using (var t = new TempDir())
            {
                string f = t.File("r.html");
                ReportExporter.WriteFile(f, "um");
                ReportExporter.WriteFile(f, "dois");
                Assert.Equal("dois", File.ReadAllText(f), "conteúdo substituído");
                Assert.False(File.Exists(f + ".tmp"), "sem temporário");
            }
        }

        [Test]
        public static void WriteFileNeverTouchesNeighborTmpFile()
        {
            // Regressão: a versão anterior usava "<arquivo>.tmp" fixo e apagava um arquivo vizinho preexistente.
            using (var t = new TempDir())
            {
                string f = t.File("relatorio.html");
                string neighbor = f + ".tmp";
                File.WriteAllText(neighbor, "arquivo da pessoa, não é do Privora");
                ReportExporter.WriteFile(f, "um");
                ReportExporter.WriteFile(f, "dois");
                Assert.True(File.Exists(neighbor), "vizinho preservado");
                Assert.Equal("arquivo da pessoa, não é do Privora", File.ReadAllText(neighbor), "vizinho intacto");
                Assert.Equal("dois", File.ReadAllText(f), "relatório gravado");
                Assert.Equal(2, Directory.GetFiles(t.Path).Length, "nenhum temporário do Privora deixado");
            }
        }
    }

    public static class LimitTests
    {
        [Test]
        public static void TitleOver200IsRejectedWithClearMessageNotTruncated()
        {
            Assert.True(Limits.ValidateTitle(new string('a', 200)) == null, "200 aceito");
            string msg = Limits.ValidateTitle(new string('a', 220));
            Assert.True(msg != null && msg.Contains("220") && msg.Contains("200"), "220 recusado com explicação: " + msg);
            Assert.True(Limits.ValidateTitle("   ") != null, "vazio recusado");
        }
    }

    public static class TemplateTests
    {
        [Test]
        public static void Art21IncludesLegalBasisLinksAndWarnings()
        {
            var inc = new Incident { Title = "x", Platform = "Provedor Exemplo", DiscoveredOn = new DateTime(2026, 12, 1), Type = IncidentType.IntimateImageNonConsensual };
            inc.Links.Add("https://exemplo.invalid/a");
            inc.Links.Add("https://exemplo.invalid/b");
            var r = NoticeTemplates.Render(NoticeTemplates.Art21, inc, new NoticeInputs { RequesterName = "Pessoa Sintética" }, new DateTime(2026, 12, 11));
            Assert.True(r.Body.Contains("art. 21 da Lei nº 12.965/2014"), "base legal");
            Assert.True(r.Body.Contains("- https://exemplo.invalid/a") && r.Body.Contains("- https://exemplo.invalid/b"), "links");
            Assert.True(r.Body.Contains("Pessoa Sintética") && r.Body.Contains("Provedor Exemplo"), "dados preenchidos");
            Assert.True(r.Body.Contains("01/12/2026") && r.Body.Contains("11/12/2026"), "datas");
            Assert.True(r.Body.Contains("[SEU E-MAIL DE CONTATO]"), "lacuna visível quando não informado");
            Assert.True(r.Warnings.Any(delegate(string w) { return w.Contains("garante"); }), "aviso de não garantia");
            Assert.True(r.Warnings.Any(delegate(string w) { return w.Contains("Nunca anexe"); }), "aviso sobre material íntimo");
        }

        [Test]
        public static void AllTemplatesRenderAndUnknownThrows()
        {
            var inc = new Incident();
            foreach (var t in NoticeTemplates.All)
            {
                var r = NoticeTemplates.Render(t.Id, inc, null, DateTime.Today);
                Assert.True(r.Body.Length > 50 && !string.IsNullOrEmpty(r.Subject), "modelo " + t.Id);
            }
            Assert.Throws<ArgumentException>(delegate { NoticeTemplates.Render("inexistente", inc, null, DateTime.Today); }, "desconhecido");
        }

        [Test]
        public static void FollowUpUsesLatestSubmittedRequest()
        {
            var inc = new Incident();
            inc.Requests.Add(new RemovalRequest { SubmittedOn = new DateTime(2026, 11, 1), Protocol = "OLD" });
            inc.Requests.Add(new RemovalRequest { SubmittedOn = new DateTime(2026, 11, 20), Protocol = "NEW" });
            var r = NoticeTemplates.Render(NoticeTemplates.FollowUp, inc, null, DateTime.Today);
            Assert.True(r.Body.Contains("NEW") && r.Body.Contains("20/11/2026"), "pedido mais recente");
        }
    }

    public static class CatalogTests
    {
        [Test]
        public static void EveryEntryIsCompleteAndHttps()
        {
            foreach (var e in ResourceCatalog.Entries)
            {
                Assert.True(!string.IsNullOrEmpty(e.Name) && !string.IsNullOrEmpty(e.Description) && !string.IsNullOrEmpty(e.WhatItReceives) && !string.IsNullOrEmpty(e.VerifiedOn), "campos de " + e.Id);
                Assert.True(e.Url != null || e.Phone != null, "contato de " + e.Id);
                if (e.Url != null) Assert.True(ResourceCatalog.IsAllowedUrl(e.Url), "URL permitida " + e.Id);
            }
            Assert.Equal(ResourceCatalog.Entries.Count, ResourceCatalog.Entries.Select(delegate(ResourceEntry e) { return e.Id; }).Distinct().Count(), "ids únicos");
        }

        [Test]
        public static void RejectsUrlsOutsideCatalog()
        {
            Assert.False(ResourceCatalog.IsAllowedUrl("https://exemplo.invalid/"), "fora do catálogo");
            Assert.False(ResourceCatalog.IsAllowedUrl("http://stopncii.org/"), "http");
            Assert.False(ResourceCatalog.IsAllowedUrl("file:///C:/Windows/notepad.exe"), "file");
        }

        [Test]
        public static void NoIntegrationClaimsAutomaticAccess()
        {
            foreach (var i in IntegrationStatus.All)
                Assert.True(i.Mode != IntegrationMode.LocalOnly || i.Name.Contains("Comparação"), "somente a comparação é local: " + i.Name);
        }
    }

    public static class PdqTests
    {
        [Test]
        public static void WindowSizeMatchesReferenceFormula()
        {
            Assert.Equal(8, Pdq.WindowSize(1024, 64), "1024");
            Assert.Equal(4, Pdq.WindowSize(512, 64), "512");
            Assert.Equal(1, Pdq.WindowSize(100, 64), "100");
            Assert.Equal(2, Pdq.WindowSize(129, 64), "129");
        }

        [Test]
        public static void Box1DEqualsClippedMean()
        {
            var rnd = new Random(7);
            foreach (int len in new[] { 5, 9, 64, 101 })
                foreach (int w in new[] { 1, 2, 3, 4, 8 })
                {
                    if (w > len) continue;
                    var inv = new float[len];
                    for (int i = 0; i < len; i++) inv[i] = (float)rnd.NextDouble() * 255f;
                    var outv = new float[len];
                    Pdq.Box1D(inv, outv, 0, len, 1, w);
                    int half = (w + 2) / 2;
                    for (int i = 0; i < len; i++)
                    {
                        int lo = Math.Max(0, i - (w - half)), hi = Math.Min(len - 1, i + half - 1);
                        double s = 0; for (int k = lo; k <= hi; k++) s += inv[k];
                        double mean = s / (hi - lo + 1);
                        Assert.True(Math.Abs(mean - outv[i]) < 1e-2, "len=" + len + " w=" + w + " i=" + i);
                    }
                }
        }

        [Test]
        public static void HexRoundTrip()
        {
            var h = new Hash256();
            h.SetBit(0); h.SetBit(17); h.SetBit(255);
            var back = Hash256.FromHex(h.ToHex());
            Assert.Equal(0, h.Distance(back), "ida e volta");
            Assert.Equal(3, back.BitCount(), "bits");
            Assert.Equal(64, h.ToHex().Length, "64 hex");
        }

        [Test]
        public static void TooSmallImageHasZeroQuality()
        {
            var r = Pdq.FromLuma(new float[16], 4, 4);
            Assert.Equal(0, r.Quality, "qualidade");
            Assert.Equal(0, r.Hash.BitCount(), "hash vazio");
        }

        [Test]
        public static void HashIsBalancedAndDeterministic()
        {
            var src = SyntheticImages.Render(11, 640, 480);
            float[] l; int rows, cols;
            ImageLoader.ToLuma(src, out l, out rows, out cols);
            var a = Pdq.FromLuma(l, rows, cols);
            var b = Pdq.FromLuma(l, rows, cols);
            Assert.Equal(0, a.Hash.Distance(b.Hash), "determinístico");
            Assert.True(a.Hash.BitCount() >= 120 && a.Hash.BitCount() <= 128, "aproximadamente metade dos bits (mediana): " + a.Hash.BitCount());
            Assert.True(a.Quality >= Pdq.MinQuality, "qualidade suficiente: " + a.Quality);
        }

        private static ImageFingerprint FromBytes(byte[] bytes, TempDir t, string name)
        {
            string f = t.File(name);
            File.WriteAllBytes(f, bytes);
            return ImageLoader.Fingerprint(f);
        }

        [Test]
        public static void VariantsMatchAndDistinctImagesDoNot()
        {
            using (var t = new TempDir())
            {
                var original = SyntheticImages.Render(42, 800, 600);
                var a = FromBytes(SyntheticImages.Png(original), t, "a.png");
                var resized = FromBytes(SyntheticImages.Jpeg(SyntheticImages.Resize(original, 0.5), 80), t, "a_small.jpg");
                var brighter = FromBytes(SyntheticImages.Png(SyntheticImages.Brighten(original, 25)), t, "a_bright.png");
                var lowq = FromBytes(SyntheticImages.Jpeg(original, 40), t, "a_q40.jpg");
                Assert.True(a.Error == null, "decodifica");
                int d1 = a.Pdq.Distance(resized.Pdq), d2 = a.Pdq.Distance(brighter.Pdq), d3 = a.Pdq.Distance(lowq.Pdq);
                Console.WriteLine("      PDQ variantes: redim+jpeg=" + d1 + " brilho=" + d2 + " jpeg40=" + d3);
                Assert.True(d1 <= Pdq.MatchThreshold, "redimensionada+JPEG: " + d1);
                Assert.True(d2 <= Pdq.MatchThreshold, "brilho: " + d2);
                Assert.True(d3 <= Pdq.MatchThreshold, "JPEG q40: " + d3);
                int minDistinct = int.MaxValue;
                for (int s = 100; s < 110; s++)
                {
                    var other = FromBytes(SyntheticImages.Png(SyntheticImages.Render(s, 800, 600)), t, "o" + s + ".png");
                    minDistinct = Math.Min(minDistinct, a.Pdq.Distance(other.Pdq));
                }
                Console.WriteLine("      PDQ menor distância entre imagens distintas: " + minDistinct);
                Assert.True(minDistinct > Pdq.MatchThreshold, "distintas acima do limiar: " + minDistinct);
                Assert.True(DHash.Distance(a.DHash, resized.DHash) <= 8, "dHash variante");
            }
        }

        [Test]
        public static void PerformanceAtLeastFiveImagesPerSecond()
        {
            using (var t = new TempDir())
            {
                for (int i = 0; i < 10; i++) File.WriteAllBytes(t.File("p" + i + ".jpg"), SyntheticImages.Jpeg(SyntheticImages.Render(200 + i, 1024, 768), 85));
                var sw = System.Diagnostics.Stopwatch.StartNew();
                foreach (var f in Directory.GetFiles(t.Path)) Assert.True(ImageLoader.Fingerprint(f).Error == null, "ok");
                double perSec = 10 / sw.Elapsed.TotalSeconds;
                Console.WriteLine("      Desempenho: " + perSec.ToString("F1") + " imagens/s (1024x768, 1 thread)");
                Assert.True(perSec >= 5, "≥ 5 img/s: " + perSec);
            }
        }
    }

    public static class ComparerTests
    {
        [Test]
        public static void GroupsIdenticalAndSimilarAndReportsFailures()
        {
            using (var t = new TempDir())
            {
                var a = SyntheticImages.Render(1, 640, 480);
                File.WriteAllBytes(t.File("a.png"), SyntheticImages.Png(a));
                File.Copy(t.File("a.png"), t.File("a_copia.png"));
                Directory.CreateDirectory(t.File("sub"));
                File.WriteAllBytes(Path.Combine(t.File("sub"), "a_menor.jpg"), SyntheticImages.Jpeg(SyntheticImages.Resize(a, 0.6), 85));
                File.WriteAllBytes(t.File("b.png"), SyntheticImages.Png(SyntheticImages.Render(2, 640, 480)));
                File.WriteAllBytes(t.File("c.png"), SyntheticImages.Png(SyntheticImages.Render(3, 640, 480)));
                File.WriteAllText(t.File("quebrada.jpg"), "isto não é uma imagem");
                File.WriteAllText(t.File("notas.txt"), "ignorado");

                var opt = new CompareOptions();
                bool truncated;
                var files = ImageComparer.ListImages(t.Path, opt, out truncated);
                Assert.Equal(6, files.Count, "apenas extensões de imagem, recursivo");
                var prints = files.Select(ImageLoader.Fingerprint).ToList();
                var report = ImageComparer.FindGroups(prints, opt, CancellationToken.None);
                Assert.Equal(1, report.FilesFailed, "uma falha");
                Assert.Equal(1, report.Groups.Count, "um grupo");
                var g = report.Groups[0];
                Assert.Equal(3, g.Members.Count, "a, cópia e menor");
                Assert.Equal(2, g.Members.Count(delegate(MatchMember m) { return m.Kind == MatchKind.Identical; }), "dois idênticos (inclui o primeiro)");
                Assert.Equal(1, g.Members.Count(delegate(MatchMember m) { return m.Kind == MatchKind.Similar; }), "um semelhante");
            }
        }

        [Test]
        public static void ReferenceModeFindsOnlyMatches()
        {
            using (var t = new TempDir())
            {
                var a = SyntheticImages.Render(5, 500, 500);
                File.WriteAllBytes(t.File("ref.png"), SyntheticImages.Png(a));
                File.WriteAllBytes(t.File("x1.jpg"), SyntheticImages.Jpeg(a, 70));
                File.WriteAllBytes(t.File("x2.png"), SyntheticImages.Png(SyntheticImages.Render(6, 500, 500)));
                var refs = new[] { ImageLoader.Fingerprint(t.File("ref.png")) };
                var cands = new[] { t.File("ref.png"), t.File("x1.jpg"), t.File("x2.png") }.Select(ImageLoader.Fingerprint).ToList();
                var report = ImageComparer.MatchReferences(refs, cands, new CompareOptions(), CancellationToken.None);
                Assert.Equal(1, report.Groups.Count, "um grupo");
                Assert.Equal(2, report.Groups[0].Members.Count, "referência + x1");
                Assert.True(report.Groups[0].Members[1].Image.Path.EndsWith("x1.jpg"), "x1");
            }
        }

        [Test]
        public static void CancellationStopsComparison()
        {
            var prints = Enumerable.Range(0, 3).Select(delegate(int i) { return new ImageFingerprint { Path = "p" + i, Sha256 = "s" + i, Pdq = new Hash256() }; }).ToList();
            var cts = new CancellationTokenSource();
            cts.Cancel();
            Assert.Throws<OperationCanceledException>(delegate { ImageComparer.FindGroups(prints, new CompareOptions(), cts.Token); }, "cancelado");
        }
    }

    public static class WebSearchTests
    {
        private static byte[] JpegWithMetadata(System.Windows.Media.Imaging.BitmapSource src, ushort orientation)
        {
            var meta = new System.Windows.Media.Imaging.BitmapMetadata("jpg");
            meta.SetQuery("/app1/ifd/{ushort=271}", "CameraSinteticaZZ");
            meta.SetQuery("/app1/ifd/{ushort=274}", orientation);
            meta.SetQuery("/app1/ifd/gps/{ushort=1}", "S");
            meta.SetQuery("/app1/ifd/exif/{ushort=36867}", "2026:01:02 03:04:05");
            var enc = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 90 };
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(src, null, meta, null));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        [Test]
        public static void CleanCopyRemovesLocationCameraAndDateButKeepsPicture()
        {
            using (var t = new TempDir())
            {
                var src = SyntheticImages.Render(77, 640, 480);
                string original = t.File("foto.jpg");
                File.WriteAllBytes(original, JpegWithMetadata(src, 1));
                var before = PhotoPrep.Inspect(original);
                Assert.True(before.HasLocation && before.HasCamera && before.HasDateTaken, "metadados sintéticos detectados");
                Assert.True(Encoding.ASCII.GetString(File.ReadAllBytes(original)).Contains("CameraSinteticaZZ"), "original contém a marca");

                string clean = PhotoPrep.CreateCleanCopy(original, t.File("limpa"));
                var after = PhotoPrep.Inspect(clean);
                Assert.False(after.HasHiddenData, "cópia sem localização, câmera e data");
                Assert.False(Encoding.ASCII.GetString(File.ReadAllBytes(clean)).Contains("CameraSinteticaZZ"), "marca removida dos bytes");
                Assert.Equal(640, after.Width, "largura mantida");
                Assert.True(File.Exists(original), "original intacto");
                int d = ImageLoader.Fingerprint(original).Pdq.Distance(ImageLoader.Fingerprint(clean).Pdq);
                Assert.True(d <= 8, "mesma imagem visualmente (PDQ " + d + ")");
            }
        }

        [Test]
        public static void CleanCopyAppliesOrientation()
        {
            using (var t = new TempDir())
            {
                string original = t.File("girada.jpg");
                File.WriteAllBytes(original, JpegWithMetadata(SyntheticImages.Render(78, 200, 100), 6));
                Assert.Equal(6, PhotoPrep.Inspect(original).Orientation, "orientação lida");
                var after = PhotoPrep.Inspect(PhotoPrep.CreateCleanCopy(original, t.File("limpa")));
                Assert.True(after.Width == 100 && after.Height == 200, "cópia em pé: " + after.Width + "x" + after.Height);
                Assert.Equal(1, after.Orientation, "sem marca de orientação");
            }
        }

        [Test]
        public static void XmpOrPngTextOnlyIsStillReportedAsHiddenData()
        {
            using (var t = new TempDir())
            {
                var src = SyntheticImages.Render(79, 320, 240);
                var jm = new BitmapMetadata("jpg");
                jm.SetQuery("/xmp/xmp:CreatorTool", "FerramentaSinteticaZZ");
                var je = new JpegBitmapEncoder();
                je.Frames.Add(BitmapFrame.Create(src, null, jm, null));
                string jpg = t.File("so-xmp.jpg");
                using (var fs = File.Create(jpg)) je.Save(fs);
                var ji = PhotoPrep.Inspect(jpg);
                Assert.True(!ji.HasLocation && !ji.HasCamera && ji.HasOtherMetadata && ji.HasHiddenData, "XMP sem EXIF deve ser avisado");

                var pm = new BitmapMetadata("png");
                pm.SetQuery("/tEXt/{str=Author}", "Autor Sintetico ZZ");
                var pe = new PngBitmapEncoder();
                pe.Frames.Add(BitmapFrame.Create(src, null, pm, null));
                string png = t.File("texto.png");
                using (var fs = File.Create(png)) pe.Save(fs);
                Assert.True(PhotoPrep.Inspect(png).HasOtherMetadata, "texto em PNG deve ser avisado");

                var clean = PhotoPrep.Inspect(PhotoPrep.CreateCleanCopy(png, t.File("limpa")));
                Assert.False(clean.HasHiddenData, "cópia limpa sem nenhum bloco de metadados");
            }
        }

        [Test]
        public static void DeleteSessionRefusesPathsOutsidePrivoraTempFolder()
        {
            using (var t = new TempDir())
            {
                string outside = t.File("nao-apagar");
                Directory.CreateDirectory(outside);
                Assert.False(PhotoPrep.DeleteSession(outside), "fora da pasta do Privora deve ser recusado");
                Assert.True(Directory.Exists(outside), "pasta alheia intacta");
                Assert.False(PhotoPrep.DeleteSession(PhotoPrep.WorkDir), "a raiz não é uma sessão");
                Assert.False(PhotoPrep.DeleteSession(Path.Combine(PhotoPrep.WorkDir, "..", "fora")), "subir de pasta é recusado");
            }
            string session = PhotoPrep.NewSessionDir();
            Directory.CreateDirectory(session);
            File.WriteAllBytes(Path.Combine(session, PhotoPrep.CleanFileName), new byte[] { 1, 2, 3 });
            Assert.True(PhotoPrep.DeleteSession(session) && !Directory.Exists(session), "sessão própria apagada");
        }

        [Test]
        public static void EnginesAreOfficialHttpsPagesWithoutUploadEndpoints()
        {
            Assert.True(ReverseSearchCatalog.Engines.Count >= 4, "Google, Bing, TinEye e Yandex");
            Assert.True(ReverseSearchCatalog.Find("google") != null, "Google presente");
            foreach (var e in ReverseSearchCatalog.Engines)
            {
                Assert.True(e.Url.StartsWith("https://") && ResourceCatalog.IsAllowedUrl(e.Url), "https e no catálogo: " + e.Url);
                Assert.False(e.Url.Contains("?") || e.Url.ToLowerInvariant().Contains("upload"), "sem envio por URL: " + e.Url);
                Assert.True(e.HowTo.Length > 0 && e.Privacy.Length > 0 && e.Source.Length > 0 && e.VerifiedOn.Length == 10, "documentado: " + e.Id);
            }
            Assert.True(ReverseSearchCatalog.Limits.Contains("não prova"), "não promete encontrar");
            Assert.False(ResourceCatalog.IsAllowedUrl("https://lens.google.com/uploadbyurl?url=x"), "endpoint não documentado bloqueado");
        }
    }

    /// <summary>
    /// Regressões reproduzidas: recorte de 5% por borda, rotação de 90° e espelhamento tinham 0/12 acertos;
    /// cinco imagens de cor lisa davam 10/10 pares falsamente semelhantes, até no modo rigoroso.
    /// </summary>
    public static class RobustnessTests
    {
        private const int Count = 12;

        private static ImageFingerprint Save(TempDir t, string name, byte[] bytes)
        {
            string f = t.File(name);
            File.WriteAllBytes(f, bytes);
            var fp = ImageLoader.Fingerprint(f);
            Assert.True(fp.Error == null, "decodifica " + name);
            return fp;
        }

        private static System.Collections.Generic.List<ImageFingerprint[]> BuildSet(TempDir t)
        {
            var set = new System.Collections.Generic.List<ImageFingerprint[]>();
            for (int i = 0; i < Count; i++)
            {
                var src = SyntheticImages.Render(300 + i, 800, 600);
                set.Add(new[]
                {
                    Save(t, i + "_orig.png", SyntheticImages.Png(src)),
                    Save(t, i + "_crop5.jpg", SyntheticImages.Jpeg(SyntheticImages.CropBorders(src, 0.05), 85)),
                    Save(t, i + "_rot90.jpg", SyntheticImages.Jpeg(SyntheticImages.Rotate(src, 90), 85)),
                    Save(t, i + "_mirror.jpg", SyntheticImages.Jpeg(SyntheticImages.Mirror(src), 85)),
                });
            }
            return set;
        }

        [Test]
        public static void CropRotationAndMirrorAreFoundWithExplainedConfidence()
        {
            using (var t = new TempDir())
            {
                var set = BuildSet(t);
                var opt = new CompareOptions();
                string[] names = { "", "recorte 5%/borda", "rotação 90°", "espelhamento" };
                for (int v = 1; v <= 3; v++)
                {
                    int found = 0, worst = 0;
                    for (int i = 0; i < Count; i++)
                    {
                        var r = ImageComparer.Compare(set[i][0], set[i][v], opt);
                        if (r.IsMatch) found++;
                        worst = Math.Max(worst, r.Distance);
                        if (r.IsMatch) Assert.True(r.Confidence != MatchConfidence.Exact, "não é cópia exata");
                    }
                    Console.WriteLine("      " + names[v] + ": " + found + "/" + Count + " (pior distância " + worst + ")");
                    Assert.True(found >= Count - 1, names[v] + " encontrados: " + found + "/" + Count);
                }
                var rot = ImageComparer.Compare(set[0][0], set[0][2], opt);
                var m = new MatchMember { Confidence = rot.Confidence, Transform = rot.Transform, PdqDistance = rot.Distance };
                Assert.True(MatchExplain.Title(m).Contains("girada") && MatchExplain.Detail(m).Contains("confira"), "explicação: " + MatchExplain.Title(m));
            }
        }

        [Test]
        public static void TransformsDoNotMergeDistinctImages()
        {
            using (var t = new TempDir())
            {
                var set = BuildSet(t);
                var all = set.SelectMany(delegate(ImageFingerprint[] a) { return a; }).ToList();
                var opt = new CompareOptions();
                // menor distância entre imagens de seeds diferentes, considerando todas as variantes testadas
                int minCross = int.MaxValue;
                for (int i = 0; i < all.Count; i++)
                    for (int j = i + 1; j < all.Count; j++)
                    {
                        if (i / 4 == j / 4) continue;
                        var r = ImageComparer.Compare(all[i], all[j], opt);
                        Assert.False(r.IsMatch, "falso positivo entre " + Path.GetFileName(all[i].Path) + " e " + Path.GetFileName(all[j].Path) + " (" + r.Distance + ")");
                        minCross = Math.Min(minCross, r.Distance);
                    }
                Console.WriteLine("      menor distância entre imagens diferentes (com variantes): " + minCross + " (limiar transformações " + opt.EffectiveTransformThreshold + ")");
                var report = ImageComparer.FindGroups(all, opt, CancellationToken.None);
                Assert.Equal(Count, report.Groups.Count, "um grupo por imagem original");
                foreach (var g in report.Groups)
                {
                    string prefix = Path.GetFileName(g.Members[0].Image.Path).Split('_')[0];
                    Assert.True(g.Members.All(delegate(MatchMember mm) { return Path.GetFileName(mm.Image.Path).Split('_')[0] == prefix; }), "grupo homogêneo " + prefix);
                }
            }
        }

        [Test]
        public static void FlatColorImagesAreNeverFalselySimilar()
        {
            using (var t = new TempDir())
            {
                var colors = new[] { Colors.Red, Colors.Blue, Colors.White, Colors.Black, Color.FromRgb(120, 130, 140) };
                var prints = new System.Collections.Generic.List<ImageFingerprint>();
                for (int i = 0; i < colors.Length; i++)
                    prints.Add(Save(t, "lisa" + i + ".png", SyntheticImages.Png(SyntheticImages.Solid(colors[i], 400, 300))));
                foreach (int threshold in new[] { 20, 31, 45 })
                {
                    var opt = new CompareOptions { PdqThreshold = threshold };
                    int pairs = 0;
                    for (int i = 0; i < prints.Count; i++)
                        for (int j = i + 1; j < prints.Count; j++)
                            if (ImageComparer.Compare(prints[i], prints[j], opt).IsMatch) pairs++;
                    Assert.Equal(0, pairs, "pares falsos com limiar " + threshold);
                    var rep = ImageComparer.FindGroups(prints, opt, CancellationToken.None);
                    Assert.Equal(0, rep.Groups.Count, "nenhum grupo com limiar " + threshold);
                    Assert.Equal(5, rep.LowInformation.Count, "todas marcadas como pouca informação");
                }
                // cópia exata de imagem lisa continua sendo encontrada
                File.Copy(t.File("lisa0.png"), t.File("lisa0_copia.png"));
                prints.Add(ImageLoader.Fingerprint(t.File("lisa0_copia.png")));
                var rep2 = ImageComparer.FindGroups(prints, new CompareOptions(), CancellationToken.None);
                Assert.Equal(1, rep2.Groups.Count, "cópia exata encontrada");
                Assert.Equal(MatchConfidence.Exact, rep2.Groups[0].Members[1].Confidence, "confiança exata");
            }
        }
    }
}
