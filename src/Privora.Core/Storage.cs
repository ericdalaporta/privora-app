using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace Privora.Core
{
    public static class AppPaths
    {
        public const string DataDirEnv = "PRIVORA_DATA_DIR";
        // The override is honored only together with this flag, so a stray variable cannot silently
        // redirect real data to another (e.g. cloud-synced) folder. Used by automated tests.
        public const string TestModeEnv = "PRIVORA_TEST_MODE";
        // Deliberately NOT "%LOCALAPPDATA%\Privora": that folder belongs to an unrelated earlier install (ADR-0002).
        public const string DataFolderName = "Privora-Local";

        public static string DataDir
        {
            get
            {
                string over = Environment.GetEnvironmentVariable(DataDirEnv);
                if (!string.IsNullOrWhiteSpace(over) && Environment.GetEnvironmentVariable(TestModeEnv) == "1") return Path.GetFullPath(over);
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DataFolderName);
            }
        }
    }

    public enum StoreErrorCode { Corrupted, UnsupportedVersion, AccessDenied, IoFailure, PasswordRequired, WrongPassword }

    public sealed class StoreException : Exception
    {
        public StoreErrorCode Code { get; private set; }
        public StoreException(StoreErrorCode code, string message, Exception inner) : base(message, inner) { Code = code; }
    }

    /// <summary>
    /// Persists <see cref="AppData"/> as "PRV1" + DPAPI(CurrentUser) blob of JSON. Writes are atomic.
    /// </summary>
    public sealed class SecureStore
    {
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("PRV1");
        private static readonly byte[] MagicPwd = Encoding.ASCII.GetBytes("PRV2"); // Etapa 6: DPAPI(password envelope(JSON))
        private PasswordKey _key; // set after Unlock or SetPassword; null = no password
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Privora.Local.Store.v1");
        public const string FileName = "privora.dat";

        private readonly string _dir;

        public SecureStore(string dataDir) { _dir = dataDir; }

        public string DataDir { get { return _dir; } }

        /// <summary>True when this store holds the password key (the data is saved with the password).</summary>
        public bool HasPassword { get { return _key != null; } }

        /// <summary>True when the file on disk needs a password to open.</summary>
        public bool IsPasswordProtected
        {
            get
            {
                try
                {
                    if (!File.Exists(FilePath)) return false;
                    var head = new byte[4];
                    using (var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)) { if (fs.Read(head, 0, 4) != 4) return false; }
                    return head.SequenceEqual(MagicPwd);
                }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            }
        }
        public string FilePath { get { return Path.Combine(_dir, FileName); } }
        public bool Exists { get { return File.Exists(FilePath); } }

        public AppData Load()
        {
            if (!File.Exists(FilePath)) return new AppData();
            byte[] raw;
            try { raw = File.ReadAllBytes(FilePath); }
            catch (UnauthorizedAccessException ex) { throw new StoreException(StoreErrorCode.AccessDenied, "Sem permissão para ler os dados.", ex); }
            catch (IOException ex) { throw new StoreException(StoreErrorCode.IoFailure, "Falha ao ler os dados.", ex); }

            if (raw.Length > MagicPwd.Length && raw.Take(MagicPwd.Length).SequenceEqual(MagicPwd))
            {
                if (_key == null) throw new StoreException(StoreErrorCode.PasswordRequired, "Os dados estão protegidos por senha.", null);
                return OpenWithKey(raw, _key);
            }
            if (raw.Length < Magic.Length + 1 || !StartsWithMagic(raw))
                throw new StoreException(StoreErrorCode.Corrupted, "Arquivo de dados em formato desconhecido.", null);

            byte[] blob = new byte[raw.Length - Magic.Length];
            Buffer.BlockCopy(raw, Magic.Length, blob, 0, blob.Length);
            byte[] json;
            try { json = ProtectedData.Unprotect(blob, Entropy, DataProtectionScope.CurrentUser); }
            catch (CryptographicException ex) { throw new StoreException(StoreErrorCode.Corrupted, "Não foi possível decifrar os dados (arquivo corrompido ou de outra conta do Windows).", ex); }

            AppData data;
            try
            {
                using (var ms = new MemoryStream(json))
                    data = (AppData)Serializer().ReadObject(ms);
            }
            catch (Exception ex) { throw new StoreException(StoreErrorCode.Corrupted, "Conteúdo dos dados inválido.", ex); }
            finally { Array.Clear(json, 0, json.Length); }

            if (data == null) throw new StoreException(StoreErrorCode.Corrupted, "Conteúdo dos dados vazio.", null);
            if (data.SchemaVersion > AppData.CurrentSchema)
                throw new StoreException(StoreErrorCode.UnsupportedVersion, "Os dados foram gravados por uma versão mais nova do Privora.", null);
            data.Normalize();
            return data;
        }

        private static byte[] ReadAll(string path)
        {
            try { return File.ReadAllBytes(path); }
            catch (UnauthorizedAccessException ex) { throw new StoreException(StoreErrorCode.AccessDenied, "Sem permissão para ler os dados.", ex); }
            catch (IOException ex) { throw new StoreException(StoreErrorCode.IoFailure, "Falha ao ler os dados.", ex); }
        }

        private static byte[] OuterUnprotect(byte[] raw)
        {
            try { return ProtectedData.Unprotect(raw.Skip(4).ToArray(), Entropy, DataProtectionScope.CurrentUser); }
            catch (CryptographicException ex) { throw new StoreException(StoreErrorCode.Corrupted, "Não foi possível decifrar os dados (arquivo corrompido ou de outra conta do Windows).", ex); }
        }

        private static AppData Deserialize(byte[] json)
        {
            AppData data;
            try { using (var ms = new MemoryStream(json)) data = (AppData)Serializer().ReadObject(ms); }
            catch (Exception ex) { throw new StoreException(StoreErrorCode.Corrupted, "Conteúdo dos dados inválido.", ex); }
            finally { Array.Clear(json, 0, json.Length); }
            if (data == null) throw new StoreException(StoreErrorCode.Corrupted, "Conteúdo dos dados vazio.", null);
            if (data.SchemaVersion > AppData.CurrentSchema)
                throw new StoreException(StoreErrorCode.UnsupportedVersion, "Os dados foram gravados por uma versão mais nova do Privora.", null);
            data.Normalize();
            return data;
        }

        private static AppData OpenWithKey(byte[] raw, PasswordKey key)
        {
            byte[] env = OuterUnprotect(raw);
            byte[] json;
            try { json = PasswordCrypto.Open(env, key); }
            catch (CryptographicException ex) { throw new StoreException(StoreErrorCode.WrongPassword, "Senha incorreta.", ex); }
            return Deserialize(json);
        }

        /// <summary>Opens a password-protected file; keeps the key for later saves. Wrong password: StoreException(WrongPassword).</summary>
        public AppData Unlock(string password)
        {
            byte[] raw = ReadAll(FilePath);
            if (raw.Length <= MagicPwd.Length || !raw.Take(MagicPwd.Length).SequenceEqual(MagicPwd)) return Load();
            byte[] env = OuterUnprotect(raw);
            byte[] salt; int it;
            if (!PasswordCrypto.ReadHeader(env, out salt, out it)) throw new StoreException(StoreErrorCode.Corrupted, "Arquivo de dados em formato desconhecido.", null);
            var key = PasswordCrypto.Derive(password ?? "", salt, it);
            try
            {
                var data = OpenWithKey(raw, key);
                if (_key != null) _key.Dispose();
                _key = key;
                return data;
            }
            catch { key.Dispose(); throw; }
        }

        /// <summary>True only when a password is set and this is it (constant-time comparison of derived keys).</summary>
        public bool CheckPassword(string password)
        {
            if (_key == null || password == null) return false;
            using (var k = PasswordCrypto.Derive(password, _key.Salt, _key.Iterations))
            {
                int diff = 0;
                for (int i = 0; i < k.MacKey.Length; i++) diff |= k.MacKey[i] ^ _key.MacKey[i];
                return diff == 0;
            }
        }

        /// <summary>Protects the data with a new password (or changes it) and saves. On failure, nothing changes.</summary>
        public void SetPassword(AppData data, string password, int iterations = PasswordCrypto.DefaultIterations)
        {
            var old = _key;
            _key = PasswordCrypto.NewKey(password, iterations);
            try { Save(data); }
            catch { _key.Dispose(); _key = old; throw; }
            if (old != null) old.Dispose();
        }

        /// <summary>Saves without the password layer (DPAPI only). On failure, the password stays.</summary>
        public void RemovePassword(AppData data)
        {
            var old = _key;
            _key = null;
            try { Save(data); }
            catch { _key = old; throw; }
            if (old != null) old.Dispose();
        }

        public void Save(AppData data)
        {
            if (data == null) throw new ArgumentNullException("data");
            data.SchemaVersion = AppData.CurrentSchema;
            byte[] json = null, blob;
            try
            {
                using (var ms = new MemoryStream())
                {
                    Serializer().WriteObject(ms, data);
                    json = ms.ToArray();
                }
                byte[] inner = _key != null ? PasswordCrypto.Seal(json, _key) : json;
                blob = ProtectedData.Protect(inner, Entropy, DataProtectionScope.CurrentUser);
            }
            catch (CryptographicException ex) { throw new StoreException(StoreErrorCode.IoFailure, "Falha ao proteger os dados com a criptografia do Windows.", ex); }
            catch (System.Runtime.Serialization.SerializationException ex) { throw new StoreException(StoreErrorCode.IoFailure, "Falha ao preparar os dados para gravação.", ex); }
            finally { if (json != null) Array.Clear(json, 0, json.Length); }

            try
            {
                Directory.CreateDirectory(_dir);
                string tmp = FilePath + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] magic = _key != null ? MagicPwd : Magic;
                    fs.Write(magic, 0, magic.Length);
                    fs.Write(blob, 0, blob.Length);
                    fs.Flush(true);
                }
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch (UnauthorizedAccessException ex) { throw new StoreException(StoreErrorCode.AccessDenied, "Sem permissão para gravar os dados.", ex); }
            catch (IOException ex) { throw new StoreException(StoreErrorCode.IoFailure, "Falha ao gravar os dados.", ex); }
        }

        /// <summary>Moves an unreadable data file aside (never deletes it) and returns the new path.</summary>
        public string QuarantineCorruptFile()
        {
            if (!File.Exists(FilePath)) return null;
            string target = FilePath + ".ilegivel-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            File.Move(FilePath, target);
            return target;
        }

        public const string ParkedSuffix = ".senha-esquecida-";

        /// <summary>
        /// "Esqueci a senha": moves the protected file aside (never deletes it) so the app can start empty. The file can
        /// still be recovered with the password (OpenParked). Returns null when there is nothing to move.
        /// </summary>
        public string ParkForgotten()
        {
            if (!File.Exists(FilePath)) return null;
            string target = FilePath + ParkedSuffix + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            if (File.Exists(target)) target += "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            File.Move(FilePath, target);
            return target;
        }

        public System.Collections.Generic.List<string> ParkedFiles()
        {
            if (!Directory.Exists(_dir)) return new System.Collections.Generic.List<string>();
            return Directory.GetFiles(_dir, FileName + ParkedSuffix + "*").OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private string CheckParked(string path)
        {
            string full = Path.GetFullPath(path ?? "");
            bool inside = string.Equals(Path.GetDirectoryName(full), Path.GetFullPath(_dir).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(full).StartsWith(FileName + ParkedSuffix, StringComparison.OrdinalIgnoreCase);
            if (!inside) throw new ArgumentException("Não é um arquivo guardado do Privora.", "path");
            return full;
        }

        /// <summary>Opens a parked file with its password without taking the key: recovering does not turn the old password on.</summary>
        public AppData OpenParked(string path, string password)
        {
            byte[] raw = ReadAll(CheckParked(path));
            if (raw.Length <= MagicPwd.Length || !raw.Take(MagicPwd.Length).SequenceEqual(MagicPwd))
                throw new StoreException(StoreErrorCode.Corrupted, "Arquivo guardado em formato desconhecido.", null);
            byte[] env = OuterUnprotect(raw);
            byte[] salt; int it;
            if (!PasswordCrypto.ReadHeader(env, out salt, out it)) throw new StoreException(StoreErrorCode.Corrupted, "Arquivo guardado em formato desconhecido.", null);
            using (var key = PasswordCrypto.Derive(password ?? "", salt, it)) return OpenWithKey(raw, key);
        }

        public void DiscardParked(string path) { WipeFile(CheckParked(path)); }

        /// <summary>
        /// Overwrites the data file with random bytes and deletes it, plus temp/log/parked files. The password key is
        /// forgotten only after the files are gone: if wiping fails, later saves still use the password.
        /// Best effort: SSD wear levelling and backups/shadow copies may retain old blocks.
        /// </summary>
        public void WipeAll()
        {
            WipeFile(FilePath);
            WipeFile(FilePath + ".tmp");
            if (Directory.Exists(_dir))
            {
                foreach (var q in Directory.GetFiles(_dir, FileName + ".ilegivel-*")) WipeFile(q); // quarantined copies are still decryptable
                foreach (var q in ParkedFiles()) WipeFile(q);
            }
            if (_key != null) { _key.Dispose(); _key = null; }
            ResultBridge.Discard(_dir); // ADR-0014 hand-off folder
            string logs = Path.Combine(_dir, "logs");
            if (Directory.Exists(logs))
            {
                foreach (var f in Directory.GetFiles(logs)) WipeFile(f);
                try { Directory.Delete(logs, false); } catch (IOException) { }
            }
            try
            {
                if (Directory.Exists(_dir) && Directory.GetFileSystemEntries(_dir).Length == 0) Directory.Delete(_dir, false);
            }
            catch (IOException) { }
        }

        public static void WipeFile(string path)
        {
            if (!File.Exists(path)) return;
            var info = new FileInfo(path);
            if ((info.Attributes & FileAttributes.ReadOnly) != 0) info.Attributes &= ~FileAttributes.ReadOnly;
            long len = info.Length;
            using (var rng = RandomNumberGenerator.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                byte[] buf = new byte[64 * 1024];
                long done = 0;
                while (done < len)
                {
                    rng.GetBytes(buf);
                    int n = (int)Math.Min(buf.Length, len - done);
                    fs.Write(buf, 0, n);
                    done += n;
                }
                fs.Flush(true);
            }
            File.Delete(path);
        }

        private static bool StartsWithMagic(byte[] raw)
        {
            for (int i = 0; i < Magic.Length; i++) if (raw[i] != Magic[i]) return false;
            return true;
        }

        internal static DataContractJsonSerializer Serializer()
        {
            return new DataContractJsonSerializer(typeof(AppData));
        }
    }
}
