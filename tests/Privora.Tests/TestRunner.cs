using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Privora.Tests
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    public sealed class AssertionException : Exception { public AssertionException(string m) : base(m) { } }

    public static class Assert
    {
        public static void True(bool cond, string msg) { if (!cond) throw new AssertionException(msg); }
        public static void False(bool cond, string msg) { if (cond) throw new AssertionException(msg); }
        public static void Equal<T>(T expected, T actual, string msg)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new AssertionException(msg + " (esperado: " + expected + ", obtido: " + actual + ")");
        }
        public static T Throws<T>(Action a, string msg) where T : Exception
        {
            try { a(); }
            catch (T ex) { return ex; }
            catch (Exception ex) { throw new AssertionException(msg + " (exceção diferente: " + ex.GetType().Name + ")"); }
            throw new AssertionException(msg + " (nenhuma exceção)");
        }
    }

    /// <summary>Creates and cleans an isolated temporary directory for one test.</summary>
    public sealed class TempDir : IDisposable
    {
        public readonly string Path;
        public TempDir()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "privora-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }
        public string File(string name) { return System.IO.Path.Combine(Path, name); }
        public void Dispose() { try { Directory.Delete(Path, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string filter = args.Length > 0 ? args[0] : null;
            var tests = typeof(Program).Assembly.GetTypes()
                .SelectMany(delegate(Type t) { return t.GetMethods(BindingFlags.Public | BindingFlags.Static); })
                .Where(delegate(MethodInfo m) { return m.GetCustomAttributes(typeof(TestAttribute), false).Length > 0; })
                .OrderBy(delegate(MethodInfo m) { return m.DeclaringType.Name + "." + m.Name; })
                .ToList();
            int pass = 0, fail = 0;
            var total = Stopwatch.StartNew();
            foreach (var m in tests)
            {
                string name = m.DeclaringType.Name + "." + m.Name;
                if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var sw = Stopwatch.StartNew();
                try
                {
                    m.Invoke(null, null);
                    pass++;
                    Console.WriteLine("PASS  " + name + "  (" + sw.ElapsedMilliseconds + " ms)");
                }
                catch (TargetInvocationException tie)
                {
                    fail++;
                    var ex = tie.InnerException;
                    Console.WriteLine("FAIL  " + name + "  -> " + ex.GetType().Name + ": " + ex.Message);
                    if (!(ex is AssertionException)) Console.WriteLine(ex.StackTrace);
                }
            }
            Console.WriteLine();
            Console.WriteLine("Resultado: " + pass + " passaram, " + fail + " falharam, " + (pass + fail) + " no total (" + total.ElapsedMilliseconds + " ms)");
            return fail == 0 ? 0 : 1;
        }
    }
}
