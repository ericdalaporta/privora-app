namespace Privora.Core
{
    /// <summary>
    /// Whether searches reach adult sites was never measured (docs/PROTOCOLO-VALIDACAO-COBERTURA.md, to be run with a
    /// partner organization). Until then, every search screen says so instead of implying coverage.
    /// </summary>
    public static class CoverageNotice
    {
        /// <summary>For the helper's internet search (Google Cloud Vision and Multibusca).</summary>
        public const string AdultSitesWeb =
            "Ainda não foi testado se esta busca encontra cópias em sites adultos. Resultado vazio não significa que a foto não esteja lá.";

        /// <summary>For the app's local search, which only looks in folders on this computer.</summary>
        public const string AdultSitesLocal =
            "Esta busca olha só as pastas deste computador: não procura em sites, inclusive sites adultos. Para pedir a retirada, use os canais de remoção.";
    }
}