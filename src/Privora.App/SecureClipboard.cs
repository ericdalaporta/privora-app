using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Privora.App
{
    /// <summary>
    /// Copies text while asking Windows not to keep it in clipboard history or sync it to the cloud
    /// (documented clipboard formats), and clears it after a timeout if it is still ours.
    /// </summary>
    public static class SecureClipboard
    {
        private static DispatcherTimer _timer;
        private static string _ownedText;   // what Privora last copied, to clear only our own content
        private static string _ownedToken;

        /// <summary>Clears the clipboard now if it still holds what Privora copied (used on exit, wipe and photo change).</summary>
        public static void ClearIfOwned()
        {
            if (_timer != null) _timer.Stop();
            try
            {
                if (_ownedToken != null && Clipboard.ContainsData(Marker) && _ownedToken.Equals(Clipboard.GetData(Marker) as string)) Clipboard.Clear();
                else if (_ownedText != null && Clipboard.ContainsText() && Clipboard.GetText() == _ownedText) Clipboard.Clear();
            }
            catch (Exception) { /* clipboard busy: ignore */ }
            _ownedText = null; _ownedToken = null;
        }

        public static void SetText(string text, TimeSpan clearAfter)
        {
            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, text);
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", Dword(0));
            data.SetData("CanIncludeInClipboardHistory", Dword(0));
            data.SetData("CanUploadToCloudClipboard", Dword(0));
            Clipboard.SetDataObject(data, true);
            _ownedText = text; _ownedToken = null;
            StartTimer(clearAfter);
        }

        /// <summary>Copies a picture with the same history/cloud exclusions; cleared after the timeout if still ours.</summary>
        public static void SetImage(System.Windows.Media.Imaging.BitmapSource image, TimeSpan clearAfter)
        {
            string token = Guid.NewGuid().ToString("N");
            var data = new DataObject();
            data.SetImage(image);
            data.SetData(Marker, token);
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", Dword(0));
            data.SetData("CanIncludeInClipboardHistory", Dword(0));
            data.SetData("CanUploadToCloudClipboard", Dword(0));
            Clipboard.SetDataObject(data, true);
            _ownedText = null; _ownedToken = token;
            StartTimer(clearAfter);
        }

        private static void StartTimer(TimeSpan clearAfter)
        {
            if (_timer != null) _timer.Stop();
            _timer = new DispatcherTimer { Interval = clearAfter };
            _timer.Tick += delegate { ClearIfOwned(); };
            _timer.Start();
        }

        private const string Marker = "Privora.ClipboardOwner";

        private static MemoryStream Dword(int v) { return new MemoryStream(BitConverter.GetBytes(v)); }
    }
}
