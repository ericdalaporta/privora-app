using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Privora.Core.Imaging;

namespace Privora.Engine
{
    /// <summary>
    /// Support is declared only after a real decode: lists the WIC decoders registered on this machine, then encodes a
    /// synthetic picture in every format WPF can write and decodes it through the canonical decoder. Formats WPF cannot
    /// write (WebP, HEIC, AVIF) are tested only with sample files given in --samples.
    /// </summary>
    internal static class Codecs
    {
        private const string DecoderCategory = @"SOFTWARE\Classes\CLSID\{7ED96837-96F0-4812-B211-F13C24117ED3}\Instance";

        public static int Run(string[] a)
        {
            var report = new List<string>();
            report.Add("# Decodificadores WIC registrados (HKLM, não inclui codecs empacotados da Microsoft Store)");
            using (var cat = Registry.LocalMachine.OpenSubKey(DecoderCategory))
            {
                if (cat == null) report.Add("(categoria de decodificadores não encontrada)");
                else
                    foreach (var clsid in cat.GetSubKeyNames().OrderBy(x => x))
                    {
                        string name = "", exts = "", mimes = "";
                        using (var inst = cat.OpenSubKey(clsid)) if (inst != null) name = Convert.ToString(inst.GetValue("FriendlyName", ""));
                        using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\CLSID\" + clsid))
                        {
                            if (k != null)
                            {
                                if (name == "") name = Convert.ToString(k.GetValue("FriendlyName", ""));
                                exts = Convert.ToString(k.GetValue("FileExtensions", ""));
                                mimes = Convert.ToString(k.GetValue("MimeTypes", ""));
                            }
                        }
                        report.Add(name + " | " + exts + " | " + mimes);
                    }
            }

            report.Add("");
            report.Add("# Decodificação real pelo decodificador canônico (imagem sintética 320x240)");
            var src = Tx.Render(320, 240, dc =>
            {
                dc.DrawRectangle(new LinearGradientBrush(Colors.SteelBlue, Colors.Orange, 30), null, new System.Windows.Rect(0, 0, 320, 240));
                dc.DrawEllipse(Brushes.White, new Pen(Brushes.Black, 3), new System.Windows.Point(160, 120), 70, 50);
            });
            var encoders = new List<KeyValuePair<string, BitmapEncoder>>
            {
                new KeyValuePair<string, BitmapEncoder>("JPEG", new JpegBitmapEncoder { QualityLevel = 90 }),
                new KeyValuePair<string, BitmapEncoder>("PNG", new PngBitmapEncoder()),
                new KeyValuePair<string, BitmapEncoder>("BMP", new BmpBitmapEncoder()),
                new KeyValuePair<string, BitmapEncoder>("GIF", new GifBitmapEncoder()),
                new KeyValuePair<string, BitmapEncoder>("TIFF", new TiffBitmapEncoder()),
                new KeyValuePair<string, BitmapEncoder>("JPEG XR (WMP)", new WmpBitmapEncoder())
            };
            string pngSha = null;
            foreach (var kv in encoders)
            {
                byte[] bytes;
                kv.Value.Frames.Add(BitmapFrame.Create(src));
                using (var ms = new MemoryStream()) { kv.Value.Save(ms); bytes = ms.ToArray(); }
                report.Add(Probe(kv.Key, bytes, ref pngSha));
            }
            // PNG with alpha: transparent areas are composited over white, deterministically
            var alpha = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 0, 0, 255, 0, 0, 0, 255, 255 }, 8);
            var pe = new PngBitmapEncoder(); pe.Frames.Add(BitmapFrame.Create(alpha));
            using (var ms = new MemoryStream())
            {
                pe.Save(ms);
                var c = Canonicalizer.Load(ms.ToArray(), DecodeLimits.Default);
                report.Add("PNG com transparência: alfa detectado=" + c.HadAlpha + ", pixel transparente vira " + c.Bgr32[0] + "," + c.Bgr32[1] + "," + c.Bgr32[2] + " (esperado 255,255,255)");
            }

            string samples = Program.Opt(a, "--samples", null);
            if (samples != null && Directory.Exists(samples))
            {
                report.Add("");
                report.Add("# Arquivos de amostra informados");
                foreach (var f in Directory.GetFiles(samples))
                {
                    string dummy = null;
                    report.Add(Path.GetFileName(f) + ": " + Probe(ImageFormatSniffer.Detect(File.ReadAllBytes(f)).ToString(), File.ReadAllBytes(f), ref dummy));
                }
            }
            else
            {
                report.Add("");
                report.Add("WebP, HEIC/HEIF e AVIF: sem amostra, suporte NÃO verificado nesta máquina (use --samples <pasta>).");
            }

            foreach (var l in report) Console.WriteLine(l);
            string outDir = Program.Opt(a, "--out", null);
            if (outDir != null) { Directory.CreateDirectory(outDir); File.WriteAllLines(Path.Combine(outDir, "codecs.txt"), report, new UTF8Encoding(false)); }
            return 0;
        }

        private static string Probe(string label, byte[] bytes, ref string pngSha)
        {
            var kind = ImageFormatSniffer.Detect(bytes);
            try
            {
                var c = Canonicalizer.Load(bytes, DecodeLimits.Default);
                if (label == "PNG") pngSha = c.PixelSha256;
                bool lossless = label == "PNG" || label == "BMP" || label == "TIFF";
                string same = pngSha != null && lossless && label != "PNG" ? (c.PixelSha256 == pngSha ? "; pixels idênticos ao PNG" : "; pixels DIFERENTES do PNG") : "";
                return label + ": OK (assinatura " + kind + ", " + c.Width + "x" + c.Height + same + ")";
            }
            catch (Exception ex) { return label + ": FALHOU (assinatura " + kind + "): " + ex.GetType().Name; }
        }
    }
}
