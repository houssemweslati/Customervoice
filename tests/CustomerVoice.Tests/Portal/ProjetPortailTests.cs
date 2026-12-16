using System.IO;
using System.Linq;
using Xunit;
namespace CustomerVoice.Tests.Portal;

/// <summary>Chaque fichier C# des dossiers de code doit être listé dans son projet (sinon Visual Studio peut l'ignorer).</summary>
public class ProjetPortailTests
{
    static string Racine()
    {
        var d = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "src", "CustomerVoice.Portal"))) d = d.Parent;
        return d!.FullName;
    }

    [Fact] public void Portail_Logique() { Verifier("CustomerVoice.Portal", "Logique"); }
    [Fact] public void Installateur_Logique() { Verifier("CustomerVoice.Installer", "Logique"); }
    [Fact] public void Installateur_Models() { Verifier("CustomerVoice.Installer", "Models"); }

    static void Verifier(string projetNom, string sousDossier)
    {
        var dossier = Path.Combine(Racine(), "src", projetNom);
        var projet = File.ReadAllText(Path.Combine(dossier, projetNom + ".csproj"));
        var manquants = Directory.GetFiles(Path.Combine(dossier, sousDossier), "*.cs")
            .Select(Path.GetFileName)
            .Where(f => !projet.Contains("<Compile Include=\"" + sousDossier + "\\" + f + "\""))
            .ToList();
        Assert.Equal("", string.Join(", ", manquants));
    }
}
