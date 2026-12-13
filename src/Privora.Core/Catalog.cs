using System;
using System.Collections.Generic;
using System.Linq;

namespace Privora.Core
{
    public enum ResourceCategory { Prevention, Removal, Support, Reporting, Emergency }

    public sealed class ResourceEntry
    {
        public string Id;
        public string Name;
        public string Organization;
        public ResourceCategory Category;
        public string Url;          // null for phone-only services
        public string Phone;        // null when not applicable
        public string Description;
        public string WhoCanUse;
        public string WhatItReceives;
        public string Cost;
        public string Language;
        public string VerifiedOn;   // ISO date of last manual verification (see RESEARCH.md)
        public string Evidence;     // "fonte primária" or "fonte secundária"
    }

    /// <summary>
    /// Curated official channels. Privora only opens them in the browser after an explicit click (ADR-0004).
    /// Every URL must be re-verified before each release; see RESEARCH.md for sources.
    /// </summary>
    public static class ResourceCatalog
    {
        public static readonly IList<ResourceEntry> Entries = new List<ResourceEntry>
        {
            new ResourceEntry {
                Id = "emergencia-190", Name = "Polícia Militar — 190", Organization = "Governo (estados)", Category = ResourceCategory.Emergency,
                Phone = "190", Description = "Em caso de perigo imediato, ameaça ou extorsão em andamento.",
                WhoCanUse = "Qualquer pessoa no Brasil.", WhatItReceives = "Sua ligação.", Cost = "Gratuito", Language = "Português",
                VerifiedOn = "2026-12-11", Evidence = "conhecimento público; reconferir" },
            new ResourceEntry {
                Id = "ligue-180", Name = "Central de Atendimento à Mulher — Ligue 180", Organization = "Governo Federal", Category = ResourceCategory.Support,
                Phone = "180", Description = "Orientação e encaminhamento para mulheres em situação de violência, inclusive violência digital.",
                WhoCanUse = "Mulheres e pessoas que queiram denunciar violência contra mulheres.", WhatItReceives = "Sua ligação e o que você decidir relatar.",
                Cost = "Gratuito", Language = "Português", VerifiedOn = "2026-12-11", Evidence = "fonte secundária; reconferir" },
            new ResourceEntry {
                Id = "safernet-denuncie", Name = "Central Nacional de Denúncias", Organization = "SaferNet Brasil", Category = ResourceCategory.Reporting,
                Url = "https://new.safernet.org.br/denuncie/", Description = "Recebe denúncias anônimas de crimes e violações de direitos humanos na internet e as encaminha às autoridades.",
                WhoCanUse = "Qualquer pessoa.", WhatItReceives = "Os endereços e informações que você digitar no site da SaferNet.",
                Cost = "Gratuito", Language = "Português", VerifiedOn = "2026-12-11", Evidence = "fonte primária" },
            new ResourceEntry {
                Id = "safernet-helpline", Name = "Canal de Ajuda (Helpline)", Organization = "SaferNet Brasil", Category = ResourceCategory.Support,
                Url = "https://canaldeajuda.org.br/", Description = "Orientação online gratuita, anônima e sigilosa por chat ou e-mail com profissionais. Não recebe denúncias.",
                WhoCanUse = "Foco em crianças, adolescentes e responsáveis.", WhatItReceives = "O que você escrever no chat ou e-mail.",
                Cost = "Gratuito", Language = "Português", VerifiedOn = "2026-12-11", Evidence = "fonte primária" },
            new ResourceEntry {
                Id = "stopncii", Name = "StopNCII.org", Organization = "SWGfL (Reino Unido)", Category = ResourceCategory.Prevention,
                Url = "https://stopncii.org/", Description = "Gera no seu aparelho uma impressão digital (hash) de imagens íntimas e a compartilha com plataformas participantes, que podem bloquear novas publicações. A imagem não sai do seu aparelho, segundo o serviço.",
                WhoCanUse = "Maiores de 18 anos, para imagens íntimas suas.", WhatItReceives = "Apenas os hashes gerados no site deles e dados mínimos do caso. O Privora não envia nada.",
                Cost = "Gratuito", Language = "Vários idiomas", VerifiedOn = "2026-12-11", Evidence = "fonte secundária (FAQ oficial via busca)" },
            new ResourceEntry {
                Id = "take-it-down", Name = "Take It Down", Organization = "NCMEC (EUA)", Category = ResourceCategory.Prevention,
                Url = "https://takeitdown.ncmec.org/", Description = "Semelhante ao StopNCII, para imagens produzidas antes dos 18 anos. Funciona apenas em plataformas participantes e não criptografadas.",
                WhoCanUse = "Menores de 18 anos ou adultos com imagens de quando eram menores.", WhatItReceives = "Apenas hashes gerados no site deles.",
                Cost = "Gratuito", Language = "Vários idiomas", VerifiedOn = "2026-12-11", Evidence = "fonte secundária (FAQ oficial via busca)" },
            new ResourceEntry {
                Id = "google-ncei", Name = "Remover conteúdo sexual pessoal da Pesquisa Google", Organization = "Google", Category = ResourceCategory.Removal,
                Url = "https://support.google.com/websearch/answer/16305143", Description = "Pedido para remover dos resultados de busca imagens íntimas divulgadas sem consentimento (também há formulário para imagens falsas). Remove da Busca, não do site que hospeda.",
                WhoCanUse = "A pessoa retratada ou representante autorizado.", WhatItReceives = "URLs e informações que você enviar no formulário do Google.",
                Cost = "Gratuito", Language = "Vários idiomas", VerifiedOn = "2026-12-11", Evidence = "fonte secundária (página oficial via busca)" },
            new ResourceEntry {
                Id = "google-fake", Name = "Remover imagens sexuais falsas (deepfake) da Pesquisa Google", Organization = "Google", Category = ResourceCategory.Removal,
                Url = "https://support.google.com/websearch/answer/9116649", Description = "Pedido para remover dos resultados imagens falsas que retratam a pessoa nua ou em situação sexual.",
                WhoCanUse = "A pessoa retratada ou representante autorizado.", WhatItReceives = "URLs e informações enviadas no formulário do Google.",
                Cost = "Gratuito", Language = "Vários idiomas", VerifiedOn = "2026-12-11", Evidence = "fonte secundária (página oficial via busca)" },
            new ResourceEntry {
                Id = "chayn", Name = "Guia para retirada de imagens", Organization = "Chayn", Category = ResourceCategory.Support,
                Url = "https://chayn.co/resources/support-getting-images-taken-down", Description = "Guia de uma organização sem fins lucrativos para sobreviventes de abuso baseado em imagem.",
                WhoCanUse = "Qualquer pessoa.", WhatItReceives = "Nada, é um conteúdo informativo.", Cost = "Gratuito", Language = "Inglês",
                VerifiedOn = "2026-12-11", Evidence = "fonte secundária" },
            new ResourceEntry {
                Id = "disque-100", Name = "Disque Direitos Humanos — Disque 100", Organization = "Governo Federal", Category = ResourceCategory.Reporting,
                Phone = "100", Description = "Denúncias de violações de direitos humanos, incluindo contra crianças e adolescentes.",
                WhoCanUse = "Qualquer pessoa.", WhatItReceives = "Sua ligação e o que você decidir relatar.", Cost = "Gratuito", Language = "Português",
                VerifiedOn = "2026-12-11", Evidence = "fonte secundária; reconferir" }
        };

