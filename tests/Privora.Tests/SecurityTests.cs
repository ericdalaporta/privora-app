using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Privora.Core;

namespace Privora.Tests
{
    /// <summary>Etapa 6: optional password, encrypted backup and deadline reminders. Synthetic data and passwords only.</summary>
    public static class SecurityTests
    {
        private const int Fast = 2000; // test-only iteration count; the app uses PasswordCrypto.DefaultIterations
        private const string Pwd = "senha-sintetica-QW9";

        private static AppData Sample()
        {
            var d = new AppData();
            var inc = new Incident { Title = "Caso sintético ZPW", Platform = "Rede fictícia" };
            inc.Links.Add("https://exemplo.invalid/zpw");
            d.Incidents.Add(inc);
            return d;
        }

        [Test]
        public static void SealOpenRoundTripAndWrongPasswordFails()
        {
            using (var k = PasswordCrypto.NewKey(Pwd, Fast))
            {
                byte[] plain = Encoding.UTF8.GetBytes("conteúdo sintético");
                byte[] sealedBytes = PasswordCrypto.Seal(plain, k);
                Assert.False(Encoding.UTF8.GetString(sealedBytes).Contains("sintético"), "cifrado");
                Assert.True(PasswordCrypto.Open(sealedBytes, k).SequenceEqual(plain), "ida e volta");
                byte[] salt; int iter;
                Assert.True(PasswordCrypto.ReadHeader(sealedBytes, out salt, out iter) && iter == Fast && salt.SequenceEqual(k.Salt), "cabeçalho com sal e iterações");
                using (var wrong = PasswordCrypto.Derive("outra-senha-QW9", salt, iter))
                {
                    bool threw = false;
                    try { PasswordCrypto.Open(sealedBytes, wrong); } catch (CryptographicException) { threw = true; }
                    Assert.True(threw, "senha errada recusada");
                }
                Assert.False(PasswordCrypto.Seal(plain, k).SequenceEqual(sealedBytes), "vetor novo a cada gravação");
            }
        }

        [Test]
        public static void NativePbkdf2MatchesTheStandardAndTheManagedVersion()
        {
            // RFC 7914 / common PBKDF2-HMAC-SHA256 test vector: P="password", S="salt", c=1, dkLen=32
            byte[] v = Pbkdf2.Sha256("password", Encoding.ASCII.GetBytes("salt"), 1, 32);
            Assert.Equal("120fb6cffcf8b32c43e7225256c4f837a86548c92ccc35480805987cb70be17b", string.Concat(v.Select(b => b.ToString("x2"))), "vetor de referência");
            byte[] salt = Enumerable.Range(1, 16).Select(i => (byte)i).ToArray();
            byte[] native = Pbkdf2.Sha256("senha-sintética-çã-QW9", salt, 5000, 64);
            byte[] managed;
            using (var k = new Rfc2898DeriveBytes("senha-sintética-çã-QW9", salt, 5000, HashAlgorithmName.SHA256)) managed = k.GetBytes(64);
            Assert.True(native.SequenceEqual(managed), "mesmo resultado da versão gerenciada (acentos em UTF-8)");
            Assert.True(Pbkdf2.NativeAvailable, "CNG disponível neste Windows");
        }

        [Test]
        public static void TamperedCiphertextIsRejected()
        {
            using (var k = PasswordCrypto.NewKey(Pwd, Fast))
            {
                byte[] s = PasswordCrypto.Seal(Encoding.UTF8.GetBytes("x"), k);
                foreach (int pos in new[] { 10, s.Length - 40, s.Length - 1 })
                {
                    var copy = (byte[])s.Clone();
                    copy[pos] ^= 1;
                    bool threw = false;
                    try { PasswordCrypto.Open(copy, k); } catch (CryptographicException) { threw = true; }
                    Assert.True(threw, "adulteração na posição " + pos);
                }
            }
        }

        [Test]
        public static void WeakPasswordsAndAbsurdIterationsAreRefused()
        {
            Assert.True(PasswordCrypto.PasswordProblem("curta") != null, "curta demais");
            Assert.True(PasswordCrypto.PasswordProblem("        ") != null, "só espaços");
            Assert.True(PasswordCrypto.PasswordProblem(Pwd) == null, "aceitável");
            Assert.True(PasswordCrypto.DefaultIterations >= 600000, "padrão PBKDF2-SHA256 forte");
            byte[] fake = new byte[4 + 4 + 16 + 16 + 32 + 32];
            Encoding.ASCII.GetBytes("PWD2").CopyTo(fake, 0);
            BitConverter.GetBytes(int.MaxValue).CopyTo(fake, 4);
            byte[] salt; int iter;
            Assert.False(PasswordCrypto.ReadHeader(fake, out salt, out iter), "iterações absurdas recusadas antes de derivar");
            BitConverter.GetBytes(5000000).CopyTo(fake, 4);
            Assert.False(PasswordCrypto.ReadHeader(fake, out salt, out iter), "teto que não congela a interface");
            Assert.True(PasswordCrypto.MaxIterations <= 2000000, "teto baixo");
            Assert.True(PasswordCrypto.BackupPasswordProblem("senha-QW9") != null, "backup exige senha mais longa");
            Assert.True(PasswordCrypto.BackupPasswordProblem("backup-sintetico-QW9") == null, "backup com frase aceitável");
        }

