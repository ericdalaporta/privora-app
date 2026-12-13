using System;
using System.Collections.Generic;
using System.Linq;

namespace Privora.Core
{
    /// <summary>One step of the guided removal checklist. Url is set only for a verified https catalog address.</summary>
    public sealed class ChecklistStep
    {
        public string Id;
        public string Title;
        public string What;        // what to do, in plain words
        public string Channel;     // RemovalRequest.Channel when the step is registered
        public string Url;         // verified https address from the catalog, or null
        public string SiteName;    // catalog name, for the "open official site" confirmation
        public string LinkNote;    // why there is (or is not) a link
        public string TemplateId;  // NoticeTemplates id, when the step is a letter
    }

    /// <summary>
    /// Etapa 5: guided removal for intimate-image cases. The Privora sends nothing: each step opens an official site only
    /// after a click (and the app's confirmation) or points to a text template; a step counts as done when a request with
    /// its channel is registered. Legal provisions are cited only as "a confirmar por advogado(a)".
    /// </summary>
    public static class RemovalChecklist
    {
        public const string LegalNote =
            "Possíveis fundamentos, a confirmar por advogado(a): Marco Civil da Internet (Lei 12.965/2014), art. 21; " +
            "Código Penal, art. 218-C; LGPD (Lei 13.709/2018). O Privora não dá orientação jurídica.";

        private const string Unverified = "Endereço a verificar: o Privora só mostra links do catálogo verificados com https.";

        public static List<ChecklistStep> For(Incident inc)
        {
            if (inc == null) return new List<ChecklistStep>();
            return Build(inc.Type, inc.Platform, id => ResourceCatalog.Entries.FirstOrDefault(e => e.Id == id));
        }

        /// <summary>Steps for a case type; the lookup is injectable so tests can simulate unverified entries.</summary>
        public static List<ChecklistStep> Build(IncidentType type, string platform, Func<string, ResourceEntry> lookup)
        {
            var steps = new List<ChecklistStep>();
            if (type != IncidentType.IntimateImageNonConsensual) return steps;
            string p = (platform ?? "").Trim();

            steps.Add(FromCatalog(lookup("google-ncei"), "google-ncei", "Pedir a remoção dos resultados da Pesquisa Google",
                "Use o formulário oficial do Google para imagens íntimas divulgadas sem consentimento. Ele tira o endereço dos resultados de busca, não do site que hospeda a imagem.",
                "Google: remoção de conteúdo sexual pessoal da Pesquisa"));
            steps.Add(FromCatalog(lookup("stopncii"), "stopncii", "Criar um hash no StopNCII.org",
                "O StopNCII gera no seu aparelho uma impressão digital da imagem e a compartilha com plataformas participantes, que podem bloquear novas publicações. Segundo o serviço, a imagem não sai do aparelho. Só para maiores de 18 anos.",
                "StopNCII.org"));
            steps.Add(new ChecklistStep
            {
                Id = "plataforma",
                Title = p.Length > 0 ? "Denunciar na plataforma: " + p : "Denunciar na plataforma onde a imagem está",
                What = "Use a denúncia de conteúdo íntimo sem consentimento da própria plataforma. Informe o endereço exato de cada publicação e não anexe a imagem.",
                Channel = p.Length > 0 ? "Denúncia na plataforma: " + p : "Denúncia na plataforma",
                LinkNote = "Endereço da denúncia: a verificar na central de ajuda da plataforma. O Privora não tem um endereço verificado para cada plataforma."
            });
            steps.Add(new ChecklistStep
            {
                Id = "art21",
                Title = "Notificar o provedor (Marco Civil, art. 21)",
                What = "Gere a notificação em Mais > Modelos de texto, revise e envie pelo canal oficial do provedor que hospeda o conteúdo. Fundamento a confirmar por advogado(a).",
                Channel = "Notificação ao provedor (Marco Civil, art. 21)",
                LinkNote = "Sem link: é um texto que você revisa e envia.",
                TemplateId = NoticeTemplates.Art21
            });
            steps.Add(FromCatalog(lookup("safernet-denuncie"), "safernet-denuncie", "Denunciar à SaferNet Brasil",
                "A Central Nacional de Denúncias recebe denúncias anônimas e as encaminha às autoridades. Informe os endereços; não envie a imagem.",
                "SaferNet: Central Nacional de Denúncias"));
            return steps;
        }

        private static ChecklistStep FromCatalog(ResourceEntry e, string id, string title, string what, string channel)
        {
            bool ok = e != null && !string.IsNullOrEmpty(e.Url) && e.Url.StartsWith("https://", StringComparison.Ordinal) && !string.IsNullOrEmpty(e.VerifiedOn);
            return new ChecklistStep
            {
                Id = id, Title = title, What = what, Channel = channel,
                Url = ok ? e.Url : null,
                SiteName = e != null ? e.Name : title,
                LinkNote = ok ? "Site oficial (" + ResourceCatalog.Host(e.Url) + "), verificado em " + e.VerifiedOn + "." : Unverified
            };
        }

        private static string Key(string channel) { return (channel ?? "").Trim().ToUpperInvariant(); }

        public static bool IsDone(Incident inc, ChecklistStep s)
        {
            string k = Key(s.Channel);
            return inc.Requests.Any(r => Key(r.Channel) == k);
        }

        public static int DoneCount(Incident inc) { return For(inc).Count(s => IsDone(inc, s)); }

        /// <summary>A draft request for the step; the person fills the dates and the protocol after sending.</summary>
        public static RemovalRequest NewRequest(ChecklistStep s)
        {
            return new RemovalRequest { Channel = s.Channel, Status = RequestStatus.Draft, Notes = "Criado pelo checklist de remoção. Preencha a data de envio, o protocolo e o prazo depois de enviar." };
        }
    }
}
