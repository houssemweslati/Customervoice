using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using CustomerVoice;

namespace CustomerVoice.Installer.Logique
{
    public sealed class OptionsPortail
    {
        public string Dossier { get; set; } = @"C:\inetpub\CustomerVoice.Portal";
        public string NomSite { get; set; } = "CustomerVoice.Portal";
        public string NomPool { get; set; } = "CustomerVoice.Portal";
        /// <summary>Nom d'hôte public (ex. enquetes.exemple.tn) : liaison HTTPS avec SNI.</summary>
        public string Hote { get; set; }
        public int Port { get; set; } = 443;
        /// <summary>Empreinte du certificat TLS (magasin Ordinateur local › Personnel).</summary>
        public string Certificat { get; set; }
        /// <summary>Chaîne CrmServiceClient du portail (chiffrée dans le Web.config après installation).</summary>
        public string ChaineConnexion { get; set; }
    }

    public sealed class Commande
    {
        public Commande(string exe, string arguments, string description, bool toleree = false) { Exe = exe; Arguments = arguments; Description = description; Toleree = toleree; }
        public string Exe { get; }
        public string Arguments { get; }
        public string Description { get; }
        /// <summary>Un échec n'arrête pas l'installation (élément déjà présent).</summary>
        public bool Toleree { get; }
        public override string ToString() { return Exe + " " + Arguments; }
    }

    /// <summary>Installation du portail MVC dans IIS sur le serveur où tourne l'installateur (droits administrateur requis).</summary>
    public static class PortailIis
    {
        const string AppCmd = @"%windir%\system32\inetsrv\appcmd.exe";
        const string RegIis = @"%windir%\Microsoft.NET\Framework64\v4.0.30319\aspnet_regiis.exe";

        static string Q(string s) { return "\"" + (s ?? "").Replace("\"", "") + "\""; }

        public static IReadOnlyList<string> Erreurs(OptionsPortail o)
        {
            var e = new List<string>();
            if (string.IsNullOrWhiteSpace(o.Dossier) || o.Dossier.IndexOfAny(new[] { '"', '<', '>', '|' }) >= 0) e.Add("Dossier d'installation invalide.");
            if (string.IsNullOrWhiteSpace(o.NomSite) || !o.NomSite.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_')) e.Add("Nom de site : lettres, chiffres, point, tiret.");
            if (string.IsNullOrWhiteSpace(o.Hote) || !o.Hote.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '-')) e.Add("Nom d'hôte public invalide (ex. enquetes.exemple.tn).");
            if (o.Port < 1 || o.Port > 65535) e.Add("Port invalide.");
            var empreinte = new string((o.Certificat ?? "").Where(Uri.IsHexDigit).ToArray());
            if (empreinte.Length != 40) e.Add("Empreinte du certificat : 40 caractères hexadécimaux.");
            if (string.IsNullOrWhiteSpace(o.ChaineConnexion) || o.ChaineConnexion.IndexOf("Url=", StringComparison.OrdinalIgnoreCase) < 0) e.Add("Chaîne de connexion du portail incomplète (Url=… obligatoire).");
            return e;
        }