        [Test]
        public static void EnvelopeV2UsesOneDerivationBlock()
        {
            // one 32-byte PBKDF2 output split by HMAC: the app does not pay for two blocks while an attacker tests one
            using (var k = PasswordCrypto.NewKey(Pwd, Fast))
                Assert.Equal("PWD2", Encoding.ASCII.GetString(PasswordCrypto.Seal(new byte[] { 1 }, k), 0, 4), "formato PWD2");
            byte[] salt = Enumerable.Range(1, 16).Select(i => (byte)i).ToArray();
            byte[] master = Pbkdf2.Sha256(Pwd, salt, Fast, 32);
            byte[] sealedBytes;
            using (var k = PasswordCrypto.Derive(Pwd, salt, Fast)) sealedBytes = PasswordCrypto.Seal(new byte[] { 7 }, k);
            byte[] macKey;
            using (var h = new HMACSHA256(master)) macKey = h.ComputeHash(Encoding.ASCII.GetBytes("Privora.PWD2.mac"));
            byte[] mac;
            using (var h = new HMACSHA256(macKey)) mac = h.ComputeHash(sealedBytes, 0, sealedBytes.Length - 32);
            Assert.True(mac.SequenceEqual(sealedBytes.Skip(sealedBytes.Length - 32)), "chave do MAC = HMAC(mestra, rótulo)");
        }

        [Test]
        public static void StoreWithPasswordNeedsItToOpen()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                store.Save(Sample());
                Assert.False(store.IsPasswordProtected, "sem senha por padrão");
                store.SetPassword(Sample(), Pwd, Fast);
                Assert.True(store.IsPasswordProtected && store.HasPassword, "protegido");
                string raw = Encoding.UTF8.GetString(File.ReadAllBytes(store.FilePath));
                Assert.True(raw.StartsWith("PRV2"), "formato com senha");

                var other = new SecureStore(t.Path);
                StoreErrorCode code = StoreErrorCode.IoFailure;
                try { other.Load(); } catch (StoreException ex) { code = ex.Code; }
                Assert.Equal(StoreErrorCode.PasswordRequired, code, "abrir sem senha pede a senha");
                code = StoreErrorCode.IoFailure;
                try { other.Unlock("senha-errada-QW9"); } catch (StoreException ex) { code = ex.Code; }
                Assert.Equal(StoreErrorCode.WrongPassword, code, "senha errada");
                var data = other.Unlock(Pwd);
                Assert.Equal("Caso sintético ZPW", data.Incidents[0].Title, "senha certa abre");

