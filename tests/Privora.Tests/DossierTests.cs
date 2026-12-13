using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using Privora.Core;

namespace Privora.Tests
{
    /// <summary>"Dossiê para advogado" and the JSON export. Synthetic cases only; no real names, paths or images.</summary>
    public static class DossierTests
    {
        private static Incident Sample(IncidentType type)
        {
            var inc = new Incident { Title = "Caso sintético <b>QX7</b>", Type = type, Platform = "Rede social fictícia", Description = "Relato sintético.\nSegunda linha." };
            inc.DiscoveredOn = new DateTime(2026, 11, 2);
            inc.Links.Add("https://exemplo.invalid/post/1");
            inc.Timeline.Add(new TimelineEntry { Date = new DateTime(2026, 11, 5), Kind = TimelineKind.Note, Text = "Nota do dia 5" });
            inc.Timeline.Add(new TimelineEntry { Date = new DateTime(2026, 11, 3), Kind = TimelineKind.Note, Text = "Nota do dia 3" });
            inc.Requests.Add(new RemovalRequest { Channel = "Plataforma fictícia", SubmittedOn = new DateTime(2026, 11, 4), Protocol = "PRT-1", DueOn = new DateTime(2026, 11, 10), Status = RequestStatus.Submitted });
            inc.Evidence.Add(new EvidenceRef { FileName = "captura-1.png", FullPath = @"C:\Users\PessoaSinteticaZ\Desktop\captura-1.png", Sha256 = "abc123", SizeBytes = 2048, RegisteredUtc = new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc) });
            return inc;
        }

        [Test]
        public static void ChronologyIsOrderedAndKeepsSameDayOrder()
        {
            var inc = Sample(IncidentType.IntimateImageNonConsensual);
            inc.Timeline.Add(new TimelineEntry { Date = new DateTime(2026, 11, 3), Kind = TimelineKind.Note, Text = "Segunda nota do dia 3" });
            var f = Dossier.Chronology(inc);
            Assert.Equal(6, f.Count, "descoberta, 3 notas, pedido e evidência");
            Assert.True(f.Select(x => x.Date).SequenceEqual(f.Select(x => x.Date).OrderBy(d => d)), "ordem cronológica");
            Assert.True(f[0].Text.Contains("tomou conhecimento"), "descoberta primeiro");
            int a = f.FindIndex(x => x.Text.EndsWith("Nota do dia 3")), b = f.FindIndex(x => x.Text.EndsWith("Segunda nota do dia 3"));
            Assert.True(a >= 0 && b == a + 1, "mesmo dia mantém a ordem de registro");
            Assert.True(f.Any(x => x.Text.Contains("protocolo PRT-1")), "pedido com protocolo");
            Assert.False(f.Any(x => x.Text.Contains("PessoaSinteticaZ")), "sem caminho de arquivo");
        }

        [Test]
        public static void MissingListsOverdueAndIntimateGuidance()
        {
            var empty = new Incident { Type = IncidentType.IntimateImageNonConsensual };
            var m = Dossier.Missing(empty, null, new DateTime(2026, 12, 12));
            Assert.True(m.Any(x => x.Contains("data em que a pessoa soube")), "falta data");
            Assert.True(m.Any(x => x.Contains("não é preciso mostrar a parte íntima")), "captura sem parte íntima");
            Assert.True(m.Any(x => x.Contains("art. 21")), "notificação do art. 21");
            Assert.True(m.Last().Contains("ata notarial"), "sempre lembra a ata notarial");

            var inc = Sample(IncidentType.IntimateImageNonConsensual);
            var integrity = new Dictionary<EvidenceRef, EvidenceService.VerifyResult> { { inc.Evidence[0], EvidenceService.VerifyResult.Changed } };
            m = Dossier.Missing(inc, integrity, new DateTime(2026, 12, 12));
            Assert.True(m.Any(x => x.Contains("venceu em 10/11/2026")), "pedido vencido sem resposta: " + string.Join(" | ", m));
            Assert.True(m.Any(x => x.Contains("captura-1.png") && x.Contains("mudou")), "evidência alterada");
            Assert.False(m.Any(x => x.Contains("PessoaSinteticaZ")), "sem caminho");
            inc.Requests[0].Status = RequestStatus.Removed;
            Assert.False(Dossier.Missing(inc, null, new DateTime(2026, 12, 12)).Any(x => x.Contains("venceu")), "pedido concluído não aparece como vencido");
        }

