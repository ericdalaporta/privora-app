using System;
using System.Collections.Generic;

namespace Privora.Core
{
    /// <summary>
    /// A public reverse image search site used through an assisted, manual flow: Privora opens the official page in the
    /// browser after confirmation and the person uploads the picture there. Privora never uploads, scrapes or calls an
    /// API (none is available at zero cost; see RESEARCH.md, section "Busca reversa", and ADR-0007).
    /// </summary>
    public sealed class SearchEngine
    {
        public string Id;
        public string Name;
        public string Company;
        public string Url;            // official consumer page, https, opened only after confirmation
        public string Strength;       // what it tends to be good at, in plain words
        public string HowTo;          // what to click on the site
        public string Privacy;        // what the provider says about uploaded images (with source)
        public bool AcceptsPaste;     // provider documents pasting an image (Ctrl+V)
        public string Source;         // primary source for HowTo/Privacy
        public string VerifiedOn;
    }

    public static class ReverseSearchCatalog
    {
        public static readonly IList<SearchEngine> Engines = new List<SearchEngine>
        {
            new SearchEngine {
                Id = "google", Name = "Google Lens", Company = "Google",
                Url = "https://images.google.com/",
                Strength = "Maior índice da web; pode mostrar páginas com a foto e imagens parecidas.",
                HowTo = "Clique no ícone de câmera (Pesquisar por imagem) e escolha \"fazer upload de um arquivo\", ou arraste a foto para a caixa de busca.",
                Privacy = "Segundo a ajuda do Google, a busca pode ficar na sua Atividade na Web e de apps, se estiver ativada; o histórico de pesquisa visual vem desligado por padrão.",
                AcceptsPaste = false,
                Source = "support.google.com/websearch/answer/1325808 e /answer/7539151 (acesso em 12/12/2026)",
                VerifiedOn = "2026-12-12" },
            new SearchEngine {
                Id = "bing", Name = "Bing Visual Search", Company = "Microsoft",
                Url = "https://www.bing.com/images",
                Strength = "Índice próprio da Microsoft; complementa o Google.",
                HowTo = "Clique no ícone de câmera ao lado da busca e escolha enviar, arrastar ou colar a imagem.",
                Privacy = "A Microsoft informa que as fotos enviadas podem ser usadas para melhorar o processamento de imagens do Bing.",
                AcceptsPaste = true,
                Source = "support.microsoft.com/en-us/bing/using-bing-visual-search (acesso em 12/12/2026)",
                VerifiedOn = "2026-12-12" },
            new SearchEngine {
                Id = "tineye", Name = "TinEye", Company = "Idée Inc. (Canadá)",
                Url = "https://tineye.com/",
                Strength = "Bom para cópias e versões editadas da mesma foto; pode indicar onde ela apareceu antes.",
                HowTo = "Clique em \"Upload\" e escolha o arquivo, ou arraste a foto para a página.",
                Privacy = "O TinEye declara que nunca guarda as imagens enviadas: elas são apagadas após a busca. Uso gratuito não comercial, até 100 buscas por dia.",
                AcceptsPaste = false,
                Source = "help.tineye.com/article/244 e /article/240 (acesso em 12/12/2026)",
                VerifiedOn = "2026-12-12" },
            new SearchEngine {
                Id = "yandex", Name = "Yandex Imagens", Company = "Yandex (Rússia)",
                Url = "https://yandex.com/images/",
                Strength = "Índice forte em sites do Leste Europeu; às vezes acha o que os outros não acham.",
                HowTo = "Clique no ícone de imagem ao lado da busca e escolha o arquivo, arraste ou cole a imagem.",
                Privacy = "A página de ajuda não informa por quanto tempo a imagem é guardada. Empresa sediada na Rússia: avalie antes de enviar.",
                AcceptsPaste = true,
                Source = "yandex.com/support/images/en/loaded-image (acesso em 12/12/2026)",
                VerifiedOn = "2026-12-12" }
        };

        public static SearchEngine Find(string id)
        {
            foreach (var e in Engines) if (e.Id == id) return e;
            return null;
        }

        public const string Limits =
            "Nenhum buscador encontra todas as cópias de uma foto. Eles só mostram páginas públicas que já indexaram: " +
            "perfis fechados, grupos, aplicativos de mensagem e sites que bloqueiam buscadores não aparecem. " +
            "Um resultado vazio não prova que a foto não está na internet.";

        public const string AllowedUse =
            "Use apenas com fotos comuns (não íntimas), suas ou que você tem autorização para pesquisar. " +
            "Não use para descobrir quem é uma pessoa a partir do rosto dela.";
    }
}
