using System.Reflection;
using System.Runtime.CompilerServices;

[assembly: AssemblyTitle("Privora.Core")]
[assembly: AssemblyProduct("Privora")]
[assembly: AssemblyCopyright("Privora contributors")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]
[assembly: AssemblyInformationalVersion("0.3.0")]
[assembly: InternalsVisibleTo("Privora.Tests")]

namespace Privora.Core
{
    public static class AppInfo
    {
        public const string Version = "0.3.0";
        public const string ProductName = "Privora";
    }
}