        [Test]
        public static void ReferencesAreOnlyCheckedProvisions()
        {
            var intimate = Dossier.References(IncidentType.IntimateImageNonConsensual);
            Assert.True(intimate.Any(r => r.Law.Contains("art. 21")) && intimate.Any(r => r.Law.Contains("218-C")) && intimate.Any(r => r.Law.Contains("LGPD")), "íntima: art. 21, 218-C e LGPD");
            foreach (IncidentType t in Enum.GetValues(typeof(IncidentType)))
                foreach (var r in Dossier.References(t))
                    Assert.True(r.Source.Contains("Planalto") && r.Summary.Length > 0 && r.Relevance.Length > 0, "fonte declarada: " + r.Law);
        }

        [Test]
        public static void HtmlHasNoImagesPathsLinksOrScripts()
        {
            var inc = Sample(IncidentType.IntimateImageNonConsensual);
            inc.Links.Add("javascript:alert(1)");
            var input = new DossierInputs { PersonName = "<script>x</script>Pessoa", Contact = "contato@exemplo.invalid", WantsRemoval = true, Notes = "linha\n<img src=x>" };
            var integrity = new Dictionary<EvidenceRef, EvidenceService.VerifyResult> { { inc.Evidence[0], EvidenceService.VerifyResult.Matches } };
            string html = Dossier.Html(inc, input, new DateTime(2026, 12, 12, 9, 30, 0), integrity);
            Assert.False(html.Contains("<script") || html.Contains("<img") || html.Contains("<a "), "sem script, imagem ou link clicável");
            Assert.True(html.Contains("&lt;script&gt;") && html.Contains("&lt;b&gt;QX7"), "texto preservado e escapado");
            Assert.False(html.Contains("PessoaSinteticaZ") || html.Contains(":\\"), "sem caminhos completos");
            Assert.True(html.Contains("Content-Security-Policy"), "CSP restritiva");
            Assert.True(html.Contains("O material íntimo não está neste documento"), "aviso de material íntimo");
            Assert.True(html.Contains("Não é parecer jurídico"), "não é parecer");
            Assert.True(html.Contains("inalterado") && html.Contains("abc123"), "conferência e SHA-256");
            Assert.True(html.Contains("Remover o conteúdo"), "desejo da pessoa");
            Assert.True(html.Contains("Defensoria Pública"), "alternativa gratuita");
            string anon = Dossier.Html(inc, null, new DateTime(2026, 12, 12), null);
            Assert.True(anon.Contains("não informado neste documento") && anon.Contains("não verificado"), "sem identificação e sem conferência: dito claramente");
        }

        [Test]
        public static void HtmlListsConfirmedCopiesWithoutNamesOrPaths()
        {
            var inc = Sample(IncidentType.IntimateImageNonConsensual);
            var a = new MatchRecord { FileName = "copia-privada-qz8.jpg", FullPath = @"D:\pasta-qz8\copia-privada-qz8.jpg", Sha256 = "aa11", SizeBytes = 900, Confirmed = true, State = "ExactCopy", Method = "SHA-256" };
            a.AddUrl("https://exemplo.invalid/post/qz8", UrlKind.CheckedByPerson);
            var discarded = new MatchRecord { FileName = "descartada-qz8.jpg", Sha256 = "bb22", Confirmed = false };
            inc.Matches.Add(a); inc.Matches.Add(discarded);
            string html = Dossier.Html(inc, null, new DateTime(2026, 12, 12), null);
            Assert.True(html.Contains("Cópias confirmadas pela pessoa"), "seção de cópias confirmadas");
            Assert.True(html.Contains("aa11") && html.Contains("https://exemplo.invalid/post/qz8") && html.Contains("conferido pela pessoa"), "SHA-256, endereço e tipo de conferência");
            Assert.False(html.Contains("qz8.jpg") || html.Contains("pasta-qz8") || html.Contains("bb22"), "sem nomes, caminhos nem descartadas");
            Assert.False(Dossier.Html(Sample(IncidentType.Other), null, DateTime.Now, null).Contains("Cópias confirmadas pela pessoa"), "sem cópias, sem seção");
        }

        [Test]
        public static void MinorAndRemovalChannelsComeFromTheVerifiedCatalog()
        {
            var minor = ResourceCatalog.MinorChannels();
            Assert.True(minor.Select(e => e.Id).SequenceEqual(new[] { "take-it-down", "safernet-denuncie", "safernet-helpline" }), "canais para menores");
            var removal = ResourceCatalog.IntimateRemovalChannels();
            Assert.True(removal.Select(e => e.Id).SequenceEqual(new[] { "google-ncei", "stopncii" }), "remoção de imagem íntima: Google e StopNCII");
            foreach (var e in minor.Concat(removal))
                Assert.True(ResourceCatalog.IsAllowedUrl(e.Url) && e.Url.StartsWith("https://"), "https do catálogo: " + e.Id);
        }

