using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Privora.Core;

namespace Privora.Tests
{
    /// <summary>ADR-0014: local, encrypted, short-lived hand-off of helper results to a case. Synthetic addresses only.</summary>
    public static class BridgeTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 12, 15, 0, 0, DateTimeKind.Utc);

        private static List<BridgeItem> Sample()
        {
            return new List<BridgeItem>
            {
                new BridgeItem { Url = "https://exemplo.invalid/pagina/1", Kind = BridgeKind.Page, Source = "Google Cloud Vision", Title = "Página sintética" },
                new BridgeItem { Url = "https://exemplo.invalid/arquivo/1.jpg", Kind = BridgeKind.File, Source = "Google Cloud Vision", Title = "" },
                new BridgeItem { Url = "https://commons.example.invalid/wiki/Arquivo", Kind = BridgeKind.Page, Source = "Wikimedia Commons", Title = null },
            };
        }

        [Test]
        public static void RoundTripKeepsAddressesKindsAndSources()
        {
            using (var t = new TempDir())
            {
                Assert.Equal(3, ResultBridge.Write(t.Path, Sample(), Now), "três endereços gravados");
                var r = ResultBridge.Read(t.Path, Now.AddMinutes(5));
                Assert.Equal(BridgeReadState.Ok, r.State, "lido");
                Assert.Equal(3, r.Items.Count, "três endereços lidos");
                Assert.Equal("https://exemplo.invalid/arquivo/1.jpg", r.Items[1].Url, "ordem preservada");
                Assert.Equal(BridgeKind.File, r.Items[1].Kind, "tipo preservado");
                Assert.Equal("Wikimedia Commons", r.Items[2].Source, "fonte preservada");
                Assert.Equal("", r.Items[2].Title, "título nulo vira vazio");
                Assert.Equal(Now, r.CreatedUtc, "data de criação");
            }
        }

        [Test]
        public static void FileIsEncryptedAndCarriesNoPlainText()
        {
            using (var t = new TempDir())
            {
                ResultBridge.Write(t.Path, Sample(), Now);
                string path = ResultBridge.FilePath(t.Path);
                Assert.True(path.StartsWith(Path.Combine(t.Path, "ponte")), "dentro da pasta de dados, em ponte\\");
                string raw = Encoding.UTF8.GetString(File.ReadAllBytes(path)) + Encoding.Unicode.GetString(File.ReadAllBytes(path));
                Assert.False(raw.Contains("exemplo.invalid") || raw.Contains("Vision") || raw.Contains("sintética"), "nada legível no disco");
                Assert.False(File.Exists(path + ".tmp"), "sem arquivo temporário sobrando");
            }
        }

        [Test]
        public static void OnlyAbsoluteHttpAddressesSurvive()
        {
            using (var t = new TempDir())
            {
                var items = new List<BridgeItem>
                {
                    new BridgeItem { Url = "javascript:alert(1)", Kind = BridgeKind.Page, Source = "x" },
                    new BridgeItem { Url = "file:///C:/Users/PessoaSinteticaZ/foto.jpg", Kind = BridgeKind.File, Source = "x" },
                    new BridgeItem { Url = @"C:\Users\PessoaSinteticaZ\foto.jpg", Kind = BridgeKind.File, Source = "x" },
                    new BridgeItem { Url = "ftp://exemplo.invalid/a", Kind = BridgeKind.File, Source = "x" },
                    new BridgeItem { Url = "/relativo/a", Kind = BridgeKind.Page, Source = "x" },
                    new BridgeItem { Url = "https://usuario:senha@exemplo.invalid/a", Kind = BridgeKind.Page, Source = "x" },
                    new BridgeItem { Url = "https://exemplo.invalid/" + new string('a', 2100), Kind = BridgeKind.Page, Source = "x" },
                    new BridgeItem { Url = "https://exemplo.invalid/a\r\nb", Kind = BridgeKind.Page, Source = "x" },
                    new BridgeItem { Url = "  HTTPS://Exemplo.invalid/ok  ", Kind = BridgeKind.Page, Source = "x" },
                    new BridgeItem { Url = "https://exemplo.invalid/ok", Kind = BridgeKind.Page, Source = "x" }, // duplicate after normalization
                    new BridgeItem { Url = "http://xn--exmplo-bva.invalid/b", Kind = BridgeKind.Page, Source = "x" },
                    new BridgeItem { Url = "http://ex\u00e9mplo.invalid/c", Kind = BridgeKind.Page, Source = "x" },
                    new BridgeItem { Url = "https://exemplo.invalid/foto\u202Egpj.exe", Kind = BridgeKind.File, Source = "x" },
                    new BridgeItem { Url = "data:image/png;base64,AAAA", Kind = BridgeKind.File, Source = "x" },
                    new BridgeItem { Url = @"\\servidor\pasta\foto.jpg", Kind = BridgeKind.File, Source = "x" },
                };
                Assert.Equal(3, ResultBridge.Write(t.Path, items, Now), "só http/https absolutos, sem credenciais, sem bidi, curtos e sem duplicatas");
                var r = ResultBridge.Read(t.Path, Now);
                Assert.Equal("https://exemplo.invalid/ok", r.Items[0].Url, "espaços tirados, esquema e host em minúsculas");
                Assert.True(r.Items[1].Url.StartsWith("http://xn--"), "host internacional mantido na forma punycode, visível");
                Assert.True(r.Items[2].Url.StartsWith("http://xn--") && r.Items[2].Url.EndsWith("/c"), "host com acento mostrado em punycode: " + r.Items[2].Url);
            }
        }

        [Test]
        public static void TitlesAndSourcesAreCleanedAndShortened()
        {
            var c = ResultBridge.Clean(new BridgeItem { Url = "https://exemplo.invalid/a", Kind = BridgeKind.Page, Source = "Fonte\u0007 sintética", Title = "Título\r\ncom\tquebras\u202E " + new string('x', 400) });
            Assert.True(c != null, "endereço válido");
            Assert.False(c.Title.Any(ch => char.IsControl(ch) || ch == '\u202E') || c.Source.Any(ch => char.IsControl(ch)), "sem caracteres de controle nem de direção");
            Assert.True(c.Title.Length <= ResultBridge.MaxTitle, "título curto");
            Assert.True(c.Title.StartsWith("Título com quebras"), "quebras viram espaço");
        }

        [Test]
        public static void NothingIsWrittenWithoutValidAddresses()
        {
            using (var t = new TempDir())
            {
                Assert.Equal(0, ResultBridge.Write(t.Path, new[] { new BridgeItem { Url = "javascript:x", Source = "x" } }, Now), "nada válido");
                Assert.False(File.Exists(ResultBridge.FilePath(t.Path)), "nenhum arquivo");
                Assert.Equal(BridgeReadState.None, ResultBridge.Read(t.Path, Now).State, "nada para importar");
            }
        }

        [Test]
        public static void LimitsCapItemsAndRefuseOversizedFiles()
        {
            using (var t = new TempDir())
            {
                var many = Enumerable.Range(0, ResultBridge.MaxItems + 50).Select(i => new BridgeItem { Url = "https://exemplo.invalid/p/" + i, Source = "x" });
                Assert.Equal(ResultBridge.MaxItems, ResultBridge.Write(t.Path, many, Now), "limite de endereços");
                File.WriteAllBytes(ResultBridge.FilePath(t.Path), new byte[ResultBridge.MaxBytes + 1]);
                var r = ResultBridge.Read(t.Path, Now);
                Assert.Equal(BridgeReadState.Invalid, r.State, "arquivo grande demais recusado");
                Assert.False(File.Exists(ResultBridge.FilePath(t.Path)), "e apagado");
            }
        }

        [Test]
        public static void ExpiredOrFutureFilesAreRefusedAndDeleted()
        {
            using (var t = new TempDir())
            {
                ResultBridge.Write(t.Path, Sample(), Now);
                var r = ResultBridge.Read(t.Path, Now + ResultBridge.MaxAge + TimeSpan.FromMinutes(1));
                Assert.Equal(BridgeReadState.Expired, r.State, "mais de 24 horas");
                Assert.True(r.Items.Count == 0, "nenhum endereço entregue");
                Assert.False(File.Exists(ResultBridge.FilePath(t.Path)), "apagado ao expirar");

                ResultBridge.Write(t.Path, Sample(), Now.AddHours(2));
                Assert.Equal(BridgeReadState.Invalid, ResultBridge.Read(t.Path, Now).State, "data no futuro recusada");
            }
        }

        [Test]
        public static void OpeningTheAppKeepsAFreshHandOffAndRemovesOnlyLeftovers()
        {
            // the helper may hand off while Privora is closed; the start-up purge must not take it
            using (var t = new TempDir())
            {
                ResultBridge.Write(t.Path, Sample(), DateTime.UtcNow);
                string path = ResultBridge.FilePath(t.Path);
                File.WriteAllText(path + ".tmp", "resto");
                File.WriteAllText(path + "." + Guid.NewGuid().ToString("N") + ".lendo", "resto");
                ResultBridge.PurgeExpired(t.Path, DateTime.UtcNow);
                Assert.True(File.Exists(path), "entrega recente mantida");
                Assert.Equal(1, Directory.GetFiles(ResultBridge.Folder(t.Path)).Length, "só os restos foram apagados");
                Assert.Equal(BridgeReadState.Ok, ResultBridge.Read(t.Path, DateTime.UtcNow).State, "ainda pode ser importada");
            }
        }

        [Test]
        public static void TamperedPlantedOrOtherFormatFilesAreRefused()
        {
            using (var t = new TempDir())
            {
                ResultBridge.Write(t.Path, Sample(), Now);
                string path = ResultBridge.FilePath(t.Path);
                byte[] raw = File.ReadAllBytes(path);
                raw[raw.Length - 3] ^= 0x5A;
                File.WriteAllBytes(path, raw);
                Assert.Equal(BridgeReadState.Invalid, ResultBridge.Read(t.Path, Now).State, "adulterado");
                Assert.False(File.Exists(path), "apagado");

                // planted by another program: plain JSON, and a blob protected with someone else's entropy
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "{\"Version\":1,\"Items\":[{\"Url\":\"https://exemplo.invalid/x\"}]}");
                Assert.Equal(BridgeReadState.Invalid, ResultBridge.Read(t.Path, Now).State, "JSON em texto claro recusado");
                Directory.CreateDirectory(Path.GetDirectoryName(path)); // the refused file left an empty folder, which was removed
                File.WriteAllBytes(path, ProtectedData.Protect(Encoding.UTF8.GetBytes("{}"), null, DataProtectionScope.CurrentUser));
                Assert.Equal(BridgeReadState.Invalid, ResultBridge.Read(t.Path, Now).State, "outra entropia recusada");
            }
        }

        [Test]
        public static void ReadingClaimsTheFileSoALaterBatchIsNotLost()
        {
            using (var t = new TempDir())
            {
                ResultBridge.Write(t.Path, Sample(), Now);
                var first = ResultBridge.Read(t.Path, Now);
                Assert.Equal(BridgeReadState.Ok, first.State, "primeiro lote lido");
                Assert.False(File.Exists(ResultBridge.FilePath(t.Path)), "lido = retirado do disco");
                ResultBridge.Write(t.Path, new[] { new BridgeItem { Url = "https://exemplo.invalid/lote-2", Source = "x" } }, Now.AddMinutes(1));
                // the app finishing the first import must not touch the second batch
                var second = ResultBridge.Read(t.Path, Now.AddMinutes(2));
                Assert.Equal(1, second.Items.Count, "segundo lote intacto");
                Assert.Equal("https://exemplo.invalid/lote-2", second.Items[0].Url, "conteúdo do segundo lote");
                Assert.True(Directory.GetFiles(t.Path, "*", SearchOption.AllDirectories).Length == 0, "sem sobras na pasta");
            }
        }

        [Test]
        public static void PuttingBackKeepsTheOriginalAge()
        {
            using (var t = new TempDir())
            {
                ResultBridge.Write(t.Path, Sample(), Now);
                var r = ResultBridge.Read(t.Path, Now.AddHours(1));
                ResultBridge.Write(t.Path, r.Items, r.CreatedUtc); // "Agora não"
                Assert.Equal(BridgeReadState.Ok, ResultBridge.Read(t.Path, Now.AddHours(23)).State, "ainda dentro de 24 h");
                ResultBridge.Write(t.Path, r.Items, r.CreatedUtc);
                Assert.Equal(BridgeReadState.Expired, ResultBridge.Read(t.Path, Now.AddHours(25)).State, "devolver não renova o prazo");
            }
        }

        [Test]
        public static void SameUserForgeryIsStillOnlyAddressesAndNeverChecked()
        {
            // DPAPI does not stop another program of the same user: a forged file is accepted, but it can only carry
            // addresses, which go to the "a conferir" list and are cleaned like any other.
            using (var t = new TempDir())
            {
                ResultBridge.Write(t.Path, new[] { new BridgeItem { Url = "https://exemplo.invalid/forjado", Source = "Fonte\u202E forjada", Title = "<script>x</script>" } }, Now);
                var r = ResultBridge.Read(t.Path, Now);
                var inc = new Incident();
                ResultBridge.Apply(inc, r.Items, Now);
                Assert.Equal(0, inc.Links.Count, "nada vai direto para os links do caso");
                Assert.Equal(1, inc.UncheckedLinks.Count, "fica a conferir");
                Assert.False(r.Items[0].Source.Contains("\u202E"), "fonte limpa");
            }
        }

        [Test]
        public static void DiscardDeletesTheFile()
        {
            using (var t = new TempDir())
            {
                ResultBridge.Write(t.Path, Sample(), Now);
                ResultBridge.Discard(t.Path);
                Assert.False(File.Exists(ResultBridge.FilePath(t.Path)), "descartado");
                ResultBridge.Discard(t.Path); // idempotent
            }
        }

        [Test]
        public static void ApplyAddsOnlyChosenNewAddressesWithAnUncheckedNote()
        {
            var inc = new Incident { Title = "Caso sintético" };
            inc.Links.Add("https://exemplo.invalid/pagina/1");
            var items = Sample();
            int added = ResultBridge.Apply(inc, items, new DateTime(2026, 12, 12));
            Assert.Equal(2, added, "o já existente não é repetido");
            Assert.Equal(1, inc.Links.Count, "links conferidos do caso não mudam");
            Assert.Equal(2, inc.UncheckedLinks.Count, "importados ficam a conferir");
            var note = inc.Timeline.Single();
            Assert.True(note.Text.Contains("2 endereço(s)") && note.Text.Contains("auxiliar") && note.Text.Contains("não conferidos"), "nota explica a origem: " + note.Text);
            Assert.False(note.Text.Contains("exemplo.invalid"), "a nota não repete os endereços");
            Assert.Equal(0, ResultBridge.Apply(inc, items, new DateTime(2026, 12, 12)), "nada novo");
            Assert.Equal(1, inc.Timeline.Count, "sem nota quando nada entra");
        }

        [Test]
        public static void WipeAllAlsoRemovesTheBridge()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                store.Save(new AppData());
                ResultBridge.Write(t.Path, Sample(), Now);
                store.WipeAll();
                Assert.False(File.Exists(ResultBridge.FilePath(t.Path)) || Directory.Exists(Path.Combine(t.Path, "ponte")), "ponte apagada com os dados");
            }
        }

        [Test]
        public static void UncheckedAddressesStayLabeledAndOutOfTemplates()
        {
            var inc = new Incident { Title = "Caso sintético", Type = IncidentType.IntimateImageNonConsensual };
            inc.Links.Add("https://exemplo.invalid/conferido");
            inc.UncheckedLinks.Add("https://exemplo.invalid/a-conferir");
            string dossier = Dossier.Html(inc, new DossierInputs(), new DateTime(2026, 12, 12), Dossier.VerifyAll(inc, e => EvidenceService.VerifyResult.Missing));
            Assert.True(dossier.Contains("não conferidos") && dossier.Contains("https://exemplo.invalid/a-conferir"), "dossiê separa os não conferidos");
            string report = ReportExporter.Html(inc, new DateTime(2026, 12, 12));
            Assert.True(report.Contains("não conferidos"), "relatório separa os não conferidos");
            foreach (var tpl in NoticeTemplates.All)
            {
                var res = NoticeTemplates.Render(tpl.Id, inc, new NoticeInputs(), new DateTime(2026, 12, 12)); string text = res.Subject + "\n" + res.Body;
                Assert.False(text.Contains("a-conferir"), "modelo " + tpl.Id + " não usa endereço não conferido");
            }
            ResultBridge.MarkChecked(inc, "https://exemplo.invalid/a-conferir");
            Assert.True(inc.Links.Contains("https://exemplo.invalid/a-conferir") && inc.UncheckedLinks.Count == 0, "conferido passa aos links do caso");
        }

        [Test]
        public static void OldCasesLoadWithAnEmptyUncheckedList()
        {
            var inc = new Incident();
            inc.UncheckedLinks = null;
            inc.Normalize();
            Assert.True(inc.UncheckedLinks != null && inc.UncheckedLinks.Count == 0, "lista vazia ao carregar caso antigo");
        }

        [Test]
        public static void BridgeFormatHasNoFieldForImagesPathsOrHashes()
        {
            var names = typeof(BridgeItem).GetProperties().Select(p => p.Name).ToList();
            Assert.True(names.OrderBy(n => n).SequenceEqual(new[] { "Kind", "Source", "Title", "Url" }), "só endereço, tipo, fonte e título: " + string.Join(",", names));
        }
    }
}
