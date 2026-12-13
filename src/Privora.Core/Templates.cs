using System;
using System.Collections.Generic;
using System.Text;

namespace Privora.Core
{
    public sealed class NoticeTemplate
    {
        public string Id;
        public string Name;
        public string WhenToUse;
    }

    /// <summary>Values typed at generation time. They are NOT stored by Privora.</summary>
    public sealed class NoticeInputs
    {
        public string RequesterName = "";
        public string ContactEmail = "";
        public string Recipient = "";
        public bool ActingAsRepresentative;
    }

    public sealed class NoticeResult
    {
        public string Subject;
        public string Body;
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Original pt-BR notice templates. Not legal advice; references were checked against the official law
    /// texts on planalto.gov.br on 2026-12-11 (Marco Civil art. 21). See RESEARCH.md.
    /// </summary>
    public static class NoticeTemplates
    {
        public const string Art21 = "marco-civil-art21";
        public const string PlatformReport = "denuncia-plataforma";
        public const string FollowUp = "acompanhamento";
        public const string Copyright = "uso-indevido-foto";

        public static readonly NoticeTemplate[] All =
        {
            new NoticeTemplate { Id = Art21, Name = "Notificação extrajudicial — Marco Civil, art. 21",
                WhenToUse = "Imagens, vídeos ou outros materiais com nudez ou atos sexuais de caráter privado divulgados sem autorização. Enviar ao provedor que hospeda o conteúdo." },
            new NoticeTemplate { Id = PlatformReport, Name = "Texto para formulário de denúncia da plataforma",
                WhenToUse = "Texto curto e objetivo para colar no campo de descrição de um formulário oficial de denúncia." },
            new NoticeTemplate { Id = FollowUp, Name = "Acompanhamento de pedido sem resposta",
                WhenToUse = "Quando um pedido já enviado passou do prazo sem resposta ou sem remoção." },
            new NoticeTemplate { Id = Copyright, Name = "Pedido de remoção de foto comum usada sem autorização",
                WhenToUse = "Fotos comuns (não íntimas) de sua autoria ou com sua imagem, publicadas por terceiros sem permissão, inclusive perfis falsos." }
        };

