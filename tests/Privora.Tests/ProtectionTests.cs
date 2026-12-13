using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using Privora.Core;
using Privora.Core.Imaging;

namespace Privora.Tests
{
    /// <summary>Phase A protection flow (ADR-0013). Synthetic, non-explicit fixtures only.</summary>
    public static class ProtectionTests
    {
        private static string Write(TempDir t, string name, byte[] bytes) { File.WriteAllBytes(t.File(name), bytes); return t.File(name); }

        [Test]
        public static void ValidationRequiresAdultNameAndOneReadableReference()
        {
            using (var t = new TempDir())
            {
                var d = new ProtectionDraft();
                var e = d.Validate();
                Assert.True(e.Any(x => x.Contains("18 anos")), "pede confirmação de maioridade");
                Assert.True(e.Any(x => x.Contains("nome")), "pede nome");
                Assert.True(e.Any(x => x.Contains("pelo menos uma foto")), "pede foto");

                d.AdultConfirmed = true;
                d.Name = "   ";
                d.References.Add(Write(t, "falsa.jpg", Encoding.ASCII.GetBytes("isto não é uma imagem")));
                d.References.Add(t.File("nao-existe.png"));
                e = d.Validate();
                Assert.True(e.Any(x => x.Contains("nome")), "nome só com espaços é vazio");
                Assert.True(e.Any(x => x.Contains("falsa.jpg") && x.Contains("não pôde ser lida")), "arquivo inválido explicado: " + string.Join(" | ", e));
                Assert.True(e.Any(x => x.Contains("nao-existe.png") && x.Contains("não foi encontrada")), "arquivo ausente explicado");
                Assert.True(e.Any(x => x.Contains("Nenhuma foto de referência pôde ser lida")), "nenhuma válida");
                Assert.False(e.Any(x => x.Contains(t.Path)), "mensagens sem caminho completo");

                d.Name = "Luna Estrela (nome artístico)";
                d.References.Add(Write(t, "minha.jpg", SyntheticImages.Jpeg(SyntheticImages.Textured(7, 640, 480), 90)));
                e = d.Validate();
                Assert.False(e.Any(x => x.Contains("nome") || x.Contains("pelo menos")), "nome artístico e uma foto válida bastam");
                Assert.Equal(1, d.ValidReferences().Count(), "uma referência válida");
                Assert.True(e.Count == 2, "restam só os avisos das inválidas: " + string.Join(" | ", e));
                d.References.RemoveAt(0); d.References.RemoveAt(0);
                Assert.Equal(0, d.Validate().Count, "usuário, perfil e detalhes são opcionais");
                d.ProfileUrl = "perfil sem http";
                Assert.True(d.Validate().Any(x => x.Contains("link do perfil")), "perfil inválido explicado");
                d.ProfileUrl = "https://exemplo.invalid/@luna";
                Assert.Equal(0, d.Validate().Count, "perfil válido");
                d.AdultConfirmed = false;
                Assert.Throws<InvalidOperationException>(() => ProtectionService.CreateIncident(d, new MatchRecord[0]), "núcleo recusa sem maioridade");
            }
        }

