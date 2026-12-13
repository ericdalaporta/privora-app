// Privora.VisionHelper.exe: separate helper "Buscar na internet" (ADR-0013). Not part of Privora.exe nor of the installer.
// Sends the user's own photo to Google Cloud Vision ONLY after explicit confirmation; nothing is sent automatically.
using System;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using Privora.NetProbe;

namespace Privora.VisionHelper
{
    internal static class EntryPoint
    {
        [STAThread]
        public static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            if (args.Contains("--selftest"))
                return HelperSelfTest.Run(Program.Opt(args, "--report", null));
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => MessageBox.Show("Erro inesperado no auxiliar (" + e.Exception.GetType().Name + "). Nada foi enviado por causa deste erro.", "Privora");
            AppDomain.CurrentDomain.UnhandledException += (s, e) => MessageBox.Show("Erro inesperado no auxiliar. Ele será fechado.", "Privora");
            Privora.Core.ResultBridge.PurgeExpired(BridgeSend.DataDir, DateTime.UtcNow); // ADR-0014: leftovers never outlive 24 hours
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Wikimedia contact: the one saved in the Multibusca tab wins (loaded by the form); otherwise the environment variable.
            string env = Environment.GetEnvironmentVariable("PRIVORA_NETPROBE_CONTACT");
            if (!string.IsNullOrEmpty(env) && Http.IsValidContact(env)) Http.Contact = env;
            Application.Run(new HelperForm(CredentialStore.Exists, Program.Opt(args, "--aba", null)));
            return 0;
        }
    }
}
