using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Privora.Core;

namespace Privora.VisionHelper
{
    internal enum AgeAnswer { NotAnswered, Adult, Under18, NotSure }

    internal enum GateResult { Ok, AgeMissing, MinorBlocked, OwnershipMissing, WrongPhoto, AlreadyUsed, PhotoChanged }

    /// <summary>
    /// What the person declared before one send: age of whoever appears in the photo and ownership (it is them, or they
    /// hold documented authorization). Bound to one photo path and consumed by the first send that passes the gate.
    /// </summary>
    internal sealed class SendDeclaration
    {
        public AgeAnswer Age;
        public bool OwnerOrAuthorized;
        public string PhotoPath = "";
        /// <summary>Size and write time of the file when it was chosen; -1 when unknown (then nothing is sent).</summary>
        public long PhotoLength = -1, PhotoWriteTicks = -1;
        internal bool Used;
    }

    /// <summary>
    /// Gate checked before the photo is even read (ADR-0008 for minors, ADR-0013 for consent per send). "Under 18" and
    /// "not sure" stop everything and point only to Take It Down, SaferNet Denúncia and the SaferNet helpline.
    /// </summary>
    internal static class Safeguards
    {
        public const string InternationalNote =
            "A imagem sai deste computador e vai para servidores do Google, que podem ser processados fora do Brasil (transferência internacional de dados pessoais).";

        /// <summary>Binds the declaration to the file as it is now (size and write time), taken when the photo is chosen.</summary>
        public static void Stamp(SendDeclaration d, string path)
        {
            long len, ticks;
            Read(path, out len, out ticks);
            d.PhotoLength = len; d.PhotoWriteTicks = ticks;
        }

        private static void Read(string path, out long len, out long ticks)
        {
            len = -1; ticks = -1;
            try
            {
                var fi = new FileInfo(path ?? "");
                if (fi.Exists) { len = fi.Length; ticks = fi.LastWriteTimeUtc.Ticks; }
            }
            catch (Exception) { } // unreadable path: stays unknown, and an unknown file is never sent
        }

        /// <summary>True when the file still has the size and write time it had when the declaration was made.</summary>
        public static bool Unchanged(SendDeclaration d, string path)
        {
            long len, ticks;
            Read(path, out len, out ticks);
            return d.PhotoLength >= 0 && len == d.PhotoLength && ticks == d.PhotoWriteTicks;
        }

        public static GateResult Check(SendDeclaration d, string photoPath)
        {
            if (d == null || d.Age == AgeAnswer.NotAnswered) return GateResult.AgeMissing;
            if (d.Age != AgeAnswer.Adult) return GateResult.MinorBlocked;
            if (!d.OwnerOrAuthorized) return GateResult.OwnershipMissing;
            if (!string.Equals(Norm(d.PhotoPath), Norm(photoPath), StringComparison.OrdinalIgnoreCase)) return GateResult.WrongPhoto;
            if (d.Used) return GateResult.AlreadyUsed;
            if (!Unchanged(d, photoPath)) return GateResult.PhotoChanged;
            d.Used = true; // one declaration, one send
            return GateResult.Ok;
        }

        /// <summary>
        /// Gate, then read, then confirm the bytes are the declared file (same size, unchanged write time). Returns the
        /// bytes only when everything matches; otherwise the reason, and nothing may be sent.
        /// </summary>
        public static GateResult CheckAndRead(SendDeclaration d, string photoPath, Func<string, byte[]> read, out byte[] image)
        {
            image = null;
            var g = Check(d, photoPath);
            if (g != GateResult.Ok) return g;
            var bytes = read(photoPath);
            if (bytes == null || bytes.LongLength != d.PhotoLength || !Unchanged(d, photoPath))
            {
                if (bytes != null) Array.Clear(bytes, 0, bytes.Length);
                return GateResult.PhotoChanged;
            }
            image = bytes;
            return GateResult.Ok;
        }

        private static string Norm(string p) { return (p ?? "").Trim(); }

        /// <summary>Official channels for content involving minors, taken from the verified catalog (https only).</summary>
        public static List<ResourceEntry> MinorChannels()
        {
            var ids = new[] { "take-it-down", "safernet-denuncie", "safernet-helpline" };
            return ids.Select(id => ResourceCatalog.Entries.First(e => e.Id == id)).ToList();
        }

        public static string MinorText()
        {
            return "Se quem aparece na foto tinha menos de 18 anos, ou se você não tem certeza, o Privora não lê nem envia a imagem. " +
                   "Use os canais oficiais: Take It Down (remoção em plataformas participantes), SaferNet Denúncia e o Canal de Ajuda da SaferNet.";
        }

        public static string Message(GateResult g)
        {
            switch (g)
            {
                case GateResult.AgeMissing: return "Nada foi enviado: responda à pergunta sobre a idade de quem aparece na foto.";
                case GateResult.MinorBlocked: return "Nada foi enviado. " + MinorText();
                case GateResult.OwnershipMissing: return "Nada foi enviado: confirme que é você na foto ou que tem autorização documentada da pessoa.";
                case GateResult.WrongPhoto: return "Nada foi enviado: a declaração foi feita para outra foto. Confirme de novo para esta foto.";
                case GateResult.AlreadyUsed: return "Nada foi enviado: a declaração vale para um envio. Confirme de novo para pesquisar outra vez.";
                case GateResult.PhotoChanged: return "Nada foi enviado: o arquivo da foto mudou ou não pôde ser conferido depois da declaração. Escolha a foto de novo e confirme.";
                default: return "";
            }
        }
    }
}
