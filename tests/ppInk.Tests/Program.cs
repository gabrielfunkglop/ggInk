using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace gInk.Tests
{
    /// <summary>Minimal test runner: every public static void method of Tests is a test.</summary>
    static class Program
    {
        static int Main()
        {
            // ppInk.exe and its dependencies live in the ppInk folder, next to the repository's tests folder
            string ppinkDir = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\ppInk"));
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string f = Path.Combine(ppinkDir, new AssemblyName(e.Name).Name);
                foreach (string ext in new[] { ".dll", ".exe" })
                    if (File.Exists(f + ext))
                        return Assembly.LoadFrom(f + ext);
                return null;
            };
            return Run();
        }

        static int Run()
        {
            int failed = 0, passed = 0;
            foreach (MethodInfo m in typeof(Tests).GetMethods(BindingFlags.Public | BindingFlags.Static).OrderBy(x => x.Name))
            {
                try
                {
                    m.Invoke(null, null);
                    passed++;
                    Console.WriteLine("  ok   " + m.Name);
                }
                catch (TargetInvocationException ex)
                {
                    failed++;
                    Console.WriteLine("  FAIL " + m.Name + ": " + ex.InnerException.Message);
                }
            }
            Console.WriteLine(string.Format("{0} passed, {1} failed", passed, failed));
            return failed == 0 ? 0 : 1;
        }
    }

    static class Assert
    {
        public static void Equal<T>(T expected, T actual, string what = "")
        {
            if (!Equals(expected, actual))
                throw new Exception(string.Format("{0} expected <{1}> but was <{2}>", what, expected, actual));
        }
        public static void True(bool b, string what) { if (!b) throw new Exception(what); }
    }
}