        public static NoticeResult Render(string templateId, Incident inc, NoticeInputs input, DateTime today)
        {
            if (inc == null) throw new ArgumentNullException("inc");
            if (input == null) input = new NoticeInputs();
            var r = new NoticeResult();
            string name = Blank(input.RequesterName, "[SEU NOME COMPLETO]");
            string email = Blank(input.ContactEmail, "[SEU E-MAIL DE CONTATO]");
            string recipient = Blank(input.Recipient, Blank(inc.Platform, "[NOME DA PLATAFORMA / PROVEDOR]"));
            string date = today.ToString("dd/MM/yyyy", Labels.PtBr);
            string links = LinksBlock(inc);
            string discovered = inc.DiscoveredOn.HasValue ? Labels.Date(inc.DiscoveredOn) : "[DATA EM QUE TOMOU CONHECIMENTO]";
            string role = input.ActingAsRepresentative
                ? name + ", na qualidade de representante legal da pessoa retratada [NOME DA PESSOA RETRATADA]"
                : name + ", pessoa retratada no material";
            var sb = new StringBuilder();

            switch (templateId)
            {
                case Art21:
                    r.Subject = "Notificação para remoção de conteúdo íntimo divulgado sem autorização (Lei 12.965/2014, art. 21)";
                    sb.AppendLine("A/C: " + recipient);
                    sb.AppendLine("Data: " + date);
                    sb.AppendLine();
                    sb.AppendLine("Eu, " + role + ", venho NOTIFICAR esse provedor, com fundamento no art. 21 da Lei nº 12.965/2014 (Marco Civil da Internet), para que torne indisponível, de forma diligente, o material de caráter privado contendo nudez ou atos sexuais divulgado sem minha autorização, localizado nos endereços abaixo:");
                    sb.AppendLine();
                    sb.AppendLine(links);
                    sb.AppendLine();
                    sb.AppendLine("Identificação específica do material (art. 21, parágrafo único): os endereços acima apontam diretamente para o conteúdo. [DESCREVA BREVEMENTE CADA ITEM, SEM ANEXAR O MATERIAL ÍNTIMO]");
                    sb.AppendLine();
                    sb.AppendLine("Legitimidade: declaro ser a pessoa retratada (ou seu representante legal) e não ter autorizado a divulgação. Tomei conhecimento da publicação em " + discovered + ". Posso comprovar minha identidade por meio seguro indicado por esse provedor.");
                    sb.AppendLine();
                    sb.AppendLine("Solicito ainda a confirmação do recebimento desta notificação, com número de protocolo, e a preservação dos registros relacionados à publicação para eventual uso pelas autoridades.");
                    sb.AppendLine();
                    sb.AppendLine("Contato: " + email);
                    sb.AppendLine();
                    sb.AppendLine("Atenciosamente,");
                    sb.AppendLine(name);
                    r.Warnings.Add("Nunca anexe o material íntimo a esta notificação. Use apenas os endereços (URLs) e descrições.");
                    r.Warnings.Add("Prefira o formulário oficial da plataforma, quando existir, e guarde o número de protocolo.");
                    r.Warnings.Add("Se a pessoa retratada tinha menos de 18 anos, use também o Take It Down e a SaferNet (veja Recursos oficiais).");
                    break;

                case PlatformReport:
                    r.Subject = "Denúncia: " + Labels.Of(inc.Type);
                    sb.AppendLine("Sou " + (input.ActingAsRepresentative ? "representante da pessoa afetada" : "a pessoa afetada") + " e solicito a remoção do conteúdo abaixo, publicado sem meu consentimento.");
                    sb.AppendLine("Tipo de violação: " + Labels.Of(inc.Type) + ".");
                    sb.AppendLine("Endereços:");
                    sb.AppendLine(links);
                    sb.AppendLine("Tomei conhecimento em " + discovered + ". Não autorizei esta publicação.");
                    if (inc.Type == IncidentType.IntimateImageNonConsensual)
                        sb.AppendLine("Trata-se de material íntimo divulgado sem autorização (Lei 12.965/2014, art. 21; Código Penal, art. 218-C).");
                    sb.AppendLine("Contato: " + email);
                    r.Warnings.Add("Cole este texto no formulário oficial da própria plataforma. O Privora não envia denúncias.");
                    break;

                case FollowUp:
                    r.Subject = "Acompanhamento de pedido de remoção sem resposta";
                    RemovalRequest last = null;
                    foreach (var req in inc.Requests) if (req.SubmittedOn.HasValue && (last == null || req.SubmittedOn > last.SubmittedOn)) last = req;
                    string sent = last != null ? Labels.Date(last.SubmittedOn) : "[DATA DO PEDIDO]";
                    string proto = last != null && last.Protocol.Length > 0 ? last.Protocol : "[NÚMERO DE PROTOCOLO]";
                    sb.AppendLine("A/C: " + recipient);
                    sb.AppendLine("Data: " + date);
                    sb.AppendLine();
                    sb.AppendLine("Em " + sent + " enviei pedido de remoção (protocolo " + proto + ") referente aos endereços abaixo, que permanecem disponíveis até esta data:");
                    sb.AppendLine();
                    sb.AppendLine(links);
                    sb.AppendLine();
                    sb.AppendLine("Reitero o pedido de remoção e solicito resposta sobre as providências adotadas.");
                    sb.AppendLine();
                    sb.AppendLine("Contato: " + email);
                    sb.AppendLine(name);
                    r.Warnings.Add("Se não houver resposta, considere buscar orientação jurídica (Defensoria Pública, OAB) e registrar boletim de ocorrência.");
                    break;

                case Copyright:
                    r.Subject = "Pedido de remoção de imagem publicada sem autorização";
                    sb.AppendLine("A/C: " + recipient);
                    sb.AppendLine("Data: " + date);
                    sb.AppendLine();
                    sb.AppendLine("Eu, " + name + ", solicito a remoção das publicações abaixo, que utilizam sem autorização fotografia(s) de minha autoria e/ou com minha imagem:");
                    sb.AppendLine();
                    sb.AppendLine(links);
                    sb.AppendLine();
                    sb.AppendLine("Não autorizei a reprodução nem o uso dessas imagens. [SE FOR PERFIL FALSO: a conta se passa por mim e pode enganar terceiros.]");
                    sb.AppendLine("Posso comprovar a autoria/identidade pelo meio seguro que indicarem.");
                    sb.AppendLine();
                    sb.AppendLine("Contato: " + email);
                    sb.AppendLine(name);
                    r.Warnings.Add("Para fotos íntimas, use o modelo do Marco Civil, art. 21, e não este.");
                    break;

                default:
                    throw new ArgumentException("Modelo desconhecido.", "templateId");
            }

            r.Body = sb.ToString().TrimEnd();
            r.Warnings.Add("Este texto é um ponto de partida e não constitui orientação jurídica. Revise antes de enviar.");
            r.Warnings.Add("Nenhum modelo garante a remoção: cada plataforma decide conforme suas regras e a lei.");
            return r;
        }

        private static string LinksBlock(Incident inc)
        {
            if (inc.Links.Count == 0) return "- [ENDEREÇO (URL) DO CONTEÚDO]";
            var sb = new StringBuilder();
            for (int i = 0; i < inc.Links.Count; i++)
            {
                if (i > 0) sb.AppendLine();
                sb.Append("- ").Append(inc.Links[i].Trim());
            }
            return sb.ToString();
        }

        private static string Blank(string v, string fallback)
        {
            return string.IsNullOrWhiteSpace(v) ? fallback : v.Trim();
        }
    }
}
