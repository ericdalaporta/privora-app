using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Privora.Core
{
    /// <summary>What the person tells the lawyer at export time. Never stored by Privora.</summary>
    public sealed class DossierInputs
    {
        public string PersonName = "";
        public string Contact = "";
        public bool WantsRemoval;
        public bool WantsCriminal;
        public bool WantsCompensation;
        public bool WantsGuidance;
        public string Notes = "";
    }

    public sealed class LegalReference
    {
        public string Law;        // e.g. "Lei 12.965/2014 (Marco Civil da Internet), art. 21"
        public string Summary;    // what the provision says, in plain words
        public string Relevance;  // why it may matter for this case type
        public string Source;     // how it was checked (see RESEARCH.md §3)
    }

    public sealed class FactItem
    {
        public DateTime Date;
        public string Text;
    }

    /// <summary>
    /// "Dossiê para advogado": an HTML document that organizes the case for a lawyer. It never embeds images nor full
    /// file paths (ADR-0008) and states clearly that it is not legal advice or certified evidence.
    /// </summary>
    public static class Dossier
    {
        private const string Planalto = "texto oficial lido no Planalto em 2026-12-11 (RESEARCH.md §3)";

        private static readonly LegalReference Art21 = new LegalReference
        {
            Law = "Lei 12.965/2014 (Marco Civil da Internet), art. 21",
            Summary = "O provedor que exibe conteúdo de terceiros responde subsidiariamente se, depois de notificado pela pessoa retratada ou por seu representante, não remover com diligência imagens, vídeos ou outros materiais de nudez ou atos sexuais de caráter privado divulgados sem autorização. A notificação deve permitir identificar especificamente o material e verificar a legitimidade de quem pede.",
            Relevance = "Base da notificação extrajudicial à plataforma (modelo disponível no Privora).",
            Source = Planalto
        };

        private static readonly LegalReference Art19 = new LegalReference
        {
            Law = "Lei 12.965/2014 (Marco Civil da Internet), art. 19",
            Summary = "Regra geral: o provedor de aplicações só responde por conteúdo de terceiros se descumprir ordem judicial específica de remoção.",
            Relevance = "Pode indicar quando é necessária ordem judicial. O julgamento do STF (Tema 987, 2025) que alterou esse regime não foi verificado pelo Privora: confirme o entendimento atual.",
            Source = Planalto
        };

        private static readonly LegalReference Cp218C = new LegalReference
        {
            Law = "Decreto-Lei 2.848/1940 (Código Penal), art. 218-C, incluído pela Lei 13.718/2018",
            Summary = "Crime de oferecer, trocar, vender, publicar ou divulgar, por qualquer meio, cena de sexo, nudez ou pornografia sem o consentimento da vítima. Pena de reclusão de 1 a 5 anos, aumentada de 1/3 a 2/3 se o autor teve relação íntima com a vítima ou agiu por vingança ou humilhação.",
            Relevance = "Pode fundamentar boletim de ocorrência e ação penal.",
            Source = Planalto
        };

        private static readonly LegalReference Lgpd = new LegalReference
        {
            Law = "Lei 13.709/2018 (LGPD), art. 5º, II, e art. 18",
            Summary = "Dado sobre vida sexual é dado pessoal sensível (art. 5º, II). O titular tem direito, entre outros, à eliminação de dados tratados sem base legal (art. 18).",
            Relevance = "Pode apoiar pedidos de eliminação a quem trata os dados.",
            Source = Planalto
        };

        private static readonly LegalReference LgpdGeneral = new LegalReference
        {
            Law = "Lei 13.709/2018 (LGPD), art. 18",
            Summary = "Lista direitos do titular de dados, como confirmação, acesso, correção e eliminação de dados tratados em desconformidade com a lei.",
            Relevance = "Pode apoiar pedidos a quem expôs ou trata os dados pessoais.",
            Source = Planalto
        };

        /// <summary>Provisions the person may want the lawyer to look at. Only provisions checked in official text.</summary>
        public static List<LegalReference> References(IncidentType type)
        {
            switch (type)
            {
                case IncidentType.IntimateImageNonConsensual:
                    return new List<LegalReference> { Art21, Cp218C, Lgpd };
                case IncidentType.FakeOrManipulatedImage:
                    return new List<LegalReference> { Art21, Lgpd, Art19 };
                case IncidentType.PersonalDataExposure:
                    return new List<LegalReference> { LgpdGeneral, Art19 };
                default:
                    return new List<LegalReference> { Art19 };
            }
        }

        public static string ReferencesNote(IncidentType type)
        {
            if (type == IncidentType.FakeOrManipulatedImage)
                return "Para imagens falsas (deepfake), a aplicação do art. 21 e de outros tipos penais precisa ser avaliada pelo advogado.";
            if (type == IncidentType.HarassmentOrThreat)
                return "Ameaça, chantagem e assédio podem ter enquadramento penal próprio, que o Privora não verificou. O advogado indica as normas aplicáveis.";
            return "Lista não exaustiva. O advogado indica as normas aplicáveis ao caso.";
        }

        /// <summary>Everything dated in the case, oldest first.</summary>
        public static List<FactItem> Chronology(Incident inc)
        {
            var list = new List<FactItem>();
            if (inc.DiscoveredOn.HasValue)
                list.Add(new FactItem { Date = inc.DiscoveredOn.Value.Date, Text = "A pessoa tomou conhecimento da publicação." });
            foreach (var t in inc.Timeline)
                list.Add(new FactItem { Date = t.Date.Date, Text = Labels.Of(t.Kind) + ": " + t.Text });
            foreach (var r in inc.Requests)
            {
                if (r.SubmittedOn.HasValue)
                    list.Add(new FactItem { Date = r.SubmittedOn.Value.Date, Text = "Pedido enviado a " + Or(r.Channel, "canal não informado") +
                        (r.Protocol.Length > 0 ? " (protocolo " + r.Protocol + ")" : "") + ". Situação atual: " + Labels.Of(r.Status) + "." });
            }
            foreach (var e in inc.Evidence)
                list.Add(new FactItem { Date = e.RegisteredUtc.ToLocalTime().Date, Text = "Evidência registrada no Privora: " + e.FileName + "." });
            // stable sort keeps the order above for facts on the same day
            return list.Select((f, i) => new { f, i }).OrderBy(x => x.f.Date).ThenBy(x => x.i).Select(x => x.f).ToList();
        }

        /// <summary>What is still missing for a lawyer to act, in plain words.</summary>
        public static List<string> Missing(Incident inc, IDictionary<EvidenceRef, EvidenceService.VerifyResult> integrity, DateTime today)
        {
            var m = new List<string>();
            bool intimate = inc.Type == IncidentType.IntimateImageNonConsensual || inc.Type == IncidentType.FakeOrManipulatedImage;
            if (!inc.DiscoveredOn.HasValue) m.Add("Informar a data em que a pessoa soube da publicação.");
            if (inc.Description.Trim().Length == 0) m.Add("Descrever em poucas linhas o que aconteceu.");
            if (inc.Links.Count == 0) m.Add("Anotar o endereço (URL) exato de cada publicação e do perfil que publicou.");
            if (inc.Evidence.Count == 0)
                m.Add(intimate
                    ? "Fazer capturas de tela que mostrem o endereço, o perfil e a data (não é preciso mostrar a parte íntima) e registrá-las em Evidências."
                    : "Fazer capturas de tela que mostrem o conteúdo, o endereço e a data e registrá-las em Evidências.");
            foreach (var e in inc.Evidence)
            {
                EvidenceService.VerifyResult v;
                if (integrity == null || !integrity.TryGetValue(e, out v)) continue;
                if (v == EvidenceService.VerifyResult.Changed) m.Add("O arquivo \"" + e.FileName + "\" mudou depois do registro: localize o original.");
                else if (v == EvidenceService.VerifyResult.Missing) m.Add("O arquivo \"" + e.FileName + "\" não está mais no local registrado: localize-o ou registre-o de novo.");
                else if (v == EvidenceService.VerifyResult.Unreadable) m.Add("Não foi possível ler o arquivo \"" + e.FileName + "\": confira se ele continua acessível.");
            }
            if (inc.Requests.Count == 0)
                m.Add(inc.Type == IncidentType.IntimateImageNonConsensual
                    ? "Notificar a plataforma (modelo do Marco Civil, art. 21, em Mais > Modelos de texto) e registrar o protocolo."
                    : "Registrar os pedidos de remoção ou denúncias enviados, com protocolo.");
            foreach (var r in inc.Requests)
                if (r.IsPending && r.DueOn.HasValue && r.DueOn.Value.Date < today.Date)
                    m.Add("Pedido a " + Or(r.Channel, "canal não informado") + " venceu em " + Labels.Date(r.DueOn) + " sem resposta registrada.");
            m.Add("Avaliar com o advogado a preservação formal da prova, por exemplo, ata notarial em cartório.");
            return m;
        }

        public static string IntegrityLabel(EvidenceService.VerifyResult? v)
        {
            if (!v.HasValue) return "não verificado";
            switch (v.Value)
            {
                case EvidenceService.VerifyResult.Matches: return "inalterado";
                case EvidenceService.VerifyResult.Changed: return "ALTERADO desde o registro";
                case EvidenceService.VerifyResult.Missing: return "não encontrado no local registrado";
                default: return "não foi possível ler";
            }
        }

        public static IDictionary<EvidenceRef, EvidenceService.VerifyResult> VerifyAll(Incident inc, Func<EvidenceRef, EvidenceService.VerifyResult> verify)
        {
            var d = new Dictionary<EvidenceRef, EvidenceService.VerifyResult>();
            foreach (var e in inc.Evidence) d[e] = verify(e);
            return d;
        }

        public static string Html(Incident inc, DossierInputs input, DateTime generatedLocal, IDictionary<EvidenceRef, EvidenceService.VerifyResult> integrity)
        {
            input = input ?? new DossierInputs();
            var E = (Func<string, string>)ReportExporter.E;
            bool intimate = inc.Type == IncidentType.IntimateImageNonConsensual || inc.Type == IncidentType.FakeOrManipulatedImage;
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\">");
            sb.Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\">");
            sb.Append("<title>Dossiê para advogado — ").Append(E(inc.Title)).Append("</title>");
            sb.Append("<style>body{font-family:Segoe UI,Arial,sans-serif;max-width:860px;margin:24px auto;padding:0 16px;color:#1b1f24;line-height:1.5}" +
                      "h1{font-size:24px;margin-bottom:4px}h2{font-size:18px;border-bottom:1px solid #ccd;padding-bottom:4px;margin-top:28px;page-break-after:avoid}" +
                      "table{border-collapse:collapse;width:100%}th,td{border:1px solid #ccd;padding:6px 8px;text-align:left;vertical-align:top;font-size:14px}" +
                      "th{background:#f1f3f6}.muted{color:#555;font-size:13px}.mono{font-family:Consolas,monospace;word-break:break-all}" +
                      ".note{border-left:4px solid #7a5af5;background:#f4f1fe;padding:8px 12px}tr{page-break-inside:avoid}" +
                      "@media print{.noprint{display:none}}</style></head><body>");
            sb.Append("<h1>Dossiê do caso para advogado(a)</h1>");
            sb.Append("<p><strong>").Append(E(Or(inc.Title, "(sem nome)"))).Append("</strong></p>");
            sb.Append("<p class=\"muted\">Gerado pelo Privora ").Append(E(AppInfoVersion)).Append(" em ").Append(E(generatedLocal.ToString("dd/MM/yyyy HH:mm", Labels.PtBr)))
              .Append(". Documento organizado pela própria pessoa. Não é parecer jurídico, laudo pericial nem prova com certificação de data.</p>");

            sb.Append("<h2>1. Quem apresenta</h2><table>");
            Row(sb, "Nome", Or(input.PersonName.Trim(), "não informado neste documento"));
            Row(sb, "Contato", Or(input.Contact.Trim(), "não informado neste documento"));
            sb.Append("</table><p class=\"muted\">Para que o advogado atue em nome da pessoa, normalmente é necessária procuração. O Privora não gera procuração.</p>");

            sb.Append("<h2>2. O que a pessoa deseja</h2>");
            var wants = new List<string>();
            if (input.WantsRemoval) wants.Add("Remover o conteúdo e impedir novas publicações");
            if (input.WantsCriminal) wants.Add("Responsabilizar criminalmente quem divulgou");
            if (input.WantsCompensation) wants.Add("Avaliar indenização");
            if (input.WantsGuidance) wants.Add("Receber orientação sobre os próximos passos");
            if (wants.Count == 0) sb.Append("<p class=\"muted\">Não informado.</p>");
            else { sb.Append("<ul>"); foreach (var w in wants) sb.Append("<li>").Append(E(w)).Append("</li>"); sb.Append("</ul>"); }
            if (input.Notes.Trim().Length > 0) sb.Append("<p>").Append(Multiline(input.Notes.Trim())).Append("</p>");

            sb.Append("<h2>3. Resumo</h2><table>");
            Row(sb, "Tipo de situação", Labels.Of(inc.Type));
            Row(sb, "Plataforma ou site", inc.Platform);
            Row(sb, "Situação do caso", Labels.Of(inc.Status));
            Row(sb, "A pessoa soube em", Labels.Date(inc.DiscoveredOn));
            Row(sb, "Caso registrado em", Labels.LocalDateTime(inc.CreatedUtc));
            Row(sb, "Endereços informados", inc.Links.Count.ToString());
            Row(sb, "Pedidos registrados", inc.Requests.Count.ToString());
            Row(sb, "Evidências registradas", inc.Evidence.Count.ToString());
            sb.Append("</table>");

            sb.Append("<h2>4. Relato da pessoa</h2>");
            sb.Append(inc.Description.Trim().Length == 0 ? "<p class=\"muted\">Não preenchido.</p>" : "<p>" + Multiline(inc.Description.Trim()) + "</p>");

            sb.Append("<h2>5. Fatos em ordem cronológica</h2>");
            var facts = Chronology(inc);
            if (facts.Count == 0) sb.Append("<p class=\"muted\">Nenhum fato com data registrado.</p>");
            else
            {
                sb.Append("<table><tr><th>Data</th><th>Fato</th></tr>");
                foreach (var f in facts) sb.Append("<tr><td>").Append(Labels.Date(f.Date)).Append("</td><td>").Append(Multiline(f.Text)).Append("</td></tr>");
                sb.Append("</table>");
            }

            sb.Append("<h2>6. Onde o conteúdo foi encontrado</h2>");
            sb.Append("<p class=\"muted\">Endereços informados pela pessoa. O Privora não acessa esses endereços nem confirma se continuam no ar.</p>");
            if (inc.Links.Count == 0) sb.Append("<p class=\"muted\">Nenhum endereço registrado.</p>");
            else { sb.Append("<ol>"); foreach (var l in inc.Links) sb.Append("<li class=\"mono\">").Append(E(l)).Append("</li>"); sb.Append("</ol>"); }
            if (inc.UncheckedLinks.Count > 0)
            {
                sb.Append("<h3>Endereços importados do auxiliar, não conferidos</h3><p class=\"muted\">Resultados de busca de terceiros. A pessoa ainda não abriu nem confirmou que mostram o conteúdo: confira antes de usar.</p><ol>");
                foreach (var l in inc.UncheckedLinks) sb.Append("<li class=\"mono\">").Append(E(l)).Append("</li>");
                sb.Append("</ol>");
            }

            sb.Append("<h2>7. Pedidos de remoção e respostas</h2>");
            if (inc.Requests.Count == 0) sb.Append("<p class=\"muted\">Nenhum pedido registrado.</p>");
            else
            {
                sb.Append("<table><tr><th>Canal</th><th>Enviado em</th><th>Protocolo</th><th>Prazo</th><th>Situação</th><th>Observações</th></tr>");
                foreach (var r in inc.Requests)
                    sb.Append("<tr><td>").Append(E(r.Channel)).Append("</td><td>").Append(Labels.Date(r.SubmittedOn))
                      .Append("</td><td>").Append(E(r.Protocol)).Append("</td><td>").Append(Labels.Date(r.DueOn))
                      .Append("</td><td>").Append(E(Labels.Of(r.Status))).Append("</td><td>").Append(Multiline(r.Notes)).Append("</td></tr>");
                sb.Append("</table>");
            }

            sb.Append("<h2>8. Provas registradas</h2>");
            if (intimate)
                sb.Append("<p class=\"note\">O material íntimo não está neste documento. Os arquivos ficam com a pessoa e podem ser apresentados por meio seguro, se necessário.</p>");
            if (inc.Evidence.Count == 0) sb.Append("<p class=\"muted\">Nenhuma evidência registrada.</p>");
            else
            {
                sb.Append("<p class=\"muted\">Registro por referência: o Privora não copia os arquivos. O SHA-256 é uma impressão digital do arquivo; se o arquivo mudar, ela muda. A coluna \"Conferência\" mostra o resultado no momento em que este documento foi gerado.</p>");
                sb.Append("<table><tr><th>Arquivo</th><th>Tamanho</th><th>SHA-256</th><th>Registrado em</th><th>Arquivo modificado em</th><th>Conferência</th><th>Nota</th></tr>");
                foreach (var e in inc.Evidence)
                {
                    EvidenceService.VerifyResult v;
                    EvidenceService.VerifyResult? vr = integrity != null && integrity.TryGetValue(e, out v) ? (EvidenceService.VerifyResult?)v : null;
                    sb.Append("<tr><td>").Append(E(e.FileName)).Append("</td><td>").Append(E(Labels.Size(e.SizeBytes)))
                      .Append("</td><td class=\"mono\">").Append(E(e.Sha256)).Append("</td><td>").Append(E(Labels.LocalDateTime(e.RegisteredUtc)))
                      .Append("</td><td>").Append(E(KnownDate(e.FileLastWriteUtc))).Append("</td><td>").Append(E(IntegrityLabel(vr)))
                      .Append("</td><td>").Append(Multiline(e.Note)).Append("</td></tr>");
                }
                sb.Append("</table>");
            }

            var confirmed = inc.Matches.Where(m => m.Confirmed).ToList();
            if (confirmed.Count > 0)
            {
                // Same picture, several origins: grouped by SHA-256. No file names or paths (they may reveal the person or the content).
                var groups = ProtectionDossier.Groups(confirmed);
                sb.Append("<h3>Cópias confirmadas pela pessoa</h3>");
                sb.Append("<p class=\"muted\">Achadas em pastas deste computador e conferidas pela pessoa (\"é esta foto\"). Semelhança visual não é prova automática. Sem nomes de arquivo nem caminhos.</p>");
                sb.Append("<table><tr><th>Imagem</th><th>SHA-256</th><th>Tamanho</th><th>Origens</th><th>Endereços informados</th></tr>");
                int gi = 0;
                foreach (var g in groups)
                {
                    gi++;
                    sb.Append("<tr><td>").Append(gi).Append("</td><td class=\"mono\">").Append(E(g.Sha256)).Append("</td><td>").Append(E(Labels.Size(g.SizeBytes)))
                      .Append("</td><td>").Append(g.Files.Count).Append(" arquivo(s)</td><td>");
                    if (g.Urls.Count == 0) sb.Append("Nenhum endereço informado.");
                    foreach (var u in g.Urls) sb.Append("<span class=\"mono\">").Append(E(u.Url)).Append("</span> — ").Append(E(ProtectionDossier.KindLabel(u.Kind))).Append("<br>");
                    sb.Append("</td></tr>");
                }
                sb.Append("</table>");
            }

            sb.Append("<h2>9. Normas que podem ser relevantes</h2>");
            sb.Append("<p class=\"muted\">Referências para análise do advogado, não para conclusão jurídica. ").Append(E(ReferencesNote(inc.Type))).Append("</p>");
            sb.Append("<table><tr><th>Norma</th><th>O que diz</th><th>Por que pode importar</th></tr>");
            foreach (var r in References(inc.Type))
                sb.Append("<tr><td>").Append(E(r.Law)).Append("</td><td>").Append(E(r.Summary)).Append("</td><td>").Append(E(r.Relevance))
                  .Append("<br><span class=\"muted\">Fonte: ").Append(E(r.Source)).Append("</span></td></tr>");
            sb.Append("</table>");

            sb.Append("<h2>10. O que ainda falta</h2><ul>");
            foreach (var item in Missing(inc, integrity, generatedLocal.Date)) sb.Append("<li>").Append(E(item)).Append("</li>");
            sb.Append("</ul>");

            sb.Append("<p class=\"muted\">Se a pessoa não puder pagar advogado, a Defensoria Pública do seu estado pode orientar gratuitamente.</p>");
            sb.Append("<p class=\"muted noprint\">Para gerar PDF, use Imprimir → Salvar como PDF no navegador.</p>");
            sb.Append("</body></html>");
            return sb.ToString();
        }

        /// <summary>Set by the app at start (Privora.Core has no reference to the exe).</summary>
        public static string AppInfoVersion = typeof(Dossier).Assembly.GetName().Version.ToString(3);

        internal static string KnownDate(DateTime utc)
        {
            return utc.Year < 1980 ? "—" : Labels.LocalDateTime(utc);
        }

        private static string Or(string s, string fallback) { return string.IsNullOrEmpty(s) ? fallback : s; }

        private static void Row(StringBuilder sb, string k, string v)
        {
            sb.Append("<tr><th>").Append(ReportExporter.E(k)).Append("</th><td>").Append(ReportExporter.E(string.IsNullOrEmpty(v) ? "—" : v)).Append("</td></tr>");
        }

        private static string Multiline(string s) { return ReportExporter.E(s ?? "").Replace("\r\n", "\n").Replace("\n", "<br>"); }
    }

    /// <summary>Plain-language guide to keeping evidence (Mais > Como guardar provas). Not legal advice.</summary>
    public static class EvidenceGuide
    {
        public sealed class Section
        {
            public string Title;
            public string[] Items;
        }

        public static readonly Section[] Sections =
        {
            new Section { Title = "Antes de denunciar, registre", Items = new[] {
                "O endereço (URL) completo de cada página onde a foto aparece. Copie da barra de endereço do navegador.",
                "O nome e o endereço do perfil ou usuário que publicou.",
                "A data e a hora em que você viu.",
                "Capturas de tela da página inteira, com o endereço e a data visíveis.",
                "Em caso de chantagem ou ameaça: capturas da conversa completa, com o número ou usuário de quem enviou." } },
            new Section { Title = "Se for uma imagem íntima", Items = new[] {
                "Você não precisa mostrar a parte íntima nas capturas: o endereço, o perfil e a data costumam bastar para identificar o material.",
                "Não anexe a imagem íntima em denúncias ou e-mails. A notificação do Marco Civil (art. 21) pede a identificação do material, e o endereço exato faz isso.",
                "Para tentar impedir novas publicações em plataformas participantes, use o StopNCII.org (maiores de 18 anos). Para fotos de quando você tinha menos de 18 anos, use o Take It Down." } },
            new Section { Title = "Guarde bem", Items = new[] {
                "Copie os arquivos para uma pasta só sua; de preferência, guarde uma cópia em um pendrive em local seguro.",
                "Não edite nem recorte as capturas originais: qualquer mudança altera a impressão digital (SHA-256). Se precisar de uma versão recortada, faça uma cópia.",
                "Registre cada arquivo em Meus casos > Evidências. O Privora guarda o nome, o tamanho e o SHA-256, não o arquivo." } },
            new Section { Title = "Prova mais forte", Items = new[] {
                "Uma captura de tela pode ser contestada. Um cartório pode lavrar ata notarial descrevendo o que aparece na página; há custo, que varia por estado.",
                "Converse com um advogado ou com a Defensoria Pública sobre a melhor forma de preservar a prova e sobre o boletim de ocorrência.",
                "Os registros de quem publicou ficam com as plataformas e, em geral, só são entregues por ordem judicial. Por isso a data e o endereço que você anota são importantes." } },
            new Section { Title = "Cuidados", Items = new[] {
                "Em caso de chantagem, não pague nem negocie sozinho(a). Guarde as mensagens e procure a polícia ou um canal de apoio.",
                "Não apague as conversas: elas são prova.",
                "Quando o caso estiver organizado, gere o Dossiê para advogado em Meus casos." } }
        };
    }
}
