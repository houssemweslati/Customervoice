using CustomerVoice.Portal.Logique;
using Xunit;

namespace CustomerVoice.Tests.Portal;

/// <summary>Journal du portail dans App_Data : seule trace lisible des erreurs sur le serveur.</summary>
public class JournalPortailTests
{
    static string Dossier() => Path.Combine(Path.GetTempPath(), "journal-" + Guid.NewGuid().ToString("N"));

    [Fact] public void Une_ligne_horodatee_par_evenement_dans_le_fichier_du_jour()
    {
        var d = Dossier();
        var j = new JournalPortail(d, () => new DateTime(2026, 12, 16, 15, 40, 12, DateTimeKind.Local));
        j.Ecrire("ERREUR", "Connexion au CRM impossible");
        var lignes = File.ReadAllLines(Path.Combine(d, "portail-20261216.log"));
        Assert.Single(lignes);
        Assert.Equal("15:40:12 ERREUR Connexion au CRM impossible", lignes[0]);
    }

    [Fact] public void Les_secrets_ne_sont_jamais_ecrits()
    {
        var d = Dossier();
        var j = new JournalPortail(d, () => DateTime.Now);
        j.Ecrire("ERREUR", "AuthType=AD;Url=http://srv/Org;Username=admin;Password=S3cret!;RequireNewInstance=true");
        var texte = string.Join("\n", j.Dernieres(10));
        Assert.DoesNotContain("S3cret", texte);
        Assert.Contains("Password=***", texte);
    }

    [Fact] public void Messages_sur_plusieurs_lignes_ramenes_a_une_ligne()
    {
        var d = Dossier();
        var j = new JournalPortail(d, () => DateTime.Now);
        j.Ecrire("ERREUR", "ligne 1\r\nligne 2");
        Assert.Single(j.Dernieres(10));
        Assert.Contains("ligne 1 | ligne 2", j.Dernieres(10)[0]);
    }

    [Fact] public void Dernieres_lignes_du_jour_les_plus_recentes_en_dernier()
    {
        var d = Dossier();
        var j = new JournalPortail(d, () => DateTime.Now);
        for (var i = 1; i <= 5; i++) j.Ecrire("INFO", "m" + i);
        Assert.Equal("m3|m4|m5", string.Join("|", j.Dernieres(3).Select(l => l.Substring(l.LastIndexOf(' ') + 1))));
        Assert.Empty(new JournalPortail(Dossier(), () => DateTime.Now).Dernieres(3));
    }

    [Fact] public void Fichiers_de_plus_de_7_jours_supprimes()
    {
        var d = Dossier(); Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(d, "portail-20261201.log"), "vieux");
        File.WriteAllText(Path.Combine(d, "portail-20261212.log"), "recent");
        File.WriteAllText(Path.Combine(d, "autre.txt"), "pas a moi");
        new JournalPortail(d, () => new DateTime(2026, 12, 16, 9, 0, 0)).Ecrire("INFO", "x");
        Assert.False(File.Exists(Path.Combine(d, "portail-20261201.log")));
        Assert.True(File.Exists(Path.Combine(d, "portail-20261212.log")));
        Assert.True(File.Exists(Path.Combine(d, "autre.txt")));
    }

    [Fact] public void Dossier_inaccessible_ne_fait_jamais_echouer_la_requete()
    {
        var f = Path.GetTempFileName();   // un fichier à la place du dossier
        var j = new JournalPortail(f, () => DateTime.Now);
        j.Ecrire("ERREUR", "x");
        Assert.Empty(j.Dernieres(5));
    }

    [Fact] public void Exception_decrite_avec_ses_causes_et_sans_secret()
    {
        var e = new InvalidOperationException("Connexion au CRM impossible : Password=abc;Url=x", new TimeoutException("délai dépassé"));
        var d = JournalPortail.Decrire(e);
        Assert.Equal("InvalidOperationException : Connexion au CRM impossible : Password=***;Url=x => TimeoutException : délai dépassé", d);
    }
}