                data.Incidents[0].Title = "Alterado ZPW";
                other.Save(data); // keeps the password
                Assert.True(other.IsPasswordProtected, "continua com senha depois de salvar");
                Assert.Equal("Alterado ZPW", new SecureStore(t.Path).Unlock(Pwd).Incidents[0].Title, "gravado com a mesma senha");
            }
        }

        [Test]
        public static void PasswordCanBeChangedAndRemoved()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                store.SetPassword(Sample(), Pwd, Fast);
                store.SetPassword(Sample(), "nova-senha-sintetica-QW9", Fast);
                StoreErrorCode code = StoreErrorCode.IoFailure;
                try { new SecureStore(t.Path).Unlock(Pwd); } catch (StoreException ex) { code = ex.Code; }
                Assert.Equal(StoreErrorCode.WrongPassword, code, "senha antiga não abre mais");
                new SecureStore(t.Path).Unlock("nova-senha-sintetica-QW9");
                store.RemovePassword(Sample());
                Assert.False(store.IsPasswordProtected || store.HasPassword, "sem senha");
                Assert.Equal(1, new SecureStore(t.Path).Load().Incidents.Count, "abre sem senha");
            }
        }

        [Test]
        public static void CurrentPasswordIsCheckedBeforeChanges()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                Assert.False(store.CheckPassword(Pwd), "sem senha definida, nada confere");
                store.SetPassword(Sample(), Pwd, Fast);
                Assert.True(store.CheckPassword(Pwd), "senha atual confere");
                Assert.False(store.CheckPassword("senha-errada-QW9") || store.CheckPassword(null), "errada não confere");
            }
        }

        [Test]
        public static void FailedWipeKeepsThePassword()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                store.SetPassword(Sample(), Pwd, Fast);
                bool threw = false;
                using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    try { store.WipeAll(); } catch (IOException) { threw = true; }
                }
                Assert.True(threw, "apagar falhou com o arquivo bloqueado");
                Assert.True(store.HasPassword, "a senha continua");
                store.Save(Sample());
                Assert.True(store.IsPasswordProtected, "gravar depois da falha mantém o formato com senha");
            }
        }

        [Test]
        public static void ForgottenPasswordParksTheFileAndItCanBeRecovered()
        {
            using (var t = new TempDir())
            {
                new SecureStore(t.Path).SetPassword(Sample(), Pwd, Fast);
                var store = new SecureStore(t.Path);
                string parked = store.ParkForgotten();
                Assert.True(parked != null && File.Exists(parked) && !File.Exists(store.FilePath), "guardado à parte, não apagado");
                Assert.Equal(1, store.ParkedFiles().Count, "listado para recuperar");
                Assert.Equal(0, store.Load().Incidents.Count, "começa vazio");
                StoreErrorCode code = StoreErrorCode.IoFailure;
                try { store.OpenParked(parked, "senha-errada-QW9"); } catch (StoreException ex) { code = ex.Code; }
                Assert.Equal(StoreErrorCode.WrongPassword, code, "senha errada");
                Assert.Equal("Caso sintético ZPW", store.OpenParked(parked, Pwd).Incidents[0].Title, "recuperado com a senha");
                Assert.False(store.HasPassword, "recuperar não ativa a senha antiga");
                bool outside = false;
                try { store.DiscardParked(Path.Combine(Path.GetTempPath(), "x" + SecureStore.ParkedSuffix + "1")); } catch (ArgumentException) { outside = true; }
                Assert.True(outside, "só apaga arquivos guardados da própria pasta");
                store.DiscardParked(parked);
                Assert.Equal(0, store.ParkedFiles().Count, "apagado");
                store.Save(Sample());
                store.ParkForgotten();
                store.WipeAll();
                Assert.Equal(0, store.ParkedFiles().Count, "apagar tudo inclui os guardados");
            }
        }

        [Test]
        public static void WipeAllForgetsThePassword()
        {
            using (var t = new TempDir())
            {
                var store = new SecureStore(t.Path);
                store.SetPassword(Sample(), Pwd, Fast);
                store.WipeAll();
                Assert.False(store.HasPassword || File.Exists(store.FilePath), "dados e chave esquecidos");
            }
        }

        [Test]
        public static void BackupRoundTripNeedsItsOwnPassword()
        {
            byte[] bak = Backup.Export(Sample(), Pwd, Fast);
            Assert.False(Encoding.UTF8.GetString(bak).Contains("ZPW") || Encoding.Unicode.GetString(bak).Contains("ZPW"), "backup cifrado");
            var back = Backup.Import(bak, Pwd);
            Assert.Equal("Caso sintético ZPW", back.Incidents[0].Title, "restaurado");
            Assert.Equal("https://exemplo.invalid/zpw", back.Incidents[0].Links[0], "conteúdo completo");
            bool wrong = false;
            try { Backup.Import(bak, "outra-senha-QW9"); } catch (CryptographicException) { wrong = true; }
            Assert.True(wrong, "senha errada");
            bool notBackup = false;
            try { Backup.Import(Encoding.UTF8.GetBytes("qualquer coisa"), Pwd); } catch (InvalidDataException) { notBackup = true; }
            Assert.True(notBackup, "arquivo que não é backup");
            Assert.True(Backup.FileName(new DateTime(2026, 12, 12)) == "privora-backup-20261212.prvbak", "nome sem dados do caso");
        }

        [Test]
        public static void BackupLeavesFolderPathsOutUnlessAsked()
        {
            var d = Sample();
            var inc = d.Incidents[0];
            inc.Evidence.Add(new EvidenceRef { FileName = "a.jpg", FullPath = @"C:\Users\SintZ\fotos\a.jpg", Sha256 = "ab" });
            inc.Matches.Add(new MatchRecord { FileName = "b.jpg", FullPath = @"C:\Users\SintZ\b.jpg" });
            inc.Protection = new ProtectionProfile();
            inc.Protection.References.Add(new EvidenceRef { FileName = "r.jpg", FullPath = @"C:\Users\SintZ\r.jpg" });
            var b = Backup.Import(Backup.Export(d, Pwd, Fast), Pwd).Incidents[0];
            Assert.True(b.Evidence[0].FullPath == "" && b.Matches[0].FullPath == "" && b.Protection.References[0].FullPath == "", "sem pastas por padrão");
            Assert.Equal("a.jpg", b.Evidence[0].FileName, "o nome do arquivo fica");
            Assert.Equal(@"C:\Users\SintZ\fotos\a.jpg", d.Incidents[0].Evidence[0].FullPath, "os dados do app não mudam");
            var full = Backup.Import(Backup.Export(d, Pwd, Fast, true), Pwd).Incidents[0];
            Assert.Equal(@"C:\Users\SintZ\fotos\a.jpg", full.Evidence[0].FullPath, "com pastas quando pedido");
        }

        [Test]
        public static void RestoredBackupDropsNetworkAndDevicePaths()
        {
            foreach (var p in new[] { @"\\exemplo.invalid\s\a.jpg", @"\\?\UNC\exemplo.invalid\s\a.jpg", @"\\.\pipe\x", "//exemplo.invalid/a.jpg", @"C:a.jpg", @"C:\x\a.jpg:fluxo", @"\\?\C:\x\a.jpg" })
                Assert.Equal("", Backup.SafeLocalPath(p), "recusado: " + p);
            Assert.Equal(@"C:\x\a.jpg", Backup.SafeLocalPath(@"C:\x\a.jpg"), "caminho local fica");
            var d = Sample();
            d.Incidents[0].Evidence.Add(new EvidenceRef { FileName = "a.jpg", FullPath = @"\\exemplo.invalid\s\a.jpg" });
            var back = Backup.Import(Backup.Export(d, Pwd, Fast, true), Pwd);
            Assert.Equal("", back.Incidents[0].Evidence[0].FullPath, "caminho de rede neutralizado ao restaurar");
            Assert.True(Backup.MaxBytes > 0 && Backup.MaxBytes <= 64 * 1024 * 1024, "limite de tamanho antes de ler");
        }

        [Test]
        public static void BackupIsPortableAcrossAccountsBecauseItSkipsDpapi()
        {
            // the backup must open with the password alone: no DPAPI layer inside
            byte[] bak = Backup.Export(Sample(), Pwd, Fast);
            Assert.True(Encoding.ASCII.GetString(bak, 0, 6) == "PRVBK1", "formato próprio");
            byte[] inner = bak.Skip(6).ToArray();
            byte[] salt; int iter;
            Assert.True(PasswordCrypto.ReadHeader(inner, out salt, out iter), "envelope de senha direto, sem DPAPI");
        }

        [Test]
        public static void RestoreMergesWithoutDeletingAnything()
        {
            var target = Sample();
            var source = Sample();
            source.Incidents[0].Id = target.Incidents[0].Id; // same case
            source.Incidents[0].Title = "Versão do backup ZPW";
            source.Incidents.Add(new Incident { Title = "Outro caso ZPW" });
            var r = Backup.Merge(target, source);
            Assert.Equal(1, r.Added, "um caso novo");
            Assert.Equal(1, r.Skipped, "o existente fica como está");
            Assert.Equal(2, target.Incidents.Count, "nada apagado");
            Assert.Equal("Caso sintético ZPW", target.Incidents.First(i => i.Id == source.Incidents[0].Id).Title, "o atual não é sobrescrito");
        }

        [Test]
        public static void RemindersCountOnlyAndOncePerDay()
        {
            var d = new AppData();
            var inc = new Incident { Title = "Caso sintético ZPW", Status = IncidentStatus.Open };
            inc.Requests.Add(new RemovalRequest { Channel = "Canal ZPW", Status = RequestStatus.Submitted, DueOn = new DateTime(2026, 12, 1) });
            inc.Requests.Add(new RemovalRequest { Channel = "Canal ZPW", Status = RequestStatus.Submitted, DueOn = new DateTime(2026, 12, 12) });
            inc.Requests.Add(new RemovalRequest { Channel = "Canal ZPW", Status = RequestStatus.Submitted, DueOn = new DateTime(2026, 12, 15) });
            d.Incidents.Add(inc);
            var today = new DateTime(2026, 12, 12);
            var s = Reminders.Summary(d, today);
            Assert.True(s.Overdue == 1 && s.DueToday == 1 && s.Soon == 1, "contagens: " + s.Overdue + "/" + s.DueToday + "/" + s.Soon);
            string text = Reminders.Text(s);
            Assert.True(text.Contains("1 pedido com prazo vencido") && text.Contains("1 vence hoje"), "texto com contagens: " + text);
            Assert.False(text.Contains("ZPW"), "sem título de caso nem canal");
            Assert.True(Reminders.ShouldRemind(d, today), "lembra ao abrir");
            Reminders.MarkShown(d, today);
            Assert.False(Reminders.ShouldRemind(d, today), "uma vez por dia");
            Assert.True(Reminders.ShouldRemind(d, today.AddDays(1)), "no dia seguinte, de novo");
            d.Settings.RemindersOff = true;
            Assert.False(Reminders.ShouldRemind(d, today.AddDays(2)), "desligável");
            Assert.False(Reminders.ShouldRemind(new AppData(), today), "sem prazos, sem lembrete");
        }
    }
}
