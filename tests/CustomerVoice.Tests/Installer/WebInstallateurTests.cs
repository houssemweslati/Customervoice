using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CustomerVoice.Installer.Logique;
using Xunit;

namespace CustomerVoice.Tests.Installer
{
    public class WebInstallateurTests
    {
        [Fact] public void Paquet_lit_web_resources_et_signale_les_dll_absentes()
        {
            var d = Path.Combine(Path.GetTempPath(), "paquet-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(d, "webresources", "inet_", "enquetes"));
            File.WriteAllText(Path.Combine(d, "webresources", "inet_", "enquetes", "accueil.html"), "<html/>");
            File.WriteAllText(Path.Combine(d, "webresources", "LISEZMOI.md"), "ignoré");
            var p = Paquet.Lire(d);
            Assert.Equal("inet_/enquetes/accueil.html", p.WebResources.Single().Nom);
            Assert.Null(p.AssemblyPlugins);
            Assert.Contains("CustomerVoice.Plugins.dll absente", p.Description);
            Assert.Contains("1 web resource", p.Description);
        }

        [Fact] public void Paquet_absent_description_claire()
        {
            var p = Paquet.Lire(Path.Combine(Path.GetTempPath(), "nexiste-pas-" + Guid.NewGuid().ToString("N")));
            Assert.Empty(p.WebResources);
            Assert.Contains("introuvable", p.Description);
        }

        [Fact] public void Travail_journal_lu_par_tranches_et_fin_signalee()
        {
            var t = new Travail();
            var fin = new ManualResetEventSlim();
            t.Demarrer(async (j, ct) => { j.Report(new LigneJournal("info", "a")); j.Report(new LigneJournal("ok", "b")); await Task.Yield(); fin.Wait(2000); return new ResultatInstallation { Reussi = true }; });
            Assert.True(t.EnCours);
            Assert.Throws<InvalidOperationException>(() => t.Demarrer((j, ct) => Task.FromResult(new ResultatInstallation())));
            fin.Set();
            Assert.True(SpinWait.SpinUntil(() => t.Termine, 3000));
            Assert.True(t.Reussi);
            Assert.Equal(new[] { "a", "b" }, t.Lignes(0).Select(l => l.Texte));
            Assert.Equal(new[] { "b" }, t.Lignes(1).Select(l => l.Texte));
        }

        [Fact] public void Travail_exception_devient_erreur_lisible()
        {
            var t = new Travail();
            t.Demarrer((j, ct) => throw new InvalidOperationException("boum Password=S3cret"));
            Assert.True(SpinWait.SpinUntil(() => t.Termine, 3000));
            Assert.False(t.Reussi);
            Assert.Contains("boum", t.Erreur);
            Assert.DoesNotContain("S3cret", t.Erreur);
        }

        [Fact] public void Script_portail_demande_le_mot_de_passe_et_ne_l_ecrit_jamais()
        {
            var o = new OptionsPortail { Hote = "enquetes.meditel.int", Certificat = new string('A', 40), ChaineConnexion = "AuthType=AD;Url=https://crm/Org;Domain=MEDITEL;Username=svc;Password=…;RequireNewInstance=true" };
            var s = PortailIis.ScriptPowerShell(o);
            Assert.Contains("Read-Host", s);
            Assert.Contains("-AsSecureString", s);
            Assert.Contains("appcmd.exe", s);
            Assert.Contains("aspnet_regiis.exe", s);
            Assert.Contains("#Requires -RunAsAdministrator", s);
            Assert.DoesNotContain("Password=…", s);
            Assert.Contains("'AuthType=AD;Url=https://crm/Org;Domain=MEDITEL;Username=svc;RequireNewInstance=true'", s);
        }
    }
}
