using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using Privora.NetProbe;

namespace Privora.VisionHelper
{
    /// <summary>
    /// OFFLINE tests of the send safeguards (Etapa 2): age in the photo, ownership declaration bound to one photo and one
    /// send, international-transfer notice, and the local Vision budget reserved before any request. Synthetic bytes only.
    /// </summary>
    internal static partial class HelperSelfTest
    {
        private static void RunSafeguards()
        {
            T("proteção: idade e titularidade", GateRequiresAdultAndOwnership);
            T("proteção: declaração vale por foto e por envio", DeclarationIsBoundToOnePhotoAndOneSend);
            T("proteção: canais para menores", MinorChannelsAreOfficialCatalogEntries);
            T("proteção: menor não lê a foto nem envia", MinorNeverReadsPhotoOrSends);
            T("proteção: sem declaração não lê nem envia", MissingOwnershipNeverReadsOrSends);
            T("proteção: envio declarado", DeclaredSendAsksThenSendsOnce);
            T("proteção: aviso de envio ao exterior", ConfirmationsMentionInternationalTransfer);
            T("proteção: multibusca com menor", MultiMinorNeverReadsOrSends);
            T("proteção: modo estrito sem chamadas faturáveis, inclusive em erro", StrictModeNeverCallsBillableEvenOnErrors);
            T("proteção: VisionBudget reserva antes do envio", BudgetIsReservedBeforeTheRequest);
            T("proteção: janela", FormGatesAgeAndOwnership);
            T("proteção: janela travada durante o envio", FormLocksDeclarationWhileSending);
            T("proteção: foto trocada no disco", ChangedFileIsNeverSent);
            T("proteção: limite por host do Vision", AnyVisionHostRequestReservesBudget);
            T("proteção: textos sem garantias absolutas", TextsAvoidAbsoluteClaims);
            try { if (Directory.Exists(_photoDir)) Directory.Delete(_photoDir, true); } catch (IOException) { }
        }

        private static readonly string _photoDir = Path.Combine(Path.GetTempPath(), "privora-fotos-sinteticas-" + Guid.NewGuid().ToString("N"));

        /// <summary>A synthetic JPEG on disk, so the declaration can bind to its size and write time.</summary>
        private static string TempPhoto(int seed)
        {
            Directory.CreateDirectory(_photoDir);
            string p = Path.Combine(_photoDir, "sintetica-" + seed + "-" + Guid.NewGuid().ToString("N") + ".jpg");
            File.WriteAllBytes(p, Jpeg((byte)seed));
            return p;
        }

        private static SendDeclaration Decl(AgeAnswer age, bool owner, string photo)
        {
            var d = new SendDeclaration { Age = age, OwnerOrAuthorized = owner, PhotoPath = photo };
            Safeguards.Stamp(d, photo);
            return d;
        }

        private static void FormLocksDeclarationWhileSending()
        {
            using (var f = new HelperForm(t => true))
            {
                var all = Flatten(f).ToList();
                Func<string, Control> find = n => all.FirstOrDefault(c => c.Name == n);
                foreach (var prefix in new[] { "photo", "multi" })
                {
                    var adult = (RadioButton)find(prefix + "-age-adult");
                    var owner = (CheckBox)find(prefix + "-owner");
                    var search = (Button)find(prefix == "photo" ? "searchPhoto" : "multiSearch");
                    f.SetPhotoForTest(prefix, TempPhoto(31));
                    adult.Checked = true; owner.Checked = true;
                    var d = f.BeginSend(prefix);
                    Check(prefix + ": o envio leva a declaração marcada", d.Age == AgeAnswer.Adult && d.OwnerOrAuthorized);
                    Check(prefix + ": ao enviar, a declaração já fica em branco e travada", !adult.Checked && !owner.Checked && !adult.Enabled && !owner.Enabled && !search.Enabled);
                    adult.Checked = true; owner.Checked = true;
                    if (prefix == "multi") ((CheckBox)find("src-commons")).Checked = !((CheckBox)find("src-commons")).Checked;
                    Check(prefix + ": mexer em opções durante o envio não religa a busca", !search.Enabled);
                    if (prefix == "multi") Check("multi: fontes e modo estrito travados durante o envio", !find("src-commons").Enabled && !find("strictMode").Enabled);
                    f.EndSend(prefix);
                    Check(prefix + ": ao terminar, tudo volta, sem declaração", adult.Enabled && owner.Enabled && !adult.Checked && !owner.Checked && !search.Enabled);
                }
            }
        }

