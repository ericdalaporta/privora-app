using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Privora — Instalador")]
[assembly: AssemblyProduct("Privora")]
[assembly: AssemblyCopyright("Privora contributors")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]
[assembly: AssemblyInformationalVersion("0.3.0")]

namespace Privora.Setup
{
    public sealed class SetupOptions
    {
        public string InstallDir;
        public bool StartMenuShortcut = true;
        public bool DesktopShortcut;
        public bool Registry = true;
        public bool RemoveData;
        public bool Silent;

        public static string DefaultDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Privora"); }
        }
    }

    public sealed class SetupException : Exception
    {
        public int ExitCode { get; private set; }
        public SetupException(int code, string message) : base(message) { ExitCode = code; }
    }

    /// <summary>Per-user installer/uninstaller logic (ADR-0005). No admin rights, no network.</summary>
    public static class Installer
    {
        public const string Version = "0.3.0";
        public const string AppExe = "Privora.exe";
        public const string UninstallExe = "Uninstall.exe";
        public const string ManifestFile = "install.manifest";
        public const string RegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PrivoraLocal";
        public const string DataFolderName = "Privora-Local"; // must match Privora.Core.AppPaths.DataFolderName
        private const string PayloadName = "Privora.Payload.zip";

        public static string StartMenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Privora.lnk"); } }
        public static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Privora.lnk"); } }
        public static string DataDir
        {
            get
            {
                string over = Environment.GetEnvironmentVariable("PRIVORA_DATA_DIR");
                if (!string.IsNullOrWhiteSpace(over) && Environment.GetEnvironmentVariable("PRIVORA_TEST_MODE") == "1") return Path.GetFullPath(over);
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DataFolderName);
            }
        }

        public static void Install(SetupOptions opt, Action<string> log)
        {
            string dir = Path.GetFullPath(opt.InstallDir);
            EnsureNotRunning(dir);
            Directory.CreateDirectory(dir);
            // Files replaced during an upgrade are first moved to a backup folder so a failure restores the previous version.
            string backup = Path.Combine(dir, ".privora-backup-" + Guid.NewGuid().ToString("N"));
            var written = new List<string>();
            var backedUp = new List<string>();
            var createdLinks = new List<string>();
            try
            {
                var entries = new List<string>();
                using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadName))
                {
                    if (payload == null) throw new SetupException(4, "Pacote do aplicativo ausente no instalador.");
                    using (var zip = new ZipArchive(payload, ZipArchiveMode.Read))
                    {
                        foreach (var entry in zip.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name)) continue;
                            string target = SafeTarget(dir, entry.FullName);
                            Backup(dir, backup, entry.FullName, backedUp);
                            Directory.CreateDirectory(Path.GetDirectoryName(target));
                            log("Copiando " + entry.FullName);
                            written.Add(entry.FullName);
                            entry.ExtractToFile(target, false);
                            entries.Add(entry.FullName);
                        }
                    }
                }
                string self = Assembly.GetExecutingAssembly().Location;
                Backup(dir, backup, UninstallExe, backedUp);
                written.Add(UninstallExe);
                File.Copy(self, Path.Combine(dir, UninstallExe), false);
                entries.Add(UninstallExe);
                entries.Add(ManifestFile);
                Backup(dir, backup, ManifestFile, backedUp);
                written.Add(ManifestFile);
                File.WriteAllLines(Path.Combine(dir, ManifestFile), entries, Encoding.UTF8);

                string exe = Path.Combine(dir, AppExe);
                if (opt.StartMenuShortcut) { log("Criando atalho no Menu Iniciar"); if (CreateShortcut(StartMenuLink, exe, dir)) createdLinks.Add(StartMenuLink); }
                if (opt.DesktopShortcut) { log("Criando atalho na área de trabalho"); if (CreateShortcut(DesktopLink, exe, dir)) createdLinks.Add(DesktopLink); }
                if (opt.Registry) { log("Registrando desinstalação"); WriteRegistry(dir); }
                DeleteDirQuietly(backup);
                log("Instalação concluída.");
            }
            catch
            {
                foreach (var f in written) TryDeleteFile(Path.Combine(dir, f));
                foreach (var rel in backedUp)
                {
                    try { File.Move(Path.Combine(backup, rel), Path.Combine(dir, rel)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                foreach (var l in createdLinks) TryDeleteFile(l);
                DeleteDirQuietly(backup);
                TryDeleteEmptyDir(dir);
                throw;
            }
        }

        private static string SafeTarget(string dir, string rel)
        {
            string target = Path.GetFullPath(Path.Combine(dir, rel));
            if (!target.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                throw new SetupException(5, "Pacote inválido.");
            return target;
        }

        private static void Backup(string dir, string backup, string rel, List<string> backedUp)
        {
            string src = SafeTarget(dir, rel);
            if (!File.Exists(src)) return;
            string dst = Path.Combine(backup, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Move(src, dst); // throws if the file is locked -> install aborts and restores
            backedUp.Add(rel);
        }

        private static void DeleteDirQuietly(string d)
        {
            try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        public static void Uninstall(SetupOptions opt, Action<string> log)
        {
            string dir = Path.GetFullPath(opt.InstallDir);
            EnsureNotRunning(dir);
            string manifest = Path.Combine(dir, ManifestFile);
            if (!File.Exists(manifest)) throw new SetupException(6, "Instalação do Privora não encontrada em " + dir);
            foreach (var rel in File.ReadAllLines(manifest).Where(l => l.Trim().Length > 0))
            {
                string full = Path.GetFullPath(Path.Combine(dir, rel));
                if (!full.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                log("Removendo " + rel);
                TryDeleteFile(full);
            }
            TryDeleteFile(manifest);
            TryDeleteEmptyDir(dir);
            string exePath = Path.Combine(dir, AppExe);
            if (opt.StartMenuShortcut)
            {
                DeleteShortcutIfOurs(StartMenuLink, exePath);
                DeleteShortcutIfOurs(DesktopLink, exePath);
            }
            if (opt.Registry) { try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(RegKey, false); } catch (Exception) { } }
            if (opt.RemoveData)
            {
                log("Apagando dados do Privora");
                var left = WipeData(DataDir);
                if (left.Count > 0) throw new SetupException(7, "O programa foi removido, mas " + left.Count + " arquivo(s) de dados não puderam ser apagados em " + DataDir + ". Feche programas que possam usá-los e apague a pasta manualmente.");
            }
            log("Desinstalação concluída.");
        }

        /// <summary>Overwrites and deletes only the files Privora creates in its data folder. Returns files that remain.</summary>
        public static List<string> WipeData(string dataDir)
        {
            var left = new List<string>();
            if (!Directory.Exists(dataDir)) return left;
            var files = new List<string>();
            foreach (var pattern in new[] { "privora.dat", "privora.dat.tmp", "privora.dat.ilegivel-*", "privora.dat.senha-esquecida-*" }) // senha-esquecida: ADR-0015
                files.AddRange(Directory.GetFiles(dataDir, pattern));
            string logs = Path.Combine(dataDir, "logs");
            if (Directory.Exists(logs)) files.AddRange(Directory.GetFiles(logs, "privora.log*"));
            string bridge = Path.Combine(dataDir, "ponte"); // ADR-0014 hand-off from the helper (must match ResultBridge.FolderName)
            if (Directory.Exists(bridge) && (new DirectoryInfo(bridge).Attributes & FileAttributes.ReparsePoint) == 0)
                files.AddRange(Directory.GetFiles(bridge, "resultados.bin*"));
            foreach (var f in files) { WipeFile(f); if (File.Exists(f)) left.Add(f); }
            TryDeleteEmptyDir(logs);
            TryDeleteEmptyDir(bridge);
            TryDeleteEmptyDir(dataDir);
            return left;
        }

        private static void WipeFile(string path)
        {
            try
            {
                var fi = new FileInfo(path);
                if ((fi.Attributes & FileAttributes.ReadOnly) != 0) fi.Attributes &= ~FileAttributes.ReadOnly;
                long len = new FileInfo(path).Length;
                using (var rng = RandomNumberGenerator.Create())
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    var buf = new byte[65536];
                    for (long done = 0; done < len; done += buf.Length) { rng.GetBytes(buf); fs.Write(buf, 0, (int)Math.Min(buf.Length, len - done)); }
                    fs.Flush(true);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            TryDeleteFile(path);
        }

        public static string InstalledDirFromRegistry()
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegKey))
                return k == null ? null : k.GetValue("InstallLocation") as string;
        }

        public static void EnsureNotRunning(string dir)
        {
            string exe = Path.Combine(dir, AppExe);
            foreach (var p in Process.GetProcessesByName("Privora"))
            {
                try
                {
                    if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase))
                        throw new SetupException(3, "Feche o Privora antes de continuar.");
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
            }
        }

        private static void WriteRegistry(string dir)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RegKey))
            {
                k.SetValue("DisplayName", "Privora");
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", "Privora (projeto independente)");
                k.SetValue("InstallLocation", dir);
                k.SetValue("DisplayIcon", Path.Combine(dir, AppExe) + ",0");
                k.SetValue("UninstallString", "\"" + Path.Combine(dir, UninstallExe) + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + Path.Combine(dir, UninstallExe) + "\" /uninstall /silent");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                long kb = Directory.GetFiles(dir).Sum(f => new FileInfo(f).Length) / 1024;
                k.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            }
        }

        /// <summary>Removes a Privora.lnk only if it points to this installation (never someone else's shortcut).</summary>
        private static void DeleteShortcutIfOurs(string lnk, string exe)
        {
            if (!File.Exists(lnk)) return;
            string target = null;
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return;
            object shell = Activator.CreateInstance(t);
            try
            {
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                target = sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string;
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(sc);
            }
            catch (Exception) { }
            finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
            if (target != null && string.Equals(Path.GetFullPath(target), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase)) TryDeleteFile(lnk);
        }

        private static bool CreateShortcut(string lnk, string target, string workDir)
        {
            bool existed = File.Exists(lnk);
            Directory.CreateDirectory(Path.GetDirectoryName(lnk));
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return false;
            object shell = Activator.CreateInstance(t);
            try
            {
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Privora — proteção e resposta a incidentes" });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(sc);
            }
            finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
            return !existed;
        }

        /// <summary>Uninstall.exe cannot delete itself: relaunch a temp copy that waits for this process to exit.</summary>
        public static void RelaunchFromTemp(string[] args)
        {
            string self = Assembly.GetExecutingAssembly().Location;
            string temp = Path.Combine(Path.GetTempPath(), "privora-uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(self, temp);
            var sb = new StringBuilder();
            foreach (var a in args) sb.Append('"').Append(a.Replace("\"", "")).Append("\" ");
            sb.Append("\"/fromtemp:").Append(Process.GetCurrentProcess().Id).Append("\" ");
            sb.Append("\"/dir:").Append(Path.GetDirectoryName(self)).Append('"');
            Process.Start(new ProcessStartInfo(temp, sb.ToString()) { UseShellExecute = false });
        }

        public static void WaitForParent(int pid)
        {
            try { var p = Process.GetProcessById(pid); p.WaitForExit(15000); }
            catch (ArgumentException) { }
            Thread.Sleep(300);
        }

        /// <summary>Deletes the temporary uninstaller copy shortly after it exits.</summary>
        public static void ScheduleSelfDelete()
        {
            string self = Assembly.GetExecutingAssembly().Location;
            if (!self.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) return;
            var psi = new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 > nul & del /f /q \"" + self + "\"")
            { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden };
            try { Process.Start(psi); } catch (Exception) { }
        }

        public static string ReadPayloadText(string name)
        {
            using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadName))
            using (var zip = new ZipArchive(payload, ZipArchiveMode.Read))
            {
                var e = zip.GetEntry(name);
                if (e == null) return "";
                using (var r = new StreamReader(e.Open(), Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        private static void TryDeleteFile(string f) { try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        private static void TryDeleteEmptyDir(string d) { try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
