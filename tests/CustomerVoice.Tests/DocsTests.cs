using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace CustomerVoice.Tests
{
    public class DocsTests
    {
        static string Racine()
        {
            var d = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "CustomerVoice.sln"))) d = d.Parent;
            return d?.FullName ?? throw new DirectoryNotFoundException("CustomerVoice.sln introuvable");
        }

        [Fact] public void Chaque_nom_de_Fields_cs_est_documente()
        {
            var root = Racine(); var fields = File.ReadAllText(Path.Combine(root, "src/CustomerVoice.Plugins/Crm/Fields.cs")); var doc = File.ReadAllText(Path.Combine(root, "docs/schema.md"));
            var manquants = Regex.Matches(fields, "\"(inet_[a-z_]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().Where(n => !n.EndsWith("id") || n == "inet_jetonhash").Where(n => !doc.Contains(n)).ToList();
            Assert.Empty(manquants);
        }
    }
}
