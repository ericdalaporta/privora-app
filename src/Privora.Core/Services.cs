using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Privora.Core.Imaging;

namespace Privora.Core
{
    public enum DeadlineState { Overdue, DueToday, Upcoming, Later }

    public sealed class DeadlineItem
    {
        public Incident Incident;
        public RemovalRequest Request;
        public DateTime DueOn;
        public DeadlineState State;
        public int DaysLeft;
    }

    public static class Deadlines
    {
        /// <summary>
        /// Pending removal requests with a due date, ordered by urgency. Requests of resolved or closed cases do not
        /// raise alerts (see PausedByClosedCases for the explanation shown to the user).
        /// </summary>
        public static List<DeadlineItem> Compute(AppData data, DateTime today, int upcomingDays)
        {
            var list = new List<DeadlineItem>();
            today = today.Date;
            foreach (var inc in data.Incidents)
            {
                if (!inc.IsActive) continue;
                foreach (var r in inc.Requests)
                {
                    if (!r.IsPending || !r.DueOn.HasValue) continue;
                    var due = r.DueOn.Value.Date;
                    int days = (int)(due - today).TotalDays;
                    DeadlineState st = days < 0 ? DeadlineState.Overdue : days == 0 ? DeadlineState.DueToday : days <= upcomingDays ? DeadlineState.Upcoming : DeadlineState.Later;
                    list.Add(new DeadlineItem { Incident = inc, Request = r, DueOn = due, State = st, DaysLeft = days });
                }
            }
            list.Sort(delegate(DeadlineItem a, DeadlineItem b) { return a.DueOn.CompareTo(b.DueOn); });
            return list;
        }

        /// <summary>Pending requests with a due date that belong to resolved/closed cases (no alerts for them).</summary>
        public static int PausedByClosedCases(AppData data)
        {
            int n = 0;
            foreach (var inc in data.Incidents)
                if (!inc.IsActive) n += PendingWithDate(inc);
            return n;
        }

        public static int PendingWithDate(Incident inc)
        {
            return inc.Requests.Count(delegate(RemovalRequest r) { return r.IsPending && r.DueOn.HasValue; });
        }

        public const string ClosedCaseNote = "Caso encerrado: os prazos dos pedidos ainda pendentes não geram mais alertas. Reabra o caso (mude a situação) para voltar a acompanhá-los.";

        public static string Describe(DeadlineItem d)
        {
            switch (d.State)
            {
                case DeadlineState.Overdue: return "Vencido há " + (-d.DaysLeft) + (d.DaysLeft == -1 ? " dia" : " dias");
                case DeadlineState.DueToday: return "Vence hoje";
                default: return "Faltam " + d.DaysLeft + (d.DaysLeft == 1 ? " dia" : " dias");
            }
        }
    }

    public static class EvidenceService
    {
        /// <summary>Registers a file by reference: name, size, SHA-256 and timestamps. The file is never copied.</summary>
        public static EvidenceRef Register(string path, string note)
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) throw new FileNotFoundException("Arquivo não encontrado.");
            var e = new EvidenceRef
            {
                FileName = fi.Name,
                FullPath = fi.FullName,
                SizeBytes = fi.Length,
                FileLastWriteUtc = fi.LastWriteTimeUtc,
                RegisteredUtc = DateTime.UtcNow,
                Note = note ?? ""
            };
            e.Sha256 = Sha256OfFile(fi.FullName);
            return e;
        }

        public static string Sha256OfFile(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
                return Hex.Of(sha.ComputeHash(fs));
        }

        public enum VerifyResult { Matches, Changed, Missing, Unreadable }

        public static VerifyResult Verify(EvidenceRef e)
        {
            if (!File.Exists(e.FullPath)) return VerifyResult.Missing;
            try { return Sha256OfFile(e.FullPath) == e.Sha256 ? VerifyResult.Matches : VerifyResult.Changed; }
            catch (IOException) { return VerifyResult.Unreadable; }
            catch (UnauthorizedAccessException) { return VerifyResult.Unreadable; }
        }
    }

    /// <summary>Error log that never records user content: only timestamp, area and exception type.</summary>
    public static class SafeLog
    {
        private static readonly object Gate = new object();
        public static string Dir { get { return Path.Combine(AppPaths.DataDir, "logs"); } }

        public static void Error(string area, Exception ex)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Dir);
                    string file = Path.Combine(Dir, "privora.log");
                    var fi = new FileInfo(file);
                    if (fi.Exists && fi.Length > 256 * 1024) { File.Delete(file + ".1"); File.Move(file, file + ".1"); }
                    string line = DateTime.UtcNow.ToString("o") + " ERROR " + Sanitize(area) + " " + (ex == null ? "-" : ex.GetType().FullName) + Environment.NewLine;
                    File.AppendAllText(file, line, Encoding.UTF8);
                }
            }
            catch { /* logging must never crash the app */ }
        }

        private static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "-";
            var sb = new StringBuilder();
            foreach (char c in s) if (char.IsLetterOrDigit(c) || c == '.' || c == '_') sb.Append(c);
            return sb.Length == 0 ? "-" : sb.ToString();
        }
    }
}
