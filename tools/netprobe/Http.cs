using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace Privora.NetProbe
{
    /// <summary>
    /// The only network code of the tool. Every request: https only, host on an explicit allowlist, redirects followed by
    /// hand (at most 3, each target checked again), 30 s timeout, response capped at 20 MB. Offline mode makes any call
    /// throw, so the query, derivation and scoring steps provably cannot reach the network through this class.
    /// </summary>
    internal static class Http
    {
        private const string UserAgent = "PrivoraNetProbe/0.2 (local research tool)";
        public const long MaxBytes = 20L * 1024 * 1024;
        public static bool Offline;
        /// <summary>
        /// Operator contact required by the Wikimedia Foundation User-Agent Policy. Set ONLY by the owner, through the
        /// environment variable PRIVORA_NETPROBE_CONTACT (e-mail, https URL or "project:lang; User:Name"). Never
        /// invented, never defaulted. Without it, every request to a Wikimedia host is refused before the network.
        /// </summary>
        public static string Contact = null;

        private static readonly string[] WikimediaSuffixes =
        {
            "wikimedia.org", "wikipedia.org", "wikidata.org", "wiktionary.org", "wikibooks.org", "wikiquote.org",
            "wikisource.org", "wikinews.org", "wikiversity.org", "wikivoyage.org", "mediawiki.org", "wikifunctions.org"
        };

        public static bool IsWikimediaHost(string host)
        {
            string h = (host ?? "").ToLowerInvariant();
            return WikimediaSuffixes.Any(s => h == s || h.EndsWith("." + s, StringComparison.Ordinal));
        }

        public static bool IsWikimediaUrl(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && IsWikimediaHost(u.Host);
        }

        public static bool IsValidContact(string c)
        {
            if (string.IsNullOrEmpty(c) || c.Length > 200) return false;
            if (c.Any(ch => ch < 0x20 || ch > 0x7E || ch == '(' || ch == ')')) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(c, @"^[^@\s;]+@[^@\s;]+\.[A-Za-z]{2,}$") ||
                   System.Text.RegularExpressions.Regex.IsMatch(c, @"^https://[^\s;]+\.[^\s;]+$") ||
                   System.Text.RegularExpressions.Regex.IsMatch(c, @"^[a-z]+(:[a-z-]+)?; User:[^;]+$");
        }

        public static string UserAgentFor(string url)
        {
            return IsWikimediaUrl(url) && Contact != null ? "PrivoraNetProbe-bot/0.3 (" + Contact + ") .NETFramework/4.8" : UserAgent;
        }
        public static int Requests;
        /// <summary>
        /// Replacement of the wire, set ONLY by the offline contract tests: (method, url, headers, body) -> response. When
        /// set, every check below (Wikimedia policy, Offline, allowlist) still runs first and no socket is ever opened.
        /// </summary>
        internal static Func<string, string, IDictionary<string, string>, byte[], Response> Transport;

        private static readonly string[] AllowedHosts =
        {
            "commons.wikimedia.org", "upload.wikimedia.org", "thumb.wikimedia.org","api.openverse.org", "live.staticflickr.com",
            "api.tineye.com", "img.tineye.com", "vision.googleapis.com"
        };

        public static bool IsAllowed(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps) return false;
            string h = u.Host.ToLowerInvariant();
            return AllowedHosts.Contains(h) || IsWikimediaHost(h) || (h.EndsWith(".staticflickr.com", StringComparison.Ordinal) && h.StartsWith("farm", StringComparison.Ordinal));
        }

        public sealed class Response
        {
            public int Status;
            public string ContentType = "";
            public byte[] Body = new byte[0];
            public double Ms;
            public string FinalUrl;
        }

        public static Response Get(string url, IDictionary<string, string> headers) { return Send("GET", url, headers, null, null, IsAllowed); }

        public static Response PostBytes(string url, IDictionary<string, string> headers, byte[] body, string contentType) { return Send("POST", url, headers, body, contentType, IsAllowed); }

        /// <summary>
        /// GET of an image URL returned by a search provider, on a host OUTSIDE the allowlist. Only for public control
        /// images (vision --verify). https only, no headers or cookies, and the host must resolve only to public addresses.
        /// </summary>
        public static Response GetPublicImage(string url) { return Send("GET", url, null, null, null, IsPublicHttps); }

        public static bool IsPublicHttps(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps) return false;
            IPAddress[] addrs;
            try { addrs = Dns.GetHostAddresses(u.DnsSafeHost); } catch (Exception) { return false; }
            return addrs.Length > 0 && addrs.All(IsPublicAddress);
        }

        public static bool IsPublicAddress(IPAddress a)
        {
            if (IPAddress.IsLoopback(a)) return false;
            if (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
                return !(a.IsIPv6LinkLocal || a.IsIPv6SiteLocal || a.IsIPv6Multicast || a.Equals(IPAddress.IPv6None) || (a.GetAddressBytes()[0] & 0xFE) == 0xFC);
            var b = a.GetAddressBytes();
            return !(b[0] == 0 || b[0] == 10 || b[0] == 127 || (b[0] == 169 && b[1] == 254) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                     (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) || b[0] >= 224);
        }

        /// <summary>multipart/form-data with one file field.</summary>
        public static Response PostFile(string url, IDictionary<string, string> headers, string field, string fileName, byte[] data, string mime)
        {
            string boundary = "----privora" + Guid.NewGuid().ToString("N");
            var ms = new MemoryStream();
            var head = Encoding.ASCII.GetBytes("--" + boundary + "\r\nContent-Disposition: form-data; name=\"" + field + "\"; filename=\"" + fileName + "\"\r\nContent-Type: " + mime + "\r\n\r\n");
            ms.Write(head, 0, head.Length);
            ms.Write(data, 0, data.Length);
            var tail = Encoding.ASCII.GetBytes("\r\n--" + boundary + "--\r\n");
            ms.Write(tail, 0, tail.Length);
            return Send("POST", url, headers, ms.ToArray(), "multipart/form-data; boundary=" + boundary, IsAllowed);
        }

        private static Response Send(string method, string url, IDictionary<string, string> headers, byte[] body, string contentType, Func<string, bool> hostOk)
        {
            if (IsWikimediaUrl(url) && Contact == null)
                throw new PolicyBlockedException("Política de User-Agent da Wikimedia: falta o contato do operador (variável PRIVORA_NETPROBE_CONTACT, definida pelo proprietário). Nada foi enviado.");
            if (Offline) throw new InvalidOperationException("Modo desconectado: nenhuma requisição de rede é permitida nesta etapa.");
            var sw = Stopwatch.StartNew();
            string current = url;
            for (int hop = 0; hop <= 3; hop++)
            {
                if (!hostOk(current)) throw new InvalidOperationException("Destino fora da lista permitida: " + SafeHost(current));
                if (IsWikimediaUrl(current) && Contact == null) throw new PolicyBlockedException("Redirecionamento para host Wikimedia sem contato do operador.");
                if (IsVisionHost(current))
                {
                    if (hop != 0) throw new PolicyBlockedException("Vision: redirecionamento bloqueado.");
                    // Reserved before any transport, real or simulated; a simulated send must never use the real counter.
                    if (Transport != null && VisionBudget.PathOverride == null)
                        throw new InvalidOperationException("Teste: defina VisionBudget.PathOverride antes de simular o Vision.");
                    VisionBudget.Reserve();
                }
                if (Transport != null)
                {
                    Requests++;
                    var fake = Transport(method, current, headers, body);
                    fake.FinalUrl = current;
                    return fake;
                }
                var req = (HttpWebRequest)WebRequest.Create(current);
                req.Method = method;
                req.UserAgent = UserAgentFor(current);
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;
                req.AllowAutoRedirect = false;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                if (headers != null) foreach (var kv in headers) req.Headers[kv.Key] = kv.Value;
                if (body != null)
                {
                    req.ContentType = contentType;
                    req.ContentLength = body.Length;
                    using (var rs = req.GetRequestStream()) rs.Write(body, 0, body.Length);
                }
                Requests++;
                HttpWebResponse resp;
                try { resp = (HttpWebResponse)req.GetResponse(); }
                catch (WebException ex)
                {
                    resp = ex.Response as HttpWebResponse;
                    if (resp == null) throw;
                }
                using (resp)
                {
                    int code = (int)resp.StatusCode;
                    if (code >= 300 && code < 400 && resp.Headers["Location"] != null)
                    {
                        current = new Uri(new Uri(current), resp.Headers["Location"]).ToString();
                        if (method == "POST") throw new InvalidOperationException("Redirecionamento em POST recusado.");
                        continue;
                    }
                    var r = new Response { Status = code, ContentType = resp.ContentType ?? "", FinalUrl = current };
                    using (var s = resp.GetResponseStream())
                    using (var buf = new MemoryStream())
                    {
                        var b = new byte[65536];
                        int n;
                        while ((n = s.Read(b, 0, b.Length)) > 0)
                        {
                            buf.Write(b, 0, n);
                            if (buf.Length > MaxBytes) throw new InvalidDataException("Resposta maior que o limite de " + MaxBytes + " bytes.");
                        }
                        r.Body = buf.ToArray();
                    }
                    r.Ms = sw.Elapsed.TotalMilliseconds;
                    return r;
                }
            }
            throw new InvalidOperationException("Redirecionamentos demais.");
        }

        /// <summary>Every request to the Vision host counts against the local budget, not only the annotate endpoint.</summary>
        private static bool IsVisionHost(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && string.Equals(u.Host, "vision.googleapis.com", StringComparison.OrdinalIgnoreCase);
        }

        private static string SafeHost(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Scheme + "://" + u.Host : "(URL inválida)";
        }
    }
}

namespace Privora.NetProbe
{
    internal sealed class PolicyBlockedException : System.Exception
    {
        public PolicyBlockedException(string m) : base(m) { }
    }
}