        [Test]
        public static void SearchConfirmUrlsDuplicatesAndDossier()
        {
            using (var t = new TempDir())
            {
                var src = SyntheticImages.Textured(41, 800, 600);
                string reference = Write(t, "referencia.jpg", SyntheticImages.Jpeg(src, 92));
                string folder = Path.Combine(t.Path, "pasta");
                Directory.CreateDirectory(folder);
                var dupBytes = SyntheticImages.Jpeg(SyntheticImages.Resize(src, 0.7), 60);
                File.WriteAllBytes(Path.Combine(folder, "editada.jpg"), dupBytes);
                File.WriteAllBytes(Path.Combine(folder, "editada-outra-origem.jpg"), dupBytes);
                File.WriteAllBytes(Path.Combine(folder, "outra.jpg"), SyntheticImages.Jpeg(SyntheticImages.Textured(999, 800, 600), 90));
                var files = Directory.GetFiles(folder).ToList();

                var rep = ProtectionService.Search(new[] { reference }, files, false, CancellationToken.None, null);
                Assert.Equal(3, rep.FilesScanned, "3 arquivos analisados");
                var names = rep.Candidates.Select(c => Path.GetFileName(c.Hit.Image.Path)).ToList();
                Assert.True(names.Contains("editada.jpg") && names.Contains("editada-outra-origem.jpg"), "cópia editada encontrada: " + string.Join(",", names));
                Assert.False(names.Contains("outra.jpg"), "imagem ausente não aparece");
                Assert.Equal(0.5f, rep.BlockAgreement, "padrão 0,50");
                Assert.Equal(VerifyOptions.StrictBlockAgreement, ProtectionService.Search(new[] { reference }, files, true, CancellationToken.None, null).BlockAgreement, "modo rigoroso opcional");

                var recs = rep.Candidates.Select(ProtectionService.ToRecord).ToList();
                var a = recs.First(r => r.FileName == "editada.jpg");
                var b = recs.First(r => r.FileName == "editada-outra-origem.jpg");
                a.Confirmed = true; b.Confirmed = true;
                Assert.True(a.AddUrl("https://exemplo.invalid/post/1", UrlKind.Declared) == null, "URL 1");
                Assert.True(a.AddUrl("https://EXEMPLO.invalid/post/1#topo", UrlKind.CheckedByPerson) == null, "mesma URL não duplica");
                Assert.True(b.AddUrl("https://outro.invalid/img/9", UrlKind.Declared) == null, "URL 2 da mesma imagem");
                Assert.True(a.AddUrl("sem esquema", UrlKind.Declared) != null, "URL inválida recusada");
                Assert.Equal(1, a.Sources.Count, "uma origem na A");
                Assert.Equal(UrlKind.CheckedByPerson, a.Sources[0].Kind, "conferida promove a declarada");
                var discarded = new MatchRecord { FileName = "descartada.jpg", Confirmed = false };

                var d = new ProtectionDraft { AdultConfirmed = true, Name = "Pessoa Sintética QZ9" };
                d.References.Add(reference);
                var inc = ProtectionService.CreateIncident(d, recs.Concat(new[] { discarded }));
                Assert.Equal(2, inc.Matches.Count, "só confirmadas entram no caso");
                Assert.Equal(2, inc.Links.Count, "links do caso");
                Assert.Equal(IncidentType.IntimateImageNonConsensual, inc.Type, "tipo");
                Assert.Equal(1, inc.Protection.References.Count, "referência por SHA-256, sem cópia");

                var groups = ProtectionDossier.Groups(inc.Matches);
                Assert.Equal(1, groups.Count, "mesmos bytes: um grupo");
                Assert.Equal(2, groups[0].Files.Count, "duas origens preservadas");
                Assert.Equal(2, groups[0].Urls.Count, "duas URLs distintas para a mesma imagem");

                string html = ProtectionDossier.Html(inc, false, new DateTime(2026, 12, 12, 10, 0, 0));
                Assert.False(html.Contains("QZ9"), "nome omitido por padrão");
                Assert.False(html.Contains(t.Path) || html.Contains(":\\"), "sem caminhos absolutos");
                Assert.False(html.Contains("<img") || html.Contains("editada.jpg"), "sem imagens nem nomes de arquivo");
                Assert.True(html.Contains("https://exemplo.invalid/post/1") && html.Contains("https://outro.invalid/img/9"), "URLs no dossiê");
                Assert.True(html.Contains("conferido pela pessoa") && html.Contains("não conferido"), "declarada × conferida");
                Assert.True(html.Contains("não é prova automática"), "aviso de similaridade");
                Assert.False(html.Contains("descartada"), "descartada não aparece");
                Assert.True(ProtectionDossier.Html(inc, true, DateTime.Now).Contains("QZ9"), "nome só com opção explícita");
            }
        }

        [Test]
        public static void OldCasesLoadWithoutProtectionFields()
        {
            var data = new AppData();
            data.Incidents.Add(new Incident { Title = "Caso antigo" });
            var ser = new DataContractJsonSerializer(typeof(AppData));
            string json;
            using (var ms = new MemoryStream()) { ser.WriteObject(ms, data); json = Encoding.UTF8.GetString(ms.ToArray()); }
            int i = json.IndexOf(",\"Protection\"", StringComparison.Ordinal);
            Assert.True(i > 0, "campo novo presente na serialização atual");
            int j = json.IndexOf(']', json.IndexOf("\"Matches\"", StringComparison.Ordinal));
            string old = json.Remove(i, j + 1 - i); // as written by v0.2.0: no Protection, no Matches
            AppData back;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(old))) back = (AppData)ser.ReadObject(ms);
            back.Normalize();
            Assert.Equal("Caso antigo", back.Incidents[0].Title, "caso antigo preservado");
            Assert.True(back.Incidents[0].Matches != null && back.Incidents[0].Protection == null, "campos novos opcionais");
        }
    }
}