        [Test]
        public static void ProtectionCaseTitleNeverUsesFileNames()
        {
            using (var t = new TempDir())
            {
                string reference = t.File("nome-revelador-qz9.jpg");
                File.WriteAllBytes(reference, SyntheticImages.Jpeg(SyntheticImages.Textured(5, 320, 240), 90));
                var d = new ProtectionDraft { AdultConfirmed = true, Name = "Caso sintético" };
                d.References.Add(reference);
                var m = new MatchRecord { FileName = "copia-reveladora-qz9.jpg", Confirmed = true };
                var inc = ProtectionService.CreateIncident(d, new[] { m });
                Assert.False(inc.Title.Contains("qz9") || inc.Description.Contains("qz9") || inc.Timeline.Any(x => x.Text.Contains("qz9")), "título, descrição e linha do tempo sem nomes de arquivo");
            }
        }

        [Test]
        public static void EvidenceGuideIsPlainAndPointsToOfficialChannels()
        {
            Assert.True(EvidenceGuide.Sections.Length >= 4, "seções do guia");
            var all = EvidenceGuide.Sections.SelectMany(s => s.Items).ToList();
            Assert.True(all.Any(i => i.Contains("StopNCII")) && all.Any(i => i.Contains("Take It Down")), "canais por idade");
            Assert.True(all.Any(i => i.Contains("Não anexe a imagem íntima")), "não anexar a imagem íntima");
            Assert.True(EvidenceGuide.Sections.All(s => s.Title.Length > 0 && s.Items.Length > 0), "sem seção vazia");
        }

        // ------------------------------------------------------------------------------------------------ JSON

        private static XmlElement Parse(string json)
        {
            var doc = new XmlDocument();
            using (var r = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max))
                doc.Load(r);
            return doc.DocumentElement;
        }

        private static XmlElement El(XmlElement o, string name) { return o[name]; }
        private static List<XmlElement> Items(XmlElement o, string name) { return El(o, name).ChildNodes.OfType<XmlElement>().ToList(); }
        private static string Field(XmlElement o, string name) { var e = El(o, name); return e == null ? null : e.InnerText; }

        [Test]
        public static void JsonIsWellFormedWithIsoDatesAndLabels()
        {
            var inc = Sample(IncidentType.IntimateImageNonConsensual);
            inc.Description = "aspas \" barra \\ tab \t nova\nlinha \u0001 fim";
            var root = Parse(ReportExporter.Json(inc));
            Assert.Equal("privora-caso", Field(root, "formato"), "formato");
            Assert.Equal("2", Field(root, "versaoFormato"), "versão do formato");
            Assert.Equal(inc.Description, Field(root, "descricao"), "caracteres especiais preservados");
            Assert.Equal("2026-11-02", Field(root, "descobertoEm"), "data ISO");
            Assert.True(Field(root, "registradoEmUtc").EndsWith("Z"), "UTC com Z");
            Assert.Equal(Labels.Of(inc.Type), Field(root, "tipoDescricao"), "rótulo em português");
            var timeline = Items(root, "linhaDoTempo");
            Assert.Equal("2026-11-03", Field(timeline[0], "data"), "linha do tempo ordenada");
            var req = Items(root, "pedidos").First();
            Assert.Equal("PRT-1", Field(req, "protocolo"), "protocolo");
            Assert.Equal("2026-11-10", Field(req, "prazo"), "prazo");
            var nullDate = new Incident { Title = "x" };
            Assert.Equal("null", El(Parse(ReportExporter.Json(nullDate)), "descobertoEm").GetAttribute("type"), "data desconhecida = null");
        }

        [Test]
        public static void JsonNeverCarriesPathsIdsOrProtectionFiles()
        {
            var inc = Sample(IncidentType.IntimateImageNonConsensual);
            inc.Protection = new ProtectionProfile { Name = "Nome Protegido QZ5", Username = "@usuario_qz5" };
            inc.Protection.References.Add(new EvidenceRef { FileName = "referencia-qz5.jpg", FullPath = @"C:\Users\PessoaSinteticaZ\Fotos\referencia-qz5.jpg", Sha256 = "ff" });
            inc.Matches.Add(new MatchRecord { FileName = "copia-qz5.jpg", FullPath = @"D:\pasta-privada-qz5\copia-qz5.jpg", Sha256 = "ee", Confirmed = true });
            string json = ReportExporter.Json(inc);
            Parse(json);
            Assert.False(json.Contains("PessoaSinteticaZ") || json.Contains("pasta-privada-qz5") || json.Contains(":\\\\"), "nenhum caminho local");
            Assert.False(json.Contains("QZ5") || json.Contains("qz5"), "dados do perfil de proteção e nomes de arquivos de referência ficam fora");
            Assert.False(json.Contains(inc.Id) || json.Contains(inc.Evidence[0].Id), "sem ids internos");
            Assert.True(json.Contains("captura-1.png") && json.Contains("abc123"), "evidência por nome e SHA-256");
        }
    }
}