        private static void ChangedFileIsNeverSent()
        {
            HelperCore.ReadKey = t => FakeKey;
            var calls = Fake(i => R(200, @"{""responses"":[{""webDetection"":{}}]}"));
            string p = TempPhoto(41);
            var d = Decl(AgeAnswer.Adult, true, p);
            File.WriteAllBytes(p, Jpeg(42, 9000)); // replaced on disk after the declaration
            int reads = 0;
            var o = HelperCore.SearchDeclaredPhoto(d, p, x => { reads++; return File.ReadAllBytes(x); }, () => true);
            Check("foto trocada depois da declaração: não lê, 0 requisições", reads == 0 && calls.Count == 0 && o.State == SearchState.DeclarationMissing, o.State + " " + o.Detail);
            Check("mensagem diz que a foto mudou", o.Detail.Contains("mudou"));

            string q = TempPhoto(43);
            var d2 = Decl(AgeAnswer.Adult, true, q);
            var o2 = HelperCore.SearchDeclaredPhoto(d2, q, x => { var b = File.ReadAllBytes(x); File.WriteAllBytes(x, Jpeg(44, 9000)); return Jpeg(44, 9000); }, () => true);
            Check("foto trocada durante a leitura: 0 requisições", calls.Count == 0 && o2.State == SearchState.DeclarationMissing, o2.State.ToString());

            string unstamped = TempPhoto(45);
            Check("declaração sem carimbo do arquivo: recusada", Safeguards.Check(new SendDeclaration { Age = AgeAnswer.Adult, OwnerOrAuthorized = true, PhotoPath = unstamped }, unstamped) == GateResult.PhotoChanged);

            Ready();
            var wiki = Route(Wiki);
            string m = TempPhoto(46);
            var dm = Decl(AgeAnswer.Adult, true, m);
            File.WriteAllBytes(m, Jpeg(47, 9000));
            var om = MultiSearch.RunDeclared(dm, m, File.ReadAllBytes, Req(), MultiSearch.DefaultSources(), new HashSet<string>(AllIds), t => true, TimeSpan.FromSeconds(5));
            Check("multibusca com foto trocada: 0 requisições, fontes recusadas", wiki.Count == 0 && om.Sources.All(s => s.State == SourceState.Refused));
        }

