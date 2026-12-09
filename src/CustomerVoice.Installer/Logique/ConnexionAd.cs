using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Text.RegularExpressions;

namespace CustomerVoice.Installer.Logique
{
    /// <summary>
    /// Validation du certificat TLS du CRM : celle de Windows ; à défaut, uniquement le certificat dont l'utilisateur a
    /// approuvé explicitement l'empreinte (certificat d'une autorité interne non installée sur ce serveur). Jamais « tout accepter ».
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

    /// <summary>Messages d'erreur de connexion lisibles : causes réelles (exceptions internes), secrets masqués, conseil.</summary>
    public static class Diagnostic
    {
        public static string Masquer(string texte)
        {
            return Regex.Replace(texte ?? "", @"(?i)\b(Password|ClientSecret|Secret|Pwd)\s*=[^;]*", "$1=***");
        }

        public static string Message(Exception ex)
        {
            var causes = new List<string>();
            for (var e = ex; e != null; e = e.InnerException)
                if (!string.IsNullOrWhiteSpace(e.Message) && !causes.Contains(e.Message.Trim())) causes.Add(e.Message.Trim());
            var m = Masquer(string.Join(" → ", causes));
            var web = Chaine(ex).OfType<WebException>().FirstOrDefault();
            if ((web != null && (web.Status == WebExceptionStatus.TrustFailure || web.Status == WebExceptionStatus.SecureChannelFailure)) || Contient(m, "trust relationship"))
                m += "\nConseil : le certificat HTTPS du CRM n'est pas reconnu par ce serveur (autorité interne). Installez l'autorité de certification de l'entreprise, ou approuvez ce certificat.";
            else if ((web != null && web.Status == WebExceptionStatus.NameResolutionFailure) || Contient(m, "could not be resolved"))
                m += "\nConseil : nom de serveur introuvable depuis ce serveur (DNS).";
            else if (Contient(m, "401") || Contient(m, "unauthorized") || Contient(m, "authentication") || Contient(m, "Unable to Login"))
                m += "\nConseil : vérifiez domaine, utilisateur et mot de passe (le compte doit être un utilisateur actif du CRM), et l'URL de l'organisation.";
            return m;
        }

        static bool Contient(string s, string x) { return s.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0; }
        static IEnumerable<Exception> Chaine(Exception ex) { for (var e = ex; e != null; e = e.InnerException) yield return e; }
    }
}
