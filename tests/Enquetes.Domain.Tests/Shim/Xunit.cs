// Mini-implémentation hors ligne du sous-ensemble d'xUnit utilisé par ces tests.
// Utilisée uniquement avec -p:UseXunitShim=true (aucun accès à nuget.org).
using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Xunit
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class FactAttribute : Attribute { }

    public sealed class XunitException : Exception { public XunitException(string m) : base(m) { } }

    public static class Assert
    {
        static XunitException Fail(string m) => new XunitException(m);
        public static void Equal<T>(T expected, T actual)
        {
            // Comme xUnit : les collections (hors chaînes) sont comparées élément par élément.
            if (expected is IEnumerable ee && actual is IEnumerable ea && !(expected is string))
            {
                var le = ee.Cast<object>().ToList(); var la = ea.Cast<object>().ToList();
                if (!le.SequenceEqual(la)) throw Fail($"Equal: attendu [{string.Join(", ", le)}], obtenu [{string.Join(", ", la)}]");
                return;
            }
            if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw Fail($"Equal: attendu <{expected}>, obtenu <{actual}>");
        }
        public static void NotEqual<T>(T expected, T actual)
        { if (EqualityComparer<T>.Default.Equals(expected, actual)) throw Fail($"NotEqual: les deux valent <{actual}>"); }
        public static void Same(object expected, object actual) { if (!ReferenceEquals(expected, actual)) throw Fail("Same: références différentes"); }
        public static void True(bool c) { if (!c) throw Fail("True: obtenu false"); }
        public static void False(bool c) { if (c) throw Fail("False: obtenu true"); }
        public static void Null(object o) { if (o != null) throw Fail($"Null: obtenu <{o}>"); }
        public static void NotNull(object o) { if (o == null) throw Fail("NotNull: obtenu null"); }
        public static void Empty(IEnumerable e) { foreach (var x in e) throw Fail($"Empty: contient <{x}>"); }
        public static void NotEmpty(IEnumerable e) { foreach (var _ in e) return; throw Fail("NotEmpty: vide"); }
        public static T Single<T>(IEnumerable<T> e)
        { var l = e.ToList(); if (l.Count != 1) throw Fail($"Single: {l.Count} éléments"); return l[0]; }
        public static void Single(IEnumerable e)
        { int n = 0; foreach (var _ in e) n++; if (n != 1) throw Fail($"Single: {n} éléments"); }
        public static void Contains(string expectedSubstring, string actual)
        { if (actual == null || !actual.Contains(expectedSubstring)) throw Fail($"Contains: «{expectedSubstring}» absent de «{actual}»"); }
        public static void Contains<T>(T expected, IEnumerable<T> collection)
        { if (!collection.Contains(expected)) throw Fail($"Contains: <{expected}> absent de [{string.Join(" | ", collection)}]"); }
        public static void Contains<T>(IEnumerable<T> collection, Predicate<T> filter)
        { if (!collection.Any(x => filter(x))) throw Fail($"Contains: aucun élément ne correspond dans [{string.Join(" | ", collection)}]"); }
        public static void DoesNotContain(string s, string actual)
        { if (actual != null && actual.Contains(s)) throw Fail($"DoesNotContain: «{s}» présent"); }
        public static void Matches(string pattern, string actual)
        { if (actual == null || !Regex.IsMatch(actual, pattern)) throw Fail($"Matches: «{actual}» ne correspond pas à {pattern}"); }
        public static void EndsWith(string suffix, string actual)
        { if (actual == null || !actual.EndsWith(suffix, StringComparison.Ordinal)) throw Fail($"EndsWith: «{actual}»"); }
        public static void StartsWith(string prefix, string actual)
        { if (actual == null || !actual.StartsWith(prefix, StringComparison.Ordinal)) throw Fail($"StartsWith: «{actual}»"); }
        public static T Throws<T>(Action a) where T : Exception
        {
            try { a(); }
            catch (T ex) when (ex.GetType() == typeof(T)) { return ex; }
            catch (Exception ex) { throw Fail($"Throws: attendu {typeof(T).Name}, obtenu {ex.GetType().Name}: {ex.Message}"); }
            throw Fail($"Throws: attendu {typeof(T).Name}, aucune exception");
        }
    }
}

namespace Enquetes.Domain.Tests.Shim
{
    public static class Program
    {
        // Usage : dotnet run -- [filtre]   (filtre : sous-chaînes séparées par '|', comme FullyQualifiedName~)
        public static int Main(string[] args)
        {
            var filters = args.Length > 0 ? args[0].Split('|', StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
            int passed = 0, failed = 0;
            foreach (var type in typeof(Program).Assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract))
            foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.GetCustomAttribute<Xunit.FactAttribute>() != null))
            {
                var name = $"{type.FullName}.{m.Name}";
                if (filters.Length > 0 && !filters.Any(f => name.Contains(f))) continue;
                try
                {
                    var r = m.Invoke(Activator.CreateInstance(type), null);
                    if (r is System.Threading.Tasks.Task t) t.GetAwaiter().GetResult(); // tests asynchrones
                    passed++;
                }
                catch (Exception ex)
                {
                    var e = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                    failed++;
                    Console.WriteLine($"[ÉCHEC] {name}\n        {e.GetType().Name}: {e.Message}");
                }
            }
            Console.WriteLine($"Passed: {passed}, Failed: {failed}, Total: {passed + failed}");
            return failed == 0 && passed > 0 ? 0 : 1;
        }
    }
}