        private static void AnyVisionHostRequestReservesBudget()
        {
            string dir = Path.Combine(Path.GetTempPath(), "privora-orcamento-host-" + Guid.NewGuid().ToString("N"));
            string saved = VisionBudget.PathOverride;
            VisionBudget.PathOverride = Path.Combine(dir, "vision.bin");
            try
            {
                Http.Offline = false;
                Http.Transport = (method, url, headers, body) => R(200, "{}");
                Http.Get("https://vision.googleapis.com/v1/operations/sintetico", null);
                Check("outra URL do host do Vision também desconta do limite", File.Exists(VisionBudget.PathOverride) && new FileInfo(VisionBudget.PathOverride).Length == 8);
            }
            finally { VisionBudget.PathOverride = saved; try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        private static void TextsAvoidAbsoluteClaims()
        {
            string own = HelperCore.OwnPhotoConfirmation("f.jpg", 1, 0);
            Check("não promete que o Google não guarda", !own.Contains("o Google não guarda") && own.Contains("o Privora não consegue verificar"), own);
            Check("transferência internacional como possibilidade", Safeguards.InternationalNote.Contains("podem ser processados fora do Brasil"));
            Check("multibusca sem afirmar localização", !MultiSearch.ConfirmationText(Req(), MultiSearch.DefaultSources()).Contains("ficam fora do Brasil"));
            Check("tempo esgotado avisa que o envio pode ter acontecido", MultiSearch.StateLabel(SourceState.TimedOut).Contains("pode ter sido concluído"));
            Check("User-Agent do Google não afirma ausência de dados pessoais", !Http.UserAgentFor(VisionParse.Endpoint).Contains("no personal data"));
        }

        private static void GateRequiresAdultAndOwnership()
        {
            string p = TempPhoto(11);
            Check("sem resposta de idade: bloqueia", Safeguards.Check(Decl(AgeAnswer.NotAnswered, true, p), p) == GateResult.AgeMissing);
            Check("menos de 18: bloqueia como menor", Safeguards.Check(Decl(AgeAnswer.Under18, true, p), p) == GateResult.MinorBlocked);
            Check("não tenho certeza: bloqueia como menor", Safeguards.Check(Decl(AgeAnswer.NotSure, true, p), p) == GateResult.MinorBlocked);
            Check("adulto sem titularidade: bloqueia", Safeguards.Check(Decl(AgeAnswer.Adult, false, p), p) == GateResult.OwnershipMissing);
            Check("adulto com titularidade: liberado", Safeguards.Check(Decl(AgeAnswer.Adult, true, p), p) == GateResult.Ok);
            Check("declaração nula: bloqueia", Safeguards.Check(null, p) == GateResult.AgeMissing);
            foreach (GateResult g in Enum.GetValues(typeof(GateResult)))
                if (g != GateResult.Ok) Check("mensagem clara para " + g, Safeguards.Message(g).StartsWith("Nada foi enviado"), Safeguards.Message(g));
            Check("mensagem de menor aponta os canais", Safeguards.Message(GateResult.MinorBlocked).Contains("Take It Down") && Safeguards.Message(GateResult.MinorBlocked).Contains("SaferNet"));
        }

        private static void DeclarationIsBoundToOnePhotoAndOneSend()
        {
            string a = TempPhoto(12), b = TempPhoto(13);
            var d = Decl(AgeAnswer.Adult, true, a);
            Check("outra foto: recusa", Safeguards.Check(d, b) == GateResult.WrongPhoto);
            Check("mesma foto (maiúsculas diferentes): aceita", Safeguards.Check(d, a.ToUpperInvariant()) == GateResult.Ok);
            Check("segundo envio com a mesma declaração: recusa", Safeguards.Check(d, a) == GateResult.AlreadyUsed);
        }

        private static void MinorChannelsAreOfficialCatalogEntries()
        {
            var ch = Safeguards.MinorChannels();
            Check("três canais: Take It Down, SaferNet Denúncia, Canal de Ajuda",
                ch.Count == 3 && ch.Select(c => c.Id).SequenceEqual(new[] { "take-it-down", "safernet-denuncie", "safernet-helpline" }));
            Check("todos do catálogo verificado e https", ch.All(c => Privora.Core.ResourceCatalog.IsAllowedUrl(c.Url) && c.Url.StartsWith("https://")));
        }

        private static void MinorNeverReadsPhotoOrSends()
        {
            HelperCore.ReadKey = t => FakeKey;
            var calls = Fake(i => R(200, "{}"));
            foreach (var age in new[] { AgeAnswer.Under18, AgeAnswer.NotSure, AgeAnswer.NotAnswered })
            {
                int reads = 0, asks = 0;
                var o = HelperCore.SearchDeclaredPhoto(Decl(age, true, "x.jpg"), "x.jpg", p => { reads++; return Jpeg(3); }, () => { asks++; return true; });
                Check("idade " + age + ": não lê a foto, não pergunta, 0 requisições", reads == 0 && asks == 0 && calls.Count == 0 &&
                    o.State == (age == AgeAnswer.NotAnswered ? SearchState.DeclarationMissing : SearchState.MinorBlocked), o.State.ToString());
            }
            var m = HelperCore.SearchDeclaredPhoto(Decl(AgeAnswer.Under18, true, "x.jpg"), "x.jpg", p => Jpeg(3), () => true);
            Check("mensagem de menor: canais oficiais, não é 'nenhuma correspondência'", HelperCore.Message(m).Contains("Take It Down") && !HelperCore.Message(m).Contains("nenhuma correspondência"));
        }

        private static void MissingOwnershipNeverReadsOrSends()
        {
            HelperCore.ReadKey = t => FakeKey;
            var calls = Fake(i => R(200, "{}"));
            int reads = 0;
            var o = HelperCore.SearchDeclaredPhoto(Decl(AgeAnswer.Adult, false, "x.jpg"), "x.jpg", p => { reads++; return Jpeg(3); }, () => true);
            Check("sem titularidade: não lê, 0 requisições, estado de declaração", reads == 0 && calls.Count == 0 && o.State == SearchState.DeclarationMissing);
            var w = HelperCore.SearchDeclaredPhoto(Decl(AgeAnswer.Adult, true, "outra.jpg"), "x.jpg", p => { reads++; return Jpeg(3); }, () => true);
            Check("declaração de outra foto: não lê, 0 requisições", reads == 0 && calls.Count == 0 && w.State == SearchState.DeclarationMissing);
        }

        private static void DeclaredSendAsksThenSendsOnce()
        {
            HelperCore.ReadKey = t => FakeKey;
            var calls = Fake(i => R(200, @"{""responses"":[{""webDetection"":{}}]}"));
            string x = TempPhoto(3);
            var d = Decl(AgeAnswer.Adult, true, x);
            int reads = 0;
            var no = HelperCore.SearchDeclaredPhoto(d, x, p => { reads++; return File.ReadAllBytes(p); }, () => false);
            Check("adulto + titular, recusa na confirmação: lê, 0 requisições", reads == 1 && calls.Count == 0 && no.State == SearchState.Cancelled);
            var again = HelperCore.SearchDeclaredPhoto(d, x, p => { reads++; return File.ReadAllBytes(p); }, () => true);
            Check("a mesma declaração não serve para um segundo envio", again.State == SearchState.DeclarationMissing && calls.Count == 0 && reads == 1);
            var ok = HelperCore.SearchDeclaredPhoto(Decl(AgeAnswer.Adult, true, x), x, File.ReadAllBytes, () => true);
            Check("declaração nova e confirmação: exatamente 1 requisição", calls.Count == 1 && ok.State == SearchState.NoMatches, ok.State + " " + calls.Count);
        }

        private static void ConfirmationsMentionInternationalTransfer()
        {
            string own = HelperCore.OwnPhotoConfirmation("foto.jpg", 120, 3);
            Check("busca da foto própria: avisa envio ao Google fora do Brasil", own.Contains("fora do Brasil") && own.Contains("Google"));
            Check("busca da foto própria: pergunta no fim", own.TrimEnd().EndsWith("Enviar agora?"));
            var multi = MultiSearch.ConfirmationText(Req(), MultiSearch.DefaultSources());
            Check("multibusca: avisa destinos fora do Brasil", multi.Contains("fora do Brasil"));
        }

        private static void MultiMinorNeverReadsOrSends()
        {
            Ready();
            var calls = Route(Wiki);
            int reads = 0, asks = 0;
            var o = MultiSearch.RunDeclared(Decl(AgeAnswer.NotSure, true, "x.jpg"), "x.jpg", p => { reads++; return Jpeg(21); }, Req(), MultiSearch.DefaultSources(),
                new HashSet<string>(AllIds), t => { asks++; return true; }, TimeSpan.FromSeconds(5));
            Check("menor: não lê, não pergunta, 0 requisições em todos os hosts", reads == 0 && asks == 0 && calls.Count == 0);
            Check("menor: toda fonte selecionada fica recusada com os canais oficiais",
                o.Sources.Count == AllIds.Length && o.Sources.All(s => s.State == SourceState.Refused && s.Detail.Contains("Take It Down")));
            string m = TempPhoto(21);
            var ok = MultiSearch.RunDeclared(Decl(AgeAnswer.Adult, true, m), m, p => { reads++; return File.ReadAllBytes(p); }, Req(), MultiSearch.DefaultSources(),
                new HashSet<string>(new[] { "commons" }), t => true, TimeSpan.FromSeconds(5));
            Check("adulto + titular: lê uma vez e pesquisa", reads == 1 && S(ok, "commons").State == SourceState.Found);
        }

        private static void StrictModeNeverCallsBillableEvenOnErrors()
        {
            Ready();
            var calls = Route(u => { throw new WebException("falha simulada", WebExceptionStatus.ConnectFailure); });
            var o = RunMultiSearch(Req(strict: true), AllIds);
            Check("modo estrito com rede falhando: 0 chamadas ao Google", Count(calls, "vision.googleapis.com") == 0 && S(o, "vision").State == SourceState.BlockedStrict);
            var bad = Req(strict: true); bad.Image = new byte[] { 1, 2, 3 };
            var o2 = RunMultiSearch(bad, AllIds);
            Check("modo estrito com foto inválida: 0 chamadas ao Google", Count(calls, "vision.googleapis.com") == 0 && S(o2, "vision").State == SourceState.BlockedStrict);
        }

        private static void BudgetIsReservedBeforeTheRequest()
        {
            string dir = Path.Combine(Path.GetTempPath(), "privora-orcamento-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string budget = Path.Combine(dir, "vision.bin");
            string saved = VisionBudget.PathOverride;
            VisionBudget.PathOverride = budget;
            try
            {
                HelperCore.ReadKey = t => FakeKey;
                long lengthSeenBySend = -1;
                var calls = Fake(i => { lengthSeenBySend = File.Exists(budget) ? new FileInfo(budget).Length : 0; return R(200, @"{""responses"":[{""webDetection"":{}}]}"); });
                var o = HelperCore.SearchOwnPhoto(Jpeg(5), () => true);
                Check("a tentativa já estava reservada quando o pedido saiu", calls.Count == 1 && lengthSeenBySend == 8, "tamanho visto: " + lengthSeenBySend);
                var full = new List<byte>();
                long now = DateTime.UtcNow.Ticks;
                for (int i = 0; i < 900; i++) full.AddRange(BitConverter.GetBytes(now - 900 + i));
                File.WriteAllBytes(budget, full.ToArray());
                var blocked = HelperCore.SearchOwnPhoto(Jpeg(5), () => true);
                Check("sem reserva (900 em 32 dias): bloqueado, nenhum pedido sai", blocked.State == SearchState.BudgetBlocked && calls.Count == 1, blocked.State.ToString());
            }
            finally { VisionBudget.PathOverride = saved; try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        private static void FormGatesAgeAndOwnership()
        {
            using (var f = new HelperForm(t => true))
            {
                var all = Flatten(f).ToList();
                Func<string, Control> find = n => all.FirstOrDefault(c => c.Name == n);
                foreach (var prefix in new[] { "photo", "multi" })
                {
                    var adult = find(prefix + "-age-adult") as RadioButton;
                    var minor = find(prefix + "-age-minor") as RadioButton;
                    var unsure = find(prefix + "-age-unsure") as RadioButton;
                    var owner = find(prefix + "-owner") as CheckBox;
                    Check(prefix + ": pergunta de idade com 3 opções e declaração de titularidade", adult != null && minor != null && unsure != null && owner != null);
                    if (adult == null || minor == null || owner == null) continue;
                    Check(prefix + ": nada marcado no início", !adult.Checked && !minor.Checked && !unsure.Checked && !owner.Checked);
                    f.SetPhotoForTest(prefix, @"C:\sintetico\a.jpg");
                    var search = find(prefix == "photo" ? "searchPhoto" : "multiSearch") as Button;
                    Check(prefix + ": com foto, sem idade e titularidade: busca desligada", !search.Enabled);
                    minor.Checked = true; owner.Checked = true;
                    Check(prefix + ": menor: busca desligada e canais oficiais mostrados", !search.Enabled && f.MinorHelpShown(prefix));
                    adult.Checked = true;
                    Check(prefix + ": adulto + titular: busca ligada, canais escondidos", search.Enabled && !f.MinorHelpShown(prefix));
                    f.ResetDeclaration(prefix);
                    Check(prefix + ": depois de um envio, idade e titularidade voltam a ficar em branco", !adult.Checked && !minor.Checked && !unsure.Checked && !owner.Checked && !search.Enabled);
                }
            }
        }
    }
}
