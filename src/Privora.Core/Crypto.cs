using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Privora.Core
{
    /// <summary>
    /// PBKDF2-HMAC-SHA256 through Windows CNG (bcrypt.dll, local, no network), about ten times faster than the managed
    /// Rfc2898DeriveBytes on .NET Framework; same result (password as UTF-8). Falls back to the managed version.
    /// </summary>
    public static class Pbkdf2
    {
        [System.Runtime.InteropServices.DllImport("bcrypt.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int BCryptOpenAlgorithmProvider(out IntPtr phAlgorithm, string pszAlgId, string pszImplementation, int dwFlags);
        [System.Runtime.InteropServices.DllImport("bcrypt.dll")]
        private static extern int BCryptCloseAlgorithmProvider(IntPtr hAlgorithm, int dwFlags);
        [System.Runtime.InteropServices.DllImport("bcrypt.dll")]
        private static extern int BCryptDeriveKeyPBKDF2(IntPtr hPrf, byte[] pbPassword, int cbPassword, byte[] pbSalt, int cbSalt, ulong cIterations, byte[] pbDerivedKey, int cbDerivedKey, int dwFlags);
        private const int BCRYPT_ALG_HANDLE_HMAC_FLAG = 0x8;

        public static bool NativeAvailable
        {
            get { try { return Native(Encoding.UTF8.GetBytes("x"), new byte[16], 1, 32) != null; } catch (Exception) { return false; } }
        }

        private static byte[] Native(byte[] pwd, byte[] salt, int iterations, int length)
        {
            IntPtr h;
            if (BCryptOpenAlgorithmProvider(out h, "SHA256", null, BCRYPT_ALG_HANDLE_HMAC_FLAG) != 0) return null;
            try
            {
                var outBytes = new byte[length];
                // an empty password needs a non-null buffer
                int st = BCryptDeriveKeyPBKDF2(h, pwd.Length == 0 ? new byte[1] : pwd, pwd.Length, salt, salt.Length, (ulong)iterations, outBytes, length, 0);
                return st == 0 ? outBytes : null;
            }
            finally { BCryptCloseAlgorithmProvider(h, 0); }
        }

        public static byte[] Sha256(string password, byte[] salt, int iterations, int length)
        {
            byte[] pwd = Encoding.UTF8.GetBytes(password ?? "");
            try
            {
                byte[] r = null;
                try { r = Native(pwd, salt, iterations, length); }
                catch (DllNotFoundException) { }
                catch (EntryPointNotFoundException) { }
                if (r != null) return r;
                using (var kdf = new Rfc2898DeriveBytes(password ?? "", salt, iterations, HashAlgorithmName.SHA256)) return kdf.GetBytes(length);
            }
            finally { Array.Clear(pwd, 0, pwd.Length); }
        }
    }

    /// <summary>Keys derived from a password: 32 bytes for AES-256, 32 for HMAC-SHA256. Cleared on dispose.</summary>
    public sealed class PasswordKey : IDisposable
    {
        public readonly byte[] Salt;
        public readonly int Iterations;
        internal readonly byte[] EncKey;
        internal readonly byte[] MacKey;

        internal PasswordKey(byte[] salt, int iterations, byte[] enc, byte[] mac) { Salt = salt; Iterations = iterations; EncKey = enc; MacKey = mac; }

        public void Dispose() { Array.Clear(EncKey, 0, EncKey.Length); Array.Clear(MacKey, 0, MacKey.Length); }
    }

    /// <summary>
    /// Password envelope (Etapa 6): PBKDF2-HMAC-SHA256 → AES-256-CBC, then HMAC-SHA256 over everything (encrypt-then-MAC).
    /// Layout: "PWD2" | iterations (int32 LE) | salt (16) | IV (16) | ciphertext | MAC (32). One 32-byte PBKDF2 output
    /// (the master) is split with HMAC-SHA256 into the AES and MAC keys, so the app pays for one block, as an attacker
    /// would. There is no recovery: a forgotten password means the data cannot be opened.
    /// </summary>
    public static class PasswordCrypto
    {
        public const int DefaultIterations = 600000; // OWASP 2023 guidance for PBKDF2-HMAC-SHA256
        public const int MinIterations = 1000, MaxIterations = 2000000; // a forged header cannot freeze the app for long
        public const int MinLength = 8, BackupMinLength = 12; // a backup can be attacked offline, with no DPAPI layer
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("PWD2");
        private const int HeaderLen = 4 + 4 + 16, IvLen = 16, MacLen = 32;

        public static string PasswordProblem(string password)
        {
            if (password == null || password.Trim().Length == 0) return "Digite uma senha.";
            if (password.Length < MinLength) return "Use pelo menos " + MinLength + " caracteres. Uma frase curta que só você saiba é mais fácil de lembrar.";
            return null;
        }

        public static string BackupPasswordProblem(string password)
        {
            string p = PasswordProblem(password);
            if (p != null) return p;
            if (password.Length < BackupMinLength) return "Para o backup, use pelo menos " + BackupMinLength + " caracteres: o arquivo pode ser copiado e atacado fora do computador.";
            return null;
        }

        private static byte[] Label(byte[] master, string label)
        {
            using (var h = new HMACSHA256(master)) return h.ComputeHash(Encoding.ASCII.GetBytes(label));
        }

        public static PasswordKey Derive(string password, byte[] salt, int iterations)
        {
            if (password == null) throw new ArgumentNullException("password");
            if (iterations < MinIterations || iterations > MaxIterations) throw new ArgumentOutOfRangeException("iterations");
            byte[] master = Pbkdf2.Sha256(password, salt, iterations, 32);
            try { return new PasswordKey((byte[])salt.Clone(), iterations, Label(master, "Privora.PWD2.enc"), Label(master, "Privora.PWD2.mac")); }
            finally { Array.Clear(master, 0, master.Length); }
        }

        public static PasswordKey NewKey(string password, int iterations = DefaultIterations)
        {
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            return Derive(password, salt, iterations);
        }

        /// <summary>Reads salt and iterations without deriving; false for anything that is not a sane envelope.</summary>
        public static bool ReadHeader(byte[] sealedBytes, out byte[] salt, out int iterations)
        {
            salt = null; iterations = 0;
            if (sealedBytes == null || sealedBytes.Length < HeaderLen + IvLen + 16 + MacLen) return false;
            if (!sealedBytes.Take(4).SequenceEqual(Magic)) return false;
            int it = BitConverter.ToInt32(sealedBytes, 4);
            if (it < MinIterations || it > MaxIterations) return false;
            iterations = it;
            salt = sealedBytes.Skip(8).Take(16).ToArray();
            return true;
        }

        public static byte[] Seal(byte[] plain, PasswordKey k)
        {
            var iv = new byte[IvLen];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(iv);
            byte[] ct;
            using (var aes = Aes.Create())
            {
                aes.Key = k.EncKey; aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                using (var enc = aes.CreateEncryptor()) ct = enc.TransformFinalBlock(plain, 0, plain.Length);
            }
            using (var ms = new MemoryStream())
            {
                ms.Write(Magic, 0, 4);
                ms.Write(BitConverter.GetBytes(k.Iterations), 0, 4);
                ms.Write(k.Salt, 0, 16);
                ms.Write(iv, 0, IvLen);
                ms.Write(ct, 0, ct.Length);
                byte[] body = ms.ToArray();
                byte[] mac;
                using (var h = new HMACSHA256(k.MacKey)) mac = h.ComputeHash(body);
                ms.Write(mac, 0, MacLen);
                return ms.ToArray();
            }
        }

        /// <summary>Verifies the MAC (constant time) before decrypting. Wrong password or tampering: CryptographicException.</summary>
        public static byte[] Open(byte[] sealedBytes, PasswordKey k)
        {
            byte[] salt; int it;
            if (!ReadHeader(sealedBytes, out salt, out it)) throw new CryptographicException("Envelope inválido.");
            if (!salt.SequenceEqual(k.Salt) || it != k.Iterations) throw new CryptographicException("Chave de outro envelope.");
            int bodyLen = sealedBytes.Length - MacLen;
            byte[] expected;
            using (var h = new HMACSHA256(k.MacKey)) expected = h.ComputeHash(sealedBytes, 0, bodyLen);
            int diff = 0;
            for (int i = 0; i < MacLen; i++) diff |= expected[i] ^ sealedBytes[bodyLen + i];
            if (diff != 0) throw new CryptographicException("Senha incorreta ou arquivo alterado.");
            int ctStart = HeaderLen + IvLen, ctLen = bodyLen - ctStart;
            if (ctLen <= 0 || ctLen % 16 != 0) throw new CryptographicException("Envelope inválido.");
            using (var aes = Aes.Create())
            {
                aes.Key = k.EncKey; aes.IV = sealedBytes.Skip(HeaderLen).Take(IvLen).ToArray(); aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                using (var dec = aes.CreateDecryptor()) return dec.TransformFinalBlock(sealedBytes, ctStart, ctLen);
            }
        }
    }

    public sealed class MergeResult { public int Added; public int Skipped; }

    /// <summary>
    /// Encrypted backup (Etapa 6): "PRVBK1" + password envelope of the data JSON. No DPAPI inside, so it opens on another
    /// computer or Windows account with the backup password alone. Restoring only adds cases; it never deletes or overwrites.
    /// </summary>
    public static class Backup
    {
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("PRVBK1");
        public const string Extension = ".prvbak";

        public static string FileName(DateTime now) { return "privora-backup-" + now.ToString("yyyyMMdd") + Extension; }

        public const int MaxBytes = 32 * 1024 * 1024; // checked before reading a file chosen to restore

        private static byte[] ToJson(AppData data)
        {
            using (var ms = new MemoryStream()) { SecureStore.Serializer().WriteObject(ms, data); return ms.ToArray(); }
        }

        private static AppData FromJson(byte[] json)
        {
            using (var ms = new MemoryStream(json)) return (AppData)SecureStore.Serializer().ReadObject(ms);
        }

        /// <summary>Applies f to every stored file path (evidence, confirmed copies, protection references).</summary>
        private static void MapPaths(AppData d, Func<string, string> f)
        {
            foreach (var inc in d.Incidents)
            {
                foreach (var e in inc.Evidence) e.FullPath = f(e.FullPath);
                foreach (var m in inc.Matches) m.FullPath = f(m.FullPath);
                if (inc.Protection != null) foreach (var r in inc.Protection.References) r.FullPath = f(r.FullPath);
            }
        }

        /// <summary>
        /// Keeps only a plain local drive path ("C:\..."). Network (UNC), device and extended paths, relative drive paths and
        /// alternate data streams become "": checking such a file would make Windows connect to another computer.
        /// </summary>
        public static string SafeLocalPath(string p)
        {
            if (string.IsNullOrEmpty(p) || p.Length > 1024) return "";
            if (!System.Text.RegularExpressions.Regex.IsMatch(p, @"^[A-Za-z]:\\")) return "";
            if (p.IndexOf(':', 2) >= 0 || p.IndexOf('/') >= 0 || p.IndexOf(@"\\", 2, StringComparison.Ordinal) >= 0) return "";
            if (p.Any(char.IsControl)) return "";
            return p;
        }

        /// <param name="includeFolders">False (default): only file names, sizes and SHA-256 go in; folder paths stay out.</param>
        public static byte[] Export(AppData data, string password, int iterations = PasswordCrypto.DefaultIterations, bool includeFolders = false)
        {
            byte[] json = ToJson(data);
            if (!includeFolders)
            {
                var copy = FromJson(json);
                Array.Clear(json, 0, json.Length);
                copy.Normalize();
                MapPaths(copy, p => "");
                json = ToJson(copy);
            }
            try
            {
                using (var k = PasswordCrypto.NewKey(password, iterations))
                    return Magic.Concat(PasswordCrypto.Seal(json, k)).ToArray();
            }
            finally { Array.Clear(json, 0, json.Length); }
        }

        public static AppData Import(byte[] bytes, string password)
        {
            if (bytes == null || bytes.Length <= Magic.Length || !bytes.Take(Magic.Length).SequenceEqual(Magic)) throw new InvalidDataException("Este arquivo não é um backup do Privora.");
            if (bytes.Length > MaxBytes) throw new InvalidDataException("Arquivo grande demais para ser um backup do Privora.");
            byte[] env = bytes.Skip(Magic.Length).ToArray();
            byte[] salt; int it;
            if (!PasswordCrypto.ReadHeader(env, out salt, out it)) throw new InvalidDataException("Backup danificado.");
            byte[] json;
            using (var k = PasswordCrypto.Derive(password, salt, it)) json = PasswordCrypto.Open(env, k);
            AppData data;
            try { data = FromJson(json); }
            catch (System.Runtime.Serialization.SerializationException ex) { throw new InvalidDataException("Backup danificado.", ex); }
            finally { Array.Clear(json, 0, json.Length); }
            if (data == null) throw new InvalidDataException("Backup vazio.");
            if (data.SchemaVersion > AppData.CurrentSchema) throw new InvalidDataException("Backup feito por uma versão mais nova do Privora.");
            data.Normalize();
            MapPaths(data, SafeLocalPath); // a backup may come from anyone: no network or device paths
            return data;
        }

        /// <summary>Adds the backup's cases that are not here yet (by id). Existing cases are left exactly as they are.</summary>
        public static MergeResult Merge(AppData target, AppData source)
        {
            var r = new MergeResult();
            var have = new System.Collections.Generic.HashSet<string>(target.Incidents.Select(i => i.Id), StringComparer.Ordinal);
            foreach (var inc in source.Incidents)
            {
                if (have.Add(inc.Id)) { target.Incidents.Add(inc); r.Added++; }
                else r.Skipped++;
            }
            return r;
        }
    }

    public sealed class ReminderSummary { public int Overdue, DueToday, Soon; public int Total { get { return Overdue + DueToday + Soon; } } }

    /// <summary>Deadline reminder shown when the app opens, at most once a day. Counts only: no case titles or channels.</summary>
    public static class Reminders
    {
        public static ReminderSummary Summary(AppData data, DateTime today)
        {
            var s = new ReminderSummary();
            foreach (var d in Deadlines.Compute(data, today, data.Settings.UpcomingDeadlineDays > 0 ? data.Settings.UpcomingDeadlineDays : 7))
            {
                if (d.State == DeadlineState.Overdue) s.Overdue++;
                else if (d.State == DeadlineState.DueToday) s.DueToday++;
                else if (d.State == DeadlineState.Upcoming) s.Soon++;
            }
            return s;
        }

        public static bool ShouldRemind(AppData data, DateTime today)
        {
            if (data.Settings.RemindersOff) return false;
            if (data.Settings.LastReminderOn.HasValue && data.Settings.LastReminderOn.Value.Date == today.Date) return false;
            return Summary(data, today).Total > 0;
        }

        public static void MarkShown(AppData data, DateTime today) { data.Settings.LastReminderOn = today.Date; }

        private static string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        public static string Text(ReminderSummary s)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (s.Overdue > 0) parts.Add(Count(s.Overdue, "pedido com prazo vencido", "pedidos com prazo vencido"));
            if (s.DueToday > 0) parts.Add(Count(s.DueToday, "vence hoje", "vencem hoje"));
            if (s.Soon > 0) parts.Add(Count(s.Soon, "vence nos próximos dias", "vencem nos próximos dias"));
            return "Prazos dos seus pedidos de remoção: " + string.Join("; ", parts) + ".";
        }
    }
}
