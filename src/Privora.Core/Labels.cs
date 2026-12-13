using System;
using System.Globalization;

namespace Privora.Core
{
    /// <summary>Portuguese (pt-BR) display labels for domain enums.</summary>
    public static class Labels
    {
        public static readonly CultureInfo PtBr = new CultureInfo("pt-BR");

        public static string Of(IncidentType t)
        {
            switch (t)
            {
                case IncidentType.IntimateImageNonConsensual: return "Imagem íntima divulgada sem consentimento";
                case IncidentType.FakeOrManipulatedImage: return "Imagem falsa ou manipulada (deepfake)";
                case IncidentType.ImpersonationProfile: return "Perfil falso / uso da minha identidade";
                case IncidentType.PhotoReusedWithoutPermission: return "Foto comum usada sem autorização";
                case IncidentType.HarassmentOrThreat: return "Ameaça, chantagem ou assédio";
                case IncidentType.PersonalDataExposure: return "Exposição de dados pessoais";
                default: return "Outro";
            }
        }

        public static string Of(IncidentStatus s)
        {
            switch (s)
            {
                case IncidentStatus.Open: return "Aberto";
                case IncidentStatus.InProgress: return "Em andamento";
                case IncidentStatus.WaitingResponse: return "Aguardando resposta";
                case IncidentStatus.Resolved: return "Resolvido";
                case IncidentStatus.Closed: return "Encerrado";
                default: return s.ToString();
            }
        }

        public static string Of(TimelineKind k)
        {
            switch (k)
            {
                case TimelineKind.Note: return "Anotação";
                case TimelineKind.Communication: return "Comunicação";
                case TimelineKind.Notification: return "Notificação recebida";
                case TimelineKind.Report: return "Denúncia / registro";
                default: return "Outro";
            }
        }

        public static string Of(RequestStatus s)
        {
            switch (s)
            {
                case RequestStatus.Draft: return "Rascunho (não enviado)";
                case RequestStatus.Submitted: return "Enviado";
                case RequestStatus.Acknowledged: return "Recebido pela plataforma";
                case RequestStatus.Removed: return "Conteúdo removido";
                case RequestStatus.Refused: return "Recusado";
                case RequestStatus.NoResponse: return "Sem resposta";
                default: return s.ToString();
            }
        }

        public static string Date(DateTime? d)
        {
            return d.HasValue ? d.Value.ToString("dd/MM/yyyy", PtBr) : "—";
        }

        public static string LocalDateTime(DateTime utc)
        {
            return utc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", PtBr);
        }

        public static string Size(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("F1", PtBr) + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("F1", PtBr) + " MB";
        }
    }
}
