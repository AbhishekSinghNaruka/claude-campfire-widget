using System;
using System.Linq;
using System.Reflection;

namespace Campfire.Tests
{
    /// <summary>
    /// Runs every public static method without parameters in classes whose name ends in "Tests".
    /// A new feature adds its own test file and never needs to change this one.
    /// </summary>
    public static class TestRunner
    {
        public static string SamplesFolder { get; private set; }

        [STAThread]
        public static int Main(string[] args)
        {
            SamplesFolder = args.Length > 0 ? args[0] : "samples";
            int passed = 0, failed = 0;
            var classes = Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => t.IsClass && t.Name.EndsWith("Tests")).OrderBy(t => t.Name);
            foreach (Type c in classes)
            {
                var methods = c.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Where(m => m.GetParameters().Length == 0 && m.ReturnType == typeof(void));
                foreach (MethodInfo m in methods)
                {
                    try
                    {
                        m.Invoke(null, null);
                        passed++;
                    }
                    catch (TargetInvocationException e)
                    {
                        failed++;
                        Console.WriteLine("FAIL {0}.{1}: {2}", c.Name, m.Name, e.InnerException.Message);
                    }
                }
            }
            Console.WriteLine("{0} passed, {1} failed", passed, failed);
            return failed == 0 && passed > 0 ? 0 : 1;
        }
    }

    public static class Check
    {
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!object.Equals(expected, actual))
                throw new Exception(string.Format("{0}: expected <{1}>, got <{2}>", what, expected, actual));
        }

        public static void True(bool condition, string what)
        {
            if (!condition) throw new Exception(what);
        }
    }
}
