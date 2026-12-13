using System;
using System.IO;
using System.Linq;

namespace Privora.NetProbe
{
    internal static class VisionBudget
    {
        // Both Vision callers send exactly one image and one feature per POST.
        // Rolling window also covers 31-day months and timezone changes.
        /// <summary>Offline tests only: a temporary counter, so simulated sends never touch the real one.</summary>
        internal static string PathOverride;

        internal static void Reserve()
        {
            string path = PathOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Privora-Local", "quota", "vision.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (!TryReserve(path, DateTime.UtcNow))
                throw new PolicyBlockedException("Vision bloqueado: limite local de 900 tentativas nos ultimos 32 dias.");
        }

        internal static bool TryReserve(string path, DateTime now)
        {
            using (var f = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                if (f.Length % 8 != 0) throw new InvalidDataException("Contador Vision invalido.");
                long start = now.AddDays(-32).Ticks;
                var reader = new BinaryReader(f);
                long previous = 0;
                int count = 0;
                while (f.Position < f.Length)
                {
                    long t = reader.ReadInt64();
                    if (t <= 0 || t < previous || t > now.Ticks) throw new InvalidDataException("Confira o relogio e o contador Vision.");
                    previous = t;
                    if (t > start) count++;
                }
                if (count >= 900) return false;
                var bytes = BitConverter.GetBytes(now.Ticks);
                f.Write(bytes, 0, bytes.Length);
                f.Flush(true);
                return true;
            }
        }
    }
}
