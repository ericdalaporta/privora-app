using Privora.Core;

namespace Privora.Tests
{
    /// <summary>Coverage of adult sites was never measured (docs/PROTOCOLO-VALIDACAO-COBERTURA.md): the texts must say so.</summary>
    public static class CoverageNoticeTests
    {
        [Test]
        public static void AdultSiteNoticesAdmitWhatWasNotTestedAndPromiseNothing()
        {
            string web = CoverageNotice.AdultSitesWeb, local = CoverageNotice.AdultSitesLocal;
            Assert.True(web.Contains("sites adultos") && web.Contains("não foi testad") && web.Contains("não significa"), "busca na internet: " + web);
            Assert.True(local.Contains("sites adultos") && local.Contains("não procura"), "busca local: " + local);
            foreach (var s in new[] { web, local })
                Assert.False(s.ToLowerInvariant().Contains("garant") || s.Contains("encontra todas"), "sem promessa: " + s);
        }
    }
}