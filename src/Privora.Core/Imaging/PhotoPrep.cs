using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Privora.Core.Imaging
{
    /// <summary>What a photo file reveals besides the picture itself.</summary>
    public sealed class PhotoInfo
    {
        public int Width;
        public int Height;
        public long SizeBytes;
        public bool HasLocation;
        public bool HasCamera;
        public bool HasDateTaken;
        public int Orientation = 1; // EXIF orientation (1 = normal)
        /// <summary>XMP, IPTC or PNG text blocks: may hold location, author or dates that are not read individually.</summary>
        public bool HasOtherMetadata;
        public bool HasHiddenData { get { return HasLocation || HasCamera || HasDateTaken || HasOtherMetadata; } }
    }

    /// <summary>
    /// Prepares a photo for a manual web search: inspects hidden data (location, camera, date) and writes a clean
    /// JPEG copy with pixels only, so nothing beyond the picture is sent if the person decides to upload it.
    /// Copies live in a temporary Privora folder and are deleted by the app (CleanupWorkDir).
    /// </summary>
    public static class PhotoPrep
    {
        public const int MaxSide = 4096;
        public const string CleanFileName = "foto-para-busca.jpg";

        /// <summary>
        /// %TEMP%\Privora-busca. In test mode with a redirected data folder it lives inside that folder, so automated
        /// tests never touch the copies of a real instance.
        /// </summary>
        public static string WorkDir
        {
            get
            {
                bool test = Environment.GetEnvironmentVariable(AppPaths.TestModeEnv) == "1" && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(AppPaths.DataDirEnv));
                return test ? Path.Combine(AppPaths.DataDir, "busca-temporaria") : Path.Combine(Path.GetTempPath(), "Privora-busca");
            }
        }

        public static PhotoInfo Inspect(string path)
        {
            var info = new PhotoInfo();
            byte[] bytes = File.ReadAllBytes(path);
            info.SizeBytes = bytes.LongLength;
            using (var ms = new MemoryStream(bytes, false))
            {
                var frame = BitmapDecoder.Create(ms, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
                info.Width = frame.PixelWidth;
                info.Height = frame.PixelHeight;
                var meta = frame.Metadata as BitmapMetadata;
                if (meta != null)
                {
                    info.HasLocation = Has(meta, "/app1/ifd/gps") || Has(meta, "/ifd/gps") || Has(meta, "System.GPS.Latitude");
                    info.HasCamera = Has(meta, "/app1/ifd/{ushort=271}") || Has(meta, "/app1/ifd/{ushort=272}") || Has(meta, "/ifd/{ushort=271}") || Has(meta, "/ifd/{ushort=272}");
                    info.HasDateTaken = Has(meta, "/app1/ifd/exif/{ushort=36867}") || Has(meta, "/ifd/exif/{ushort=36867}") || Has(meta, "/app1/ifd/{ushort=306}");
                    object o = Get(meta, "/app1/ifd/{ushort=274}") ?? Get(meta, "/ifd/{ushort=274}");
                    if (o is ushort) info.Orientation = (ushort)o;
                }
            }
            // byte markers of metadata blocks this code does not parse field by field (best effort, never trusted as "clean")
            info.HasOtherMetadata = Contains(bytes, "http://ns.adobe.com/xap/1.0/") || Contains(bytes, "Photoshop 3.0") ||
                                    Contains(bytes, "tEXt") || Contains(bytes, "iTXt") || Contains(bytes, "zTXt") || Contains(bytes, "eXIf");
            return info;
        }

        private static bool Contains(byte[] data, string ascii)
        {
            byte[] p = System.Text.Encoding.ASCII.GetBytes(ascii);
            for (int i = 0; i <= data.Length - p.Length; i++)
            {
                if (data[i] != p[0]) continue;
                int k = 1;
                while (k < p.Length && data[i + k] == p[k]) k++;
                if (k == p.Length) return true;
            }
            return false;
        }

        private static object Get(BitmapMetadata m, string q)
        {
            try { return m.ContainsQuery(q) ? m.GetQuery(q) : null; }
            catch (Exception) { return null; } // query not supported by this container (e.g. PNG)
        }

        private static bool Has(BitmapMetadata m, string q) { return Get(m, q) != null; }

        /// <summary>Writes a pixels-only JPEG (no EXIF, GPS, camera or XMP data), upright, at most MaxSide pixels.</summary>
        public static string CreateCleanCopy(string sourcePath, string destDir)
        {
            var info = Inspect(sourcePath);
            byte[] bytes = File.ReadAllBytes(sourcePath);
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bi.StreamSource = new MemoryStream(bytes, false);
            if (Math.Max(info.Width, info.Height) > MaxSide)
            {
                if (info.Width >= info.Height) bi.DecodePixelWidth = MaxSide; else bi.DecodePixelHeight = MaxSide;
            }
            bi.EndInit();
            BitmapSource src = Upright(bi, info.Orientation);
            if (src.Format != PixelFormats.Bgr32) src = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0);

            // copy raw pixels into a brand-new bitmap so no metadata object can travel to the encoder
            int stride = src.PixelWidth * 4;
            var px = new byte[stride * src.PixelHeight];
            src.CopyPixels(px, stride, 0);
            var clean = BitmapSource.Create(src.PixelWidth, src.PixelHeight, 96, 96, PixelFormats.Bgr32, null, px, stride);

            Directory.CreateDirectory(destDir);
            string dest = Path.Combine(destDir, CleanFileName);
            var enc = new JpegBitmapEncoder { QualityLevel = 92 };
            enc.Frames.Add(BitmapFrame.Create(clean, null, null, null));
            using (var fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None)) enc.Save(fs);
            return dest;
        }

        internal static BitmapSource Upright(BitmapSource src, int orientation)
        {
            Transform t;
            switch (orientation)
            {
                case 2: t = new ScaleTransform(-1, 1); break;
                case 3: t = new RotateTransform(180); break;
                case 4: t = new ScaleTransform(1, -1); break;
                case 5: t = new TransformGroup { Children = { new RotateTransform(90), new ScaleTransform(-1, 1) } }; break;
                case 6: t = new RotateTransform(90); break;
                case 7: t = new TransformGroup { Children = { new RotateTransform(270), new ScaleTransform(-1, 1) } }; break;
                case 8: t = new RotateTransform(270); break;
                default: return src;
            }
            var tb = new TransformedBitmap(src, t);
            tb.Freeze();
            return tb;
        }

        /// <summary>A fresh, empty folder for one prepared photo.</summary>
        public static string NewSessionDir()
        {
            return Path.Combine(WorkDir, Guid.NewGuid().ToString("N"));
        }

        /// <summary>Deletes one prepared-copy folder, refusing any path outside WorkDir. Returns false if it could not.</summary>
        public static bool DeleteSession(string sessionDir)
        {
            string root = Path.GetFullPath(WorkDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(sessionDir);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || full.Length <= root.Length) return false;
            try { if (Directory.Exists(full)) Directory.Delete(full, true); return true; }
            catch (IOException) { return false; }          // e.g. the browser still has the file open; removed at next start/exit
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>Deletes every prepared copy. Only touches Privora's own temporary folder.</summary>
        public static void CleanupWorkDir()
        {
            try { if (Directory.Exists(WorkDir)) Directory.Delete(WorkDir, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
