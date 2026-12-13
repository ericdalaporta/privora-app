// Phase 03 proof of concept: validates the zero-download stack (in-box csc + WPF + DPAPI + WIC).
// Build: see poc/run-poc.ps1. Uses only synthetic data.
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public static class Poc
{
    [STAThread]
    public static int Main()
    {
        int failures = 0;
        // 1. DPAPI round trip
        try
        {
            byte[] plain = Encoding.UTF8.GetBytes("dado sintetico de teste");
            byte[] entropy = Encoding.UTF8.GetBytes("privora-poc");
            byte[] enc = ProtectedData.Protect(plain, entropy, DataProtectionScope.CurrentUser);
            byte[] dec = ProtectedData.Unprotect(enc, entropy, DataProtectionScope.CurrentUser);
            bool ok = Encoding.UTF8.GetString(dec) == "dado sintetico de teste" && Encoding.UTF8.GetString(enc).IndexOf("sintetico") < 0;
            Console.WriteLine("DPAPI: " + (ok ? "OK" : "FALHA"));
            if (!ok) failures++;
        }
        catch (Exception ex) { Console.WriteLine("DPAPI: FALHA " + ex.GetType().Name); failures++; }

        // 2. Synthetic image render -> PNG/JPEG encode -> decode via WIC
        try
        {
            var sw = Stopwatch.StartNew();
            int n = 20;
            for (int i = 0; i < n; i++)
            {
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new LinearGradientBrush(Colors.Navy, Colors.Orange, 30 + i), null, new Rect(0, 0, 1024, 768));
                    dc.DrawEllipse(Brushes.White, null, new Point(300 + i * 10, 300), 120, 80);
                }
                var rtb = new RenderTargetBitmap(1024, 768, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                var jpg = new JpegBitmapEncoder { QualityLevel = 85 };
                jpg.Frames.Add(BitmapFrame.Create(rtb));
                var ms = new MemoryStream();
                jpg.Save(ms);
                ms.Position = 0;
                var frame = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                var conv = new FormatConvertedBitmap(frame, PixelFormats.Bgr32, null, 0);
                var px = new byte[conv.PixelWidth * conv.PixelHeight * 4];
                conv.CopyPixels(px, conv.PixelWidth * 4, 0);
            }
            sw.Stop();
            double perSec = n / sw.Elapsed.TotalSeconds;
            Console.WriteLine("WIC encode+decode 1024x768: " + perSec.ToString("F1") + " img/s");
        }
        catch (Exception ex) { Console.WriteLine("WIC: FALHA " + ex); failures++; }

        // 3. WPF window opens and closes
        try
        {
            var app = new Application();
            var w = new Window { Title = "Privora PoC", Width = 300, Height = 200, Content = new TextBlock { Text = "Olá" } };
            w.Loaded += delegate { Console.WriteLine("WPF window: OK"); w.Dispatcher.BeginInvoke(new Action(w.Close), DispatcherPriority.ApplicationIdle); };
            app.Run(w);
        }
        catch (Exception ex) { Console.WriteLine("WPF: FALHA " + ex.GetType().Name); failures++; }

        Console.WriteLine(failures == 0 ? "POC: TODOS OK" : "POC: " + failures + " falha(s)");
        return failures;
    }
}
