using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Privora.Core
{
    public static class ReportExporter
    {
        public static string Html(Incident inc, DateTime generatedLocal)
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\">");
            sb.Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\">");
            sb.Append("<title>Relatório do caso — ").Append(E(inc.Title)).Append("</title>");
            sb.Append("<style>body{font-family:Segoe UI,Arial,sans-serif;max-width:860px;margin:24px auto;padding:0 16px;color:#1b1f24;line-height:1.5}" +
                      "h1{font-size:24px;margin-bottom:4px}h2{font-size:18px;border-bottom:1px solid #ccd;padding-bottom:4px;margin-top:28px}" +
                      "table{border-collapse:collapse;width:100%}th,td{border:1px solid #ccd;padding:6px 8px;text-align:left;vertical-align:top;font-size:14px}" +
                      "th{background:#f1f3f6}.muted{color:#555;font-size:13px}.mono{font-family:Consolas,monospace;word-break:break-all}" +
                      "@media print{.noprint{display:none}}</style></head><body>");
            sb.Append("<h1>").Append(E(inc.Title.Length == 0 ? "(sem título)" : inc.Title)).Append("</h1>");
            sb.Append("<p class=\"muted\">Gerado pelo Privora em ").Append(E(generatedLocal.ToString("dd/MM/yyyy HH:mm", Labels.PtBr)))
              .Append(". Documento produzido pela própria pessoa usuária; não é laudo pericial nem parecer jurídico.</p>");

            sb.Append("<h2>Resumo</h2><table>");
            Row(sb, "Tipo", Labels.Of(inc.Type));
            Row(sb, "Plataforma / local", inc.Platform);
            Row(sb, "Situação", Labels.Of(inc.Status));
            Row(sb, "Descoberto em", Labels.Date(inc.DiscoveredOn));
            Row(sb, "Registrado em", Labels.LocalDateTime(inc.CreatedUtc));
            Row(sb, "Última atualização", Labels.LocalDateTime(inc.UpdatedUtc));
            sb.Append("</table>");
            if (inc.Description.Length > 0) sb.Append("<h2>Descrição</h2><p>").Append(Multiline(inc.Description)).Append("</p>");

            sb.Append("<h2>Endereços (URLs) relatados</h2>");
            if (inc.Links.Count == 0) sb.Append("<p class=\"muted\">Nenhum.</p>");
            else
            {
                sb.Append("<ol>");
                foreach (var l in inc.Links) sb.Append("<li class=\"mono\">").Append(E(l)).Append("</li>"); // plain text, never a clickable link
                sb.Append("</ol>");
            }
            if (inc.UncheckedLinks.Count > 0)
            {
                sb.Append("<h2>Endereços importados do auxiliar, não conferidos</h2><p class=\"muted\">Resultados de terceiros que a pessoa ainda não abriu nem conferiu.</p><ol>");
                foreach (var l in inc.UncheckedLinks) sb.Append("<li class=\"mono\">").Append(E(l)).Append("</li>");
                sb.Append("</ol>");
            }

            sb.Append("<h2>Pedidos de remoção e denúncias</h2>");
            if (inc.Requests.Count == 0) sb.Append("<p class=\"muted\">Nenhum.</p>");
            else
            {
                sb.Append("<table><tr><th>Canal</th><th>Enviado em</th><th>Protocolo</th><th>Prazo</th><th>Situação</th><th>Observações</th></tr>");
                foreach (var r in inc.Requests)
                    sb.Append("<tr><td>").Append(E(r.Channel)).Append("</td><td>").Append(Labels.Date(r.SubmittedOn))
                      .Append("</td><td>").Append(E(r.Protocol)).Append("</td><td>").Append(Labels.Date(r.DueOn))
                      .Append("</td><td>").Append(E(Labels.Of(r.Status))).Append("</td><td>").Append(Multiline(r.Notes)).Append("</td></tr>");
                sb.Append("</table>");
            }

            sb.Append("<h2>Linha do tempo</h2>");
            if (inc.Timeline.Count == 0) sb.Append("<p class=\"muted\">Nenhum registro.</p>");
            else
            {
                sb.Append("<table><tr><th>Data</th><th>Tipo</th><th>Registro</th></tr>");
                foreach (var t in inc.Timeline.OrderBy(delegate(TimelineEntry x) { return x.Date; }))
                    sb.Append("<tr><td>").Append(Labels.Date(t.Date)).Append("</td><td>").Append(E(Labels.Of(t.Kind)))
                      .Append("</td><td>").Append(Multiline(t.Text)).Append("</td></tr>");
                sb.Append("</table>");
            }

            sb.Append("<h2>Evidências registradas (por referência)</h2>");
            if (inc.Evidence.Count == 0) sb.Append("<p class=\"muted\">Nenhuma.</p>");
            else
            {
                sb.Append("<p class=\"muted\">O Privora não copia os arquivos. O SHA-256 permite comprovar que o arquivo não foi alterado desde o registro.</p>");
                sb.Append("<table><tr><th>Arquivo</th><th>Tamanho</th><th>SHA-256</th><th>Registrado em</th><th>Nota</th></tr>");
                foreach (var e in inc.Evidence)
                    sb.Append("<tr><td>").Append(E(e.FileName)).Append("</td><td>").Append(E(Labels.Size(e.SizeBytes)))
                      .Append("</td><td class=\"mono\">").Append(E(e.Sha256)).Append("</td><td>").Append(E(Labels.LocalDateTime(e.RegisteredUtc)))
                      .Append("</td><td>").Append(Multiline(e.Note)).Append("</td></tr>");
                sb.Append("</table>");
            }
            sb.Append("<p class=\"muted noprint\">Para gerar PDF, use Imprimir → Salvar como PDF no navegador.</p>");
            sb.Append("</body></html>");
            return sb.ToString();
        }

        /// <summary>
        /// JSON export for sharing, readable by people and programs: ISO 8601 dates (null when unknown), each code
        /// together with its Portuguese label. Evidence full paths are omitted (they reveal the Windows user name and
        /// folders); internal ids are not needed by recipients.
        /// </summary>
        public static string Json(Incident inc)
        {
            var j = new JsonOut();
            j.Open('{');
            j.Prop("formato", "privora-caso"); j.Prop("versaoFormato", 2);
            j.Prop("titulo", inc.Title);
            j.Prop("tipo", inc.Type.ToString()); j.Prop("tipoDescricao", Labels.Of(inc.Type));
            j.Prop("plataforma", inc.Platform);
            j.Prop("situacao", inc.Status.ToString()); j.Prop("situacaoDescricao", Labels.Of(inc.Status));
            j.Prop("descobertoEm", IsoDate(inc.DiscoveredOn));
            j.Prop("registradoEmUtc", IsoUtc(inc.CreatedUtc));
            j.Prop("atualizadoEmUtc", IsoUtc(inc.UpdatedUtc));
            j.Prop("descricao", inc.Description);
            j.Key("links"); j.Open('[');
            foreach (var l in inc.Links) j.Value(l);
            j.Close(']');
            j.Key("linksNaoConferidos"); j.Open('[');
            foreach (var l in inc.UncheckedLinks) j.Value(l);
            j.Close(']');
            j.Key("linhaDoTempo"); j.Open('[');
            foreach (var t in inc.Timeline.OrderBy(x => x.Date))
            {
                j.Open('{'); j.Prop("data", IsoDate(t.Date)); j.Prop("tipo", t.Kind.ToString()); j.Prop("tipoDescricao", Labels.Of(t.Kind)); j.Prop("texto", t.Text); j.Close('}');
            }
            j.Close(']');
            j.Key("pedidos"); j.Open('[');
            foreach (var r in inc.Requests)
            {
                j.Open('{');
                j.Prop("canal", r.Channel); j.Prop("enviadoEm", IsoDate(r.SubmittedOn)); j.Prop("protocolo", r.Protocol); j.Prop("prazo", IsoDate(r.DueOn));
                j.Prop("situacao", r.Status.ToString()); j.Prop("situacaoDescricao", Labels.Of(r.Status)); j.Prop("observacoes", r.Notes);
                j.Close('}');
            }
            j.Close(']');
            j.Key("evidencias"); j.Open('[');
            foreach (var e in inc.Evidence)
            {
                j.Open('{');
                j.Prop("arquivo", e.FileName); j.Prop("tamanhoBytes", e.SizeBytes); j.Prop("sha256", e.Sha256);
                j.Prop("registradoEmUtc", IsoUtc(e.RegisteredUtc));
                j.Prop("arquivoModificadoEmUtc", e.FileLastWriteUtc.Year < 1980 ? null : IsoUtc(e.FileLastWriteUtc));
                j.Prop("nota", e.Note);
                j.Close('}');
            }
            j.Close(']');
            j.Close('}');
            return j.ToString();
        }

        private static string IsoDate(DateTime? d) { return d.HasValue ? d.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : null; }

        private static string IsoUtc(DateTime d)
        {
            var u = d.Kind == DateTimeKind.Local ? d.ToUniversalTime() : DateTime.SpecifyKind(d, DateTimeKind.Utc);
            return u.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Minimal indented JSON writer (no dependency, C# 5).</summary>
        private sealed class JsonOut
        {
            private readonly StringBuilder _sb = new StringBuilder();
            private readonly System.Collections.Generic.Stack<bool> _first = new System.Collections.Generic.Stack<bool>();
            private bool _afterKey;

            private void Sep()
            {
                if (_afterKey) { _afterKey = false; return; }
                if (_first.Count == 0) return;
                if (!_first.Peek()) _sb.Append(',');
                _first.Pop(); _first.Push(false);
                _sb.Append('\n').Append(' ', 2 * _first.Count);
            }

            public void Open(char c) { Sep(); _sb.Append(c); _first.Push(true); }

            public void Close(char c)
            {
                bool empty = _first.Pop();
                if (!empty) _sb.Append('\n').Append(' ', 2 * _first.Count);
                _sb.Append(c);
            }

            public void Key(string k) { Sep(); Str(k); _sb.Append(": "); _afterKey = true; }
            public void Value(string v) { Sep(); if (v == null) _sb.Append("null"); else Str(v); }
            public void Prop(string k, string v) { Key(k); Value(v); }
            public void Prop(string k, long v) { Key(k); Sep(); _sb.Append(v.ToString(System.Globalization.CultureInfo.InvariantCulture)); }

            private void Str(string s)
            {
                _sb.Append('"');
                foreach (char c in s)
                {
                    switch (c)
                    {
                        case '"': _sb.Append("\\\""); break;
                        case '\\': _sb.Append("\\\\"); break;
                        case '\n': _sb.Append("\\n"); break;
                        case '\r': _sb.Append("\\r"); break;
                        case '\t': _sb.Append("\\t"); break;
                        default:
                            if (c < 0x20 || c == (char)0x2028 || c == (char)0x2029) _sb.Append("\\u").Append(((int)c).ToString("x4"));
                            else _sb.Append(c);
                            break;
                    }
                }
                _sb.Append('"');
            }

            public override string ToString() { return _sb.ToString(); }
        }

        /// <summary>
        /// Writes the file atomically and never leaves a plaintext temp file behind on failure. The temp file has a
        /// unique name created exclusively (FileMode.CreateNew), so an unrelated file next to the target — for example
        /// one called "relatorio.html.tmp" — is never overwritten or deleted.
        /// </summary>
        public static void WriteFile(string path, string content)
        {
            string full = Path.GetFullPath(path);
            string dir = Path.GetDirectoryName(full);
            string tmp = Path.Combine(dir, "." + Path.GetFileName(full) + "." + Guid.NewGuid().ToString("N") + ".privora-tmp");
            bool created = false;
            try
            {
                var bytes = new UTF8Encoding(false).GetBytes(content);
                using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    fs.Write(bytes, 0, bytes.Length);
                }
                if (File.Exists(full)) File.Replace(tmp, full, null);
                else File.Move(tmp, full);
                created = false; // moved into place
            }
            finally
            {
                if (created)
                    try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static void Row(StringBuilder sb, string k, string v)
        {
            sb.Append("<tr><th>").Append(E(k)).Append("</th><td>").Append(E(string.IsNullOrEmpty(v) ? "—" : v)).Append("</td></tr>");
        }

        private static string Multiline(string s) { return E(s ?? "").Replace("\r\n", "\n").Replace("\n", "<br>"); }

        public static string E(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '&': sb.Append("&amp;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&#39;"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }
    }
}