        public static string Label(ResourceCategory c)
        {
            switch (c)
            {
                case ResourceCategory.Emergency: return "Emergência";
                case ResourceCategory.Prevention: return "Prevenção de novas publicações";
                case ResourceCategory.Removal: return "Remoção / desindexação";
                case ResourceCategory.Support: return "Apoio e orientação";
                case ResourceCategory.Reporting: return "Denúncia";
                default: return c.ToString();
            }
        }

        /// <summary>Only https URLs from the curated lists (help channels and reverse search sites) may be opened.</summary>
        private static List<ResourceEntry> ByIds(params string[] ids)
        {
            return ids.Select(id => Entries.First(e => e.Id == id)).ToList();
        }

        /// <summary>The only channels shown when the person in the photo was, or may have been, under 18.</summary>
        public static List<ResourceEntry> MinorChannels() { return ByIds("take-it-down", "safernet-denuncie", "safernet-helpline"); }

        /// <summary>Removal and prevention channels for adult intimate images, opened only after the person clicks.</summary>
        public static List<ResourceEntry> IntimateRemovalChannels() { return ByIds("google-ncei", "stopncii"); }

        public static bool IsAllowedUrl(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps) return false;
            foreach (var e in Entries) if (e.Url != null && string.Equals(e.Url, url, StringComparison.Ordinal)) return true;
            foreach (var s in ReverseSearchCatalog.Engines) if (string.Equals(s.Url, url, StringComparison.Ordinal)) return true;
            return false;
        }