        /// <summary>Commandes à exécuter après la copie des fichiers, dans l'ordre.</summary>
        public static IReadOnlyList<Commande> Commandes(OptionsPortail o)
        {
            var empreinte = new string((o.Certificat ?? "").Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
            var liaison = "*:" + o.Port + ":" + o.Hote;
            return new[]
            {
                new Commande(AppCmd, "add apppool /name:" + Q(o.NomPool) + " /managedRuntimeVersion:v4.0 /managedPipelineMode:Integrated", "pool d'applications", toleree: true),
                new Commande(AppCmd, "set apppool /apppool.name:" + Q(o.NomPool) + " /startMode:AlwaysRunning /processModel.idleTimeout:00:00:00 /recycling.periodicRestart.time:00:00:00", "pool toujours démarré (tâches de fond)"),
                new Commande(AppCmd, "add site /name:" + Q(o.NomSite) + " /physicalPath:" + Q(o.Dossier) + " /bindings:https/" + liaison, "site HTTPS", toleree: true),
                new Commande(AppCmd, "set site /site.name:" + Q(o.NomSite) + " /[path='/'].applicationPool:" + Q(o.NomPool) + " /[path='/'].preloadEnabled:true", "site rattaché au pool, préchargement"),
                new Commande(AppCmd, "set site /site.name:" + Q(o.NomSite) + " /bindings.[protocol='https',bindingInformation='" + liaison + "'].sslFlags:1", "SNI"),
                new Commande("netsh", "http add sslcert hostnameport=" + o.Hote + ":" + o.Port + " certhash=" + empreinte + " certstorename=MY appid={4dc3e181-e14b-4a21-b022-59fc669b0914}", "certificat TLS", toleree: true),
                new Commande("icacls", Q(o.Dossier + @"\App_Data") + " /grant " + Q(@"IIS AppPool\" + o.NomPool) + ":(OI)(CI)M", "droits du pool sur App_Data (file locale)"),
                new Commande(RegIis, "-pef \"connectionStrings\" " + Q(o.Dossier), "chiffrement de la chaîne de connexion"),
                new Commande(AppCmd, "start site /site.name:" + Q(o.NomSite), "démarrage du site", toleree: true),
            };
        }

        /// <summary>Écrit la chaîne de connexion du portail dans le Web.config (chiffré ensuite par aspnet_regiis).</summary>
        public static string MettreAJourWebConfig(string webConfig, string chaine)
        {
            var doc = XDocument.Parse(webConfig);
            var cs = doc.Root.Element("connectionStrings");
            if (cs == null)
            {
                if (doc.Root.Element("connectionStrings") == null && doc.Root.Elements().Any(e => e.Name.LocalName == "connectionStrings")) throw new InvalidOperationException("Chaîne de connexion déjà chiffrée : la déchiffrer d'abord (aspnet_regiis -pdf).");
                cs = new XElement("connectionStrings"); doc.Root.AddFirst(cs);
            }
            if (cs.Element("EncryptedData") != null) throw new InvalidOperationException("Chaîne de connexion déjà chiffrée : la déchiffrer d'abord (aspnet_regiis -pdf).");
            cs.Elements("add").Where(e => (string)e.Attribute("name") == "CustomerVoice.Crm").Remove();
            cs.Add(new XElement("add", new XAttribute("name", "CustomerVoice.Crm"), new XAttribute("connectionString", chaine)));
            return doc.Declaration + doc.ToString();
        }

        /// <summary>Modèle de chaîne CrmServiceClient pour le compte du portail, sans secret (à compléter).</summary>
        public static string ModeleChaine(ProfilConnexion p, string compteService)
        {
            var url = p.UrlOrganisation;
            if (url.IndexOf(".dynamics.com", StringComparison.OrdinalIgnoreCase) >= 0)
                return "AuthType=ClientSecret;Url=" + url + ";ClientId=" + (compteService ?? "") + ";ClientSecret=…;RequireNewInstance=true";
            var compte = compteService ?? "";
            var dom = compte.Contains("\\") ? compte.Substring(0, compte.IndexOf('\\')) : "";
            var user = compte.Contains("\\") ? compte.Substring(compte.IndexOf('\\') + 1) : compte;
            var type = p.Mode == ModeConnexion.Ifd ? "IFD" : "AD";
            return "AuthType=" + type + ";Url=" + url + ";Domain=" + dom + ";Username=" + user + ";Password=…;RequireNewInstance=true";
        }

        /// <summary>Fichiers à copier : tout, sauf Web.config s'il existe déjà (sa chaîne est mise à jour à part) et App_Data.</summary>
        public static bool ACopier(string relatif, bool webConfigExiste)
        {
            var r = relatif.Replace('\\', '/').TrimStart('/');
            if (r.StartsWith("App_Data/", StringComparison.OrdinalIgnoreCase)) return false;
            if (webConfigExiste && string.Equals(r, "Web.config", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }
    }
}
