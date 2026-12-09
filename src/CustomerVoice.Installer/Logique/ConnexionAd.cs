using CustomerVoice;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Text.RegularExpressions;

namespace CustomerVoice.Installer.Logique
{
    /// <summary>Identifiants Windows (NTLM / Kerberos) : accepte « DOMAINE\compte », « compte@domaine » ou « compte » + domaine.</summary>
    public static class Identifiants
    {
        public static NetworkCredential Construire(string domaine, string utilisateur, string motDePasse)
        {
            var u = (utilisateur ?? "").Trim();
            var d = (domaine ?? "").Trim();
            var i = u.IndexOf('\\');
            if (i > 0) { d = u.Substring(0, i); u = u.Substring(i + 1); }   // le préfixe saisi l'emporte
            else if (u.Contains("@")) d = "";                               // UPN : pas de domaine séparé
            return new NetworkCredential(u, motDePasse, d);
        }
    }

    /// <summary>
    /// Validation du certificat TLS du CRM : celle de Windows ; à défaut, uniquement le certificat dont l'utilisateur a
    /// approuvé explicitement l'empreinte (certificat d'une autorité interne non installée sur ce poste). Jamais « tout accepter ».
    /// </summary>
    public static class CertificatServeur
    {
        public static string Normaliser(string empreinte) { return new string((empreinte ?? "").Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant(); }

        public static bool Accepter(SslPolicyErrors erreurs, string empreinteVue, string empreinteApprouvee)
        {
            if (erreurs == SslPolicyErrors.None) return true;
            if ((erreurs & SslPolicyErrors.RemoteCertificateNotAvailable) != 0) return false;
            var a = Normaliser(empreinteApprouvee);
            return a.Length > 0 && a == Normaliser(empreinteVue);
        }
    }

    /// <summary>Messages d'erreur de connexion lisibles : cause réelle (exceptions internes, corps de la réponse) et conseil.</summary>
    public static class Diagnostic
    {
        public static string Message(Exception ex)
        {
            var causes = new List<string>();
            for (var e = ex; e != null; e = e.InnerException)
                if (!string.IsNullOrWhiteSpace(e.Message) && !causes.Contains(e.Message.Trim())) causes.Add(e.Message.Trim());
            var m = string.Join(" → ", causes);
            var web = Chaine(ex).OfType<WebException>().FirstOrDefault();
            var crm = ex as CrmException;
            if (web != null && (web.Status == WebExceptionStatus.TrustFailure || web.Status == WebExceptionStatus.SecureChannelFailure))
                m += "\nConseil : le certificat HTTPS du CRM n'est pas reconnu par ce poste (autorité interne). Installez l'autorité de certification de l'entreprise, ou approuvez ce certificat.";
            else if (web != null && web.Status == WebExceptionStatus.NameResolutionFailure)
                m += "\nConseil : nom de serveur introuvable depuis ce poste (DNS, VPN).";
            else if (crm != null && crm.Statut == 401)
                m += "\nConseil : vérifiez domaine, utilisateur et mot de passe (le compte doit être un utilisateur du CRM).";
            else if (crm != null && crm.Statut == 500)
                m += "\nConseil : vérifiez que l'URL contient le nom de l'organisation (https://serveur/Organisation).";
            return m;
        }

        static IEnumerable<Exception> Chaine(Exception ex) { for (var e = ex; e != null; e = e.InnerException) yield return e; }

        /// <summary>Message d'une réponse en erreur : « error.message » (JSON OData) ou titre et texte d'une page HTML.</summary>
        public static string Corps(int statut, string raison, string texte, IEnumerable<string> methodes = null)
        {
            var m = CorpsSeul(statut, raison, texte);
            var l = (methodes ?? Enumerable.Empty<string>()).Select(x => (x ?? "").Split(' ')[0]).Where(x => x.Length > 0).Distinct().ToList();
            if (statut != 401 || l.Count == 0) return m;
            m += "\nMéthodes acceptées par le serveur : " + string.Join(", ", l) + ".";
            if (!l.Any(x => x.Equals("NTLM", StringComparison.OrdinalIgnoreCase)))
                m += " NTLM n'est pas proposé : seul Kerberos est possible ; ce poste doit être dans le domaine et le nom du serveur doit avoir un SPN HTTP (sinon, essayez le mode « compte Windows courant » ou l'adresse interne du serveur).";
            return m;
        }

        static string CorpsSeul(int statut, string raison, string texte)
        {
            var t = (texte ?? "").Trim();
            if (t.StartsWith("{"))
            {
                try { var e = Json.Objet(t).O("error"); if (e != null && !string.IsNullOrEmpty(e.S("message"))) return e.S("message"); } catch (FormatException) { }
            }
            var defaut = statut + " " + raison;
            if (t.Length == 0) return defaut;
            var titre = Regex.Match(t, @"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline).Groups[1].Value;
            var corps = Regex.Replace(t, @"<(script|style|head)[^>]*>.*?</\1>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            corps = WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(corps, "<[^>]+>", " "), @"\s+", " ")).Trim();
            titre = WebUtility.HtmlDecode(titre).Trim();
            if (titre.Length > 0 && corps.StartsWith(titre)) corps = corps.Substring(titre.Length).Trim();
            var detail = (titre.Length > 0 ? titre + " — " : "") + corps;
            if (detail.Length > 400) detail = detail.Substring(0, 400) + "…";
            return defaut + (detail.Length > 0 ? " : " + detail : "");
        }
    }

    public sealed class InstanceCrm
    {
        public string Nom { get; set; }
        public string Libelle { get; set; }
        public string Url { get; set; }
        public string Version { get; set; }
        public override string ToString() { return Libelle + " (" + Nom + ")"; }
    }

    /// <summary>Découverte des organisations (Web API de découverte, on-prem 9.x) quand l'URL ne nomme pas l'organisation.</summary>
    public static class Decouverte
    {
        public static bool SansOrganisation(string url)
        {
            Uri u;
            if (!Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out u)) return false;
            if (u.Host.EndsWith(".dynamics.com", StringComparison.OrdinalIgnoreCase)) return false;
            return u.AbsolutePath.Trim('/').Length == 0;
        }

        public static string Adresse(string url) { return (url ?? "").Trim().TrimEnd('/') + "/api/discovery/v9.0/Instances"; }

        public static IReadOnlyList<InstanceCrm> Analyser(string json)
        {
            var l = Json.Objet(json).A("value") ?? new List<object>();
            return l.OfType<Dictionary<string, object>>()
                .Select(o => new InstanceCrm { Nom = o.S("UniqueName"), Libelle = o.S("FriendlyName") ?? o.S("UniqueName"), Url = (o.S("Url") ?? "").TrimEnd('/'), Version = o.S("Version") })
                .Where(i => !string.IsNullOrEmpty(i.Url)).ToList();
        }
    }
}