        public static string Host(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host : "";
        }
    }

    public enum IntegrationMode { OfficialReferral, LocalOnly, Unavailable }

    public sealed class IntegrationInfo
    {
        public string Name;
        public IntegrationMode Mode;
        public string Explanation;
    }

    /// <summary>Contract for future authorized providers. No implementation ships until access is real (ADR-0004).</summary>
    public interface IProtectionProvider
    {
        string Name { get; }
        bool IsAuthorized { get; }
    }

    public static class IntegrationStatus
    {
        public static readonly IList<IntegrationInfo> All = new List<IntegrationInfo>
        {
            new IntegrationInfo { Name = "Comparação de imagens (PDQ + dHash)", Mode = IntegrationMode.LocalOnly,
                Explanation = "Funciona no seu computador. Não acessa nenhum índice da internet: só compara arquivos que você escolher." },
            new IntegrationInfo { Name = "Busca de fotos na internet (Google Lens, Bing, TinEye, Yandex)", Mode = IntegrationMode.OfficialReferral,
                Explanation = "Não há API gratuita e autorizada que inclua o Google. O Privora abre o site oficial no navegador e você mesmo envia a foto, se quiser. O Privora não envia nada." },
            new IntegrationInfo { Name = "StopNCII.org", Mode = IntegrationMode.OfficialReferral,
                Explanation = "O compartilhamento de hashes é oferecido apenas a plataformas parceiras; não há API pública para aplicativos de vítimas. O Privora abre o site oficial para você usar diretamente." },
            new IntegrationInfo { Name = "Take It Down (NCMEC)", Mode = IntegrationMode.OfficialReferral,
                Explanation = "Lista de hashes distribuída a plataformas participantes. Sem integração para terceiros; encaminhamento ao site oficial." },
            new IntegrationInfo { Name = "Meta ThreatExchange", Mode = IntegrationMode.Unavailable,
                Explanation = "Exige organização aprovada pela Meta. O Privora não tem esse acesso." },
            new IntegrationInfo { Name = "Project Arachnid (C3P)", Mode = IntegrationMode.Unavailable,
                Explanation = "Acesso restrito a linhas de denúncia e agências parceiras. Para conteúdo envolvendo menores, use SaferNet ou Take It Down." },
            new IntegrationInfo { Name = "Alertas automáticos de plataformas", Mode = IntegrationMode.Unavailable,
                Explanation = "Nenhuma plataforma oferece hoje notificações de uso indevido a aplicativos independentes. O Privora não monitora a internet." },
            new IntegrationInfo { Name = "Envio automático de pedidos de remoção", Mode = IntegrationMode.Unavailable,
                Explanation = "Os pedidos são enviados por você nos canais oficiais. O Privora gera o texto e acompanha prazos." }
        };

        public static string Label(IntegrationMode m)
        {
            switch (m)
            {
                case IntegrationMode.OfficialReferral: return "Encaminhamento oficial";
                case IntegrationMode.LocalOnly: return "Local — disponível";
                default: return "Integração automática indisponível";
            }
        }
    }
}
