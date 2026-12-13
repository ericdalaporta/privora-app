using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace Privora.Core
{
    public enum BridgeKind { Page = 0, File = 1 }

    /// <summary>One address found by the helper. Deliberately nothing else: no image, file name, path, hash or key.</summary>
    [DataContract]
    public sealed class BridgeItem
    {
        [DataMember(Order = 1)] public string Url { get; set; }
        [DataMember(Order = 2)] public BridgeKind Kind { get; set; }
        [DataMember(Order = 3)] public string Source { get; set; }
        [DataMember(Order = 4)] public string Title { get; set; }
    }

    public enum BridgeReadState { None, Ok, Expired, Invalid }

    public sealed class BridgeReadResult
    {
        public BridgeReadState State { get; internal set; }
        public DateTime CreatedUtc { get; internal set; }
        public List<BridgeItem> Items { get; internal set; }
        internal BridgeReadResult(BridgeReadState s) { State = s; Items = new List<BridgeItem>(); }
    }

    /// <summary>
    /// ADR-0014: local hand-off of helper results to a case. One file, DPAPI (current user) with its own entropy,
    /// written atomically under the data folder, refused after 24 hours, deleted after import or discard. No network.
    /// </summary>
    public static class ResultBridge
    {
        public const int Version = 1;
        public const int MaxItems = 2000;
        public const int MaxBytes = 2 * 1024 * 1024;
        public const int MaxUrl = 2048;
        public const int MaxTitle = 200;
        public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
        private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(10);
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("PRB1");
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Privora.ResultBridge.v1");
        public const string FolderName = "ponte";
        public const string FileName = "resultados.bin";

        [DataContract]
        private sealed class Payload
        {
            [DataMember(Order = 1)] public int Version { get; set; }
            [DataMember(Order = 2)] public long CreatedTicks { get; set; }
            [DataMember(Order = 3)] public List<BridgeItem> Items { get; set; }
        }

        public static string Folder(string dataDir) { return Path.Combine(dataDir, FolderName); }
        public static string FilePath(string dataDir) { return Path.Combine(Folder(dataDir), FileName); }
        public static bool Exists(string dataDir) { return File.Exists(FilePath(dataDir)); }

        /// <summary>Absolute http/https address without credentials or control characters, scheme and host lower-case,
        /// international host in its punycode form (so look-alike letters are visible); null if not acceptable.</summary>
        public static string NormalizeUrl(string url)
        {
            if (url == null) return null;
            string u = url.Trim();
            if (u.Length == 0 || u.Length > MaxUrl || u.Any(Hidden)) return null;
            Uri uri;
            if (!Uri.TryCreate(u, UriKind.Absolute, out uri)) return null;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
            if (uri.UserInfo.Length > 0 || uri.IdnHost.Length == 0) return null;
            string host = uri.IdnHost.ToLowerInvariant();
            string port = uri.IsDefaultPort ? "" : ":" + uri.Port;
            string s = uri.Scheme + "://" + host + port + uri.PathAndQuery + uri.Fragment;
            return s.Length > MaxUrl ? null : s;
        }

        /// <summary>Control and format characters (bidi overrides, zero-width): they can disguise an address.</summary>
        private static bool Hidden(char ch)
        {
            return char.IsControl(ch) || char.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.Format;
        }

        private static string CleanText(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s) sb.Append(Hidden(ch) ? ' ' : ch);
            string t = string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return t.Length > max ? t.Substring(0, max) : t;
        }

        /// <summary>A safe copy of the item, or null if its address is not acceptable.</summary>
        public static BridgeItem Clean(BridgeItem item)
        {
            if (item == null) return null;
            string url = NormalizeUrl(item.Url);
            if (url == null) return null;
            return new BridgeItem
            {
                Url = url,
                Kind = item.Kind == BridgeKind.File ? BridgeKind.File : BridgeKind.Page,
                Source = CleanText(item.Source, 80),
                Title = CleanText(item.Title, MaxTitle)
            };
        }

        private static List<BridgeItem> CleanAll(IEnumerable<BridgeItem> items)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<BridgeItem>();
            if (items == null) return list;
            foreach (var i in items)
            {
                var c = Clean(i);
                if (c == null || !seen.Add(c.Url)) continue;
                list.Add(c);
                if (list.Count == MaxItems) break;
            }
            return list;
        }

        private static DataContractJsonSerializer Serializer() { return new DataContractJsonSerializer(typeof(Payload)); }

        /// <summary>Writes the acceptable addresses, replacing any earlier hand-off. Returns how many; 0 writes nothing.</summary>
        public static int Write(string dataDir, IEnumerable<BridgeItem> items, DateTime nowUtc)
        {
            var list = CleanAll(items);
            if (list.Count == 0) return 0;
            byte[] json;
            using (var ms = new MemoryStream())
            {
                Serializer().WriteObject(ms, new Payload { Version = Version, CreatedTicks = nowUtc.Ticks, Items = list });
                json = ms.ToArray();
            }
            byte[] blob = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
            Array.Clear(json, 0, json.Length);
            if (blob.Length + Magic.Length > MaxBytes) throw new InvalidOperationException("Resultado grande demais para levar ao Privora.");

            string path = FilePath(dataDir), tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Directory.CreateDirectory(Folder(dataDir));
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(Magic, 0, Magic.Length);
                    fs.Write(blob, 0, blob.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
            return list.Count;
        }

        /// <summary>
        /// Takes the hand-off out of the folder (moved to a unique name, read into memory, wiped), so a batch written
        /// later is never deleted by mistake. Anything unreadable, oversized, linked elsewhere, expired or from the
        /// future is refused. To keep it for later, write the items back with <see cref="Write"/> and the original date.
        /// </summary>
        public static BridgeReadResult Read(string dataDir, DateTime nowUtc)
        {
            string path = FilePath(dataDir);
            if (!File.Exists(path)) return new BridgeReadResult(BridgeReadState.None);
            string claimed = path + "." + Guid.NewGuid().ToString("N") + ".lendo";
            byte[] raw;
            try
            {
                var dir = new DirectoryInfo(Folder(dataDir));
                var info = new FileInfo(path);
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0 || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    File.Delete(path); // a link to somewhere else: never read through it
                    return new BridgeReadResult(BridgeReadState.Invalid);
                }
                File.Move(path, claimed);
                if (new FileInfo(claimed).Length > MaxBytes) { WipeQuietly(claimed); CleanFolder(dataDir); return new BridgeReadResult(BridgeReadState.Invalid); }
                raw = File.ReadAllBytes(claimed);
                WipeQuietly(claimed);
                CleanFolder(dataDir);
            }
            catch (FileNotFoundException) { return new BridgeReadResult(BridgeReadState.None); } // taken by another reader
            catch (IOException) { WipeQuietly(claimed); return new BridgeReadResult(BridgeReadState.Invalid); }
            catch (UnauthorizedAccessException) { WipeQuietly(claimed); return new BridgeReadResult(BridgeReadState.Invalid); }

            Payload p = null;
            if (raw.Length > Magic.Length && raw.Take(Magic.Length).SequenceEqual(Magic))
            {
                try
                {
                    byte[] json = ProtectedData.Unprotect(raw.Skip(Magic.Length).ToArray(), Entropy, DataProtectionScope.CurrentUser);
                    try { using (var ms = new MemoryStream(json)) p = (Payload)Serializer().ReadObject(ms); }
                    finally { Array.Clear(json, 0, json.Length); }
                }
                catch (CryptographicException) { p = null; }
                catch (SerializationException) { p = null; }
            }
            if (p == null || p.Version != Version || p.Items == null || p.CreatedTicks <= 0 || p.CreatedTicks > DateTime.MaxValue.Ticks)
                return new BridgeReadResult(BridgeReadState.Invalid);
            var created = new DateTime(p.CreatedTicks, DateTimeKind.Utc);
            if (created > nowUtc + ClockSkew) return new BridgeReadResult(BridgeReadState.Invalid);
            if (nowUtc - created > MaxAge) return new BridgeReadResult(BridgeReadState.Expired);
            var items = CleanAll(p.Items);
            if (items.Count == 0) return new BridgeReadResult(BridgeReadState.Invalid);
            return new BridgeReadResult(BridgeReadState.Ok) { CreatedUtc = created, Items = items };
        }

        private static void WipeQuietly(string path)
        {
            try { SecureStore.WipeFile(path); }
            catch (IOException) { try { File.Delete(path); } catch (IOException) { } }
            catch (UnauthorizedAccessException) { }
        }

        private static void CleanFolder(string dataDir)
        {
            try
            {
                string dir = Folder(dataDir);
                if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir, false);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Deletes every hand-off file, leftovers included (overwritten first, like the data file).</summary>
        public static void Discard(string dataDir)
        {
            string dir = Folder(dataDir);
            if (!Directory.Exists(dir)) return;
            if ((new DirectoryInfo(dir).Attributes & FileAttributes.ReparsePoint) != 0) { try { Directory.Delete(dir, false); } catch (IOException) { } return; }
            foreach (var f in Directory.GetFiles(dir, FileName + "*")) WipeQuietly(f);
            CleanFolder(dataDir);
        }

        /// <summary>Removes expired or unreadable hand-offs without reading their addresses into the caller. For start-up.</summary>
        public static void PurgeExpired(string dataDir, DateTime nowUtc)
        {
            string path = FilePath(dataDir);
            try
            {
                if (File.Exists(path) && nowUtc - File.GetLastWriteTimeUtc(path) > MaxAge) Discard(dataDir);
                string dir = Folder(dataDir);
                if (Directory.Exists(dir))
                    foreach (var f in Directory.GetFiles(dir, FileName + ".*"))
                    {
                        // interrupted writes and reads only: Windows also matches "resultados.bin" itself with ".*"
                        if (Path.GetFileName(f).Length > FileName.Length + 1) WipeQuietly(f);
                    }
                CleanFolder(dataDir);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static string Key(string url) { return NormalizeUrl(url) ?? (url ?? "").Trim(); }

        /// <summary>Adds the chosen addresses the case does not have yet to its "a conferir" list, with one timeline note.</summary>
        public static int Apply(Incident inc, IEnumerable<BridgeItem> chosen, DateTime today)
        {
            var have = new HashSet<string>(inc.Links.Concat(inc.UncheckedLinks).Select(Key), StringComparer.Ordinal);
            int added = 0;
            foreach (var c in CleanAll(chosen))
            {
                if (!have.Add(c.Url)) continue;
                inc.UncheckedLinks.Add(c.Url);
                added++;
            }
            if (added == 0) return 0;
            inc.Timeline.Add(new TimelineEntry
            {
                Date = today.Date, Kind = TimelineKind.Note,
                Text = added + " endereço(s) importado(s) do auxiliar Buscar na internet, não conferidos: são resultados de terceiros; abra e confira antes de usar em pedidos."
            });
            inc.UpdatedUtc = DateTime.UtcNow;
            return added;
        }

        /// <summary>"Conferi": the person opened the address and saw the content; it moves to the case's addresses.</summary>
        public static bool MarkChecked(Incident inc, string url)
        {
            int i = inc.UncheckedLinks.IndexOf(url);
            if (i < 0) return false;
            inc.UncheckedLinks.RemoveAt(i);
            if (!inc.Links.Select(Key).Contains(Key(url))) inc.Links.Add(url);
            inc.UpdatedUtc = DateTime.UtcNow;
            return true;
        }

        public static bool RemoveUnchecked(Incident inc, string url)
        {
            bool ok = inc.UncheckedLinks.Remove(url);
            if (ok) inc.UpdatedUtc = DateTime.UtcNow;
            return ok;
        }
    }
}
