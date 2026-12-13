using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Privora.Core.Imaging
{
    public enum ImageFormatKind { Unknown, Jpeg, Png, Gif, Bmp, Tiff, Webp, Heif, Avif, Ico, JpegXr }

    /// <summary>Identifies the real container format from magic bytes; the file extension is never trusted.</summary>
    public static class ImageFormatSniffer
    {
        public static ImageFormatKind Detect(byte[] b)
        {
            if (b == null || b.Length < 12) return ImageFormatKind.Unknown;
            if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ImageFormatKind.Jpeg;
            if (b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G') return ImageFormatKind.Png;
            if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8') return ImageFormatKind.Gif;
            if (b[0] == 'B' && b[1] == 'M') return ImageFormatKind.Bmp;
            if ((b[0] == 'I' && b[1] == 'I' && b[2] == 42 && b[3] == 0) || (b[0] == 'M' && b[1] == 'M' && b[2] == 0 && b[3] == 42)) return ImageFormatKind.Tiff;
            if (b[0] == 'I' && b[1] == 'I' && b[2] == 0xBC) return ImageFormatKind.JpegXr;
            if (b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return ImageFormatKind.Webp;
            if (b[0] == 0 && b[1] == 0 && b[2] == 1 && b[3] == 0) return ImageFormatKind.Ico;
            if (b[4] == 'f' && b[5] == 't' && b[6] == 'y' && b[7] == 'p')
            {
                string brand = System.Text.Encoding.ASCII.GetString(b, 8, 4);
                if (brand == "avif" || brand == "avis") return ImageFormatKind.Avif;
                if (brand == "heic" || brand == "heix" || brand == "hevc" || brand == "heim" || brand == "heis" || brand == "mif1" || brand == "msf1") return ImageFormatKind.Heif;
            }
            return ImageFormatKind.Unknown;
        }
    }

    /// <summary>Limits that protect against oversized or hostile files ("decompression bombs").</summary>
    public sealed class DecodeLimits
    {
        public long MaxFileBytes = 256L * 1024 * 1024;
        public long MaxPixels = 150L * 1000 * 1000;   // header dimensions, checked before any full decode
        public int MaxSide = ImageLoader.MaxSide;       // decode downscale (WIC scales during decoding)
        public static readonly DecodeLimits Default = new DecodeLimits();
    }

    public sealed class ImageRejectedException : Exception
    {
        public ImageRejectedException(string message) : base(message) { }
    }

    /// <summary>
    /// Deterministic canonical form of a picture: real format, EXIF orientation applied, transparency composited over
    /// white, Bgr32, longest side at most MaxSide. PixelSha256 identifies the decoded pixels, so two files with the same
    /// picture and different metadata get the same value (ADR-0009).
    /// </summary>
    public sealed class CanonicalImage
    {
        public ImageFormatKind Format;
        public int OriginalWidth, OriginalHeight;
        public int Orientation = 1;
        public bool HadAlpha;
        public int Width, Height;
        public byte[] Bgr32;      // Width * Height * 4
        public string PixelSha256;

        public float[] Luma() { return Pdq.LumaFromBgr32(Bgr32, Width, Height, Width * 4); }
    }

    public static class Canonicalizer
    {
        public static CanonicalImage Load(byte[] bytes, DecodeLimits limits)
        {
            limits = limits ?? DecodeLimits.Default;
            if (bytes.LongLength > limits.MaxFileBytes) throw new ImageRejectedException("Arquivo grande demais.");
            var c = new CanonicalImage { Format = ImageFormatSniffer.Detect(bytes) };
            BitmapFrame probe;
            try
            {
                using (var ms = new MemoryStream(bytes, false))
                {
                    probe = BitmapDecoder.Create(ms, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                    c.OriginalWidth = probe.PixelWidth;
                    c.OriginalHeight = probe.PixelHeight;
                    c.Orientation = ReadOrientation(probe);
                }
            }
            catch (NotSupportedException)
            {
                // no WIC decoder on this machine: say which format the bytes look like (never trust the extension)
                throw new ImageRejectedException(c.Format == ImageFormatKind.Unknown ? "Formato não reconhecido." : "Formato " + c.Format + " sem decodificador neste Windows.");
            }
            catch (FileFormatException) { throw new ImageRejectedException("Arquivo de imagem corrompido."); }
            if (c.OriginalWidth <= 0 || c.OriginalHeight <= 0) throw new ImageRejectedException("Dimensões inválidas.");
            if ((long)c.OriginalWidth * c.OriginalHeight > limits.MaxPixels) throw new ImageRejectedException("Imagem com pixels demais.");

            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bi.StreamSource = new MemoryStream(bytes, false);
            if (limits.MaxSide > 0 && Math.Max(c.OriginalWidth, c.OriginalHeight) > limits.MaxSide)
            {
                if (c.OriginalWidth >= c.OriginalHeight) bi.DecodePixelWidth = limits.MaxSide; else bi.DecodePixelHeight = limits.MaxSide;
            }
            bi.EndInit();
            BitmapSource src = PhotoPrep.Upright(bi, c.Orientation);
            c.HadAlpha = HasAlphaBits(src.Format);
            src = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
            int w = src.PixelWidth, h = src.PixelHeight, stride = w * 4;
            var px = new byte[stride * h];
            src.CopyPixels(px, stride, 0);
            // composite over white: the colour hidden under transparent pixels must not change the hashes
            for (int i = 0; i < px.Length; i += 4)
            {
                int a = px[i + 3];
                if (a != 255)
                {
                    px[i] = (byte)((px[i] * a + 255 * (255 - a) + 127) / 255);
                    px[i + 1] = (byte)((px[i + 1] * a + 255 * (255 - a) + 127) / 255);
                    px[i + 2] = (byte)((px[i + 2] * a + 255 * (255 - a) + 127) / 255);
                }
                px[i + 3] = 255;
            }
            c.Width = w; c.Height = h; c.Bgr32 = px;
            using (var sha = SHA256.Create())
            {
                var head = BitConverter.GetBytes(w);
                sha.TransformBlock(head, 0, 4, null, 0);
                head = BitConverter.GetBytes(h);
                sha.TransformBlock(head, 0, 4, null, 0);
                sha.TransformFinalBlock(px, 0, px.Length);
                c.PixelSha256 = Hex.Of(sha.Hash);
            }
            return c;
        }

        private static bool HasAlphaBits(PixelFormat f)
        {
            return f == PixelFormats.Bgra32 || f == PixelFormats.Pbgra32 || f == PixelFormats.Prgba64 || f == PixelFormats.Rgba64 || f == PixelFormats.Rgba128Float || f == PixelFormats.Prgba128Float;
        }

        private static int ReadOrientation(BitmapFrame frame)
        {
            try
            {
                var meta = frame.Metadata as BitmapMetadata;
                if (meta == null) return 1;
                foreach (var q in new[] { "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" })
                {
                    try
                    {
                        if (meta.ContainsQuery(q))
                        {
                            object o = meta.GetQuery(q);
                            if (o is ushort) { int v = (ushort)o; return v >= 1 && v <= 8 ? v : 1; }
                        }
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return 1;
        }
    }
}
