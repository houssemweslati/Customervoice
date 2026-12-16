using CustomerVoice;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CustomerVoice.Installer.Logique
{
    public enum ModeConnexion
    {
        /// <summary>On-prem AD : compte Windows du processus (pool IIS de l'installateur).</summary>
        AdUtilisateurCourant,
        /// <summary>On-prem AD : domaine, utilisateur et mot de passe (comme AuthType=AD de CrmServiceClient).</summary>
        AdIdentifiants,
        /// <summary>Online : utilisateur et mot de passe (sans MFA), application publique de Microsoft.</summary>
        OAuth,
        /// <summary>Online : application Entra ID et secret client.</summary>
        SecretClient,
        /// <summary>Online : application Entra ID et certificat (magasin Windows).</summary>
        Certificat,
    }

    /// <summary>Profil de connexion. Les secrets ne sont jamais journalisés ; sur disque ils sont protégés (DPAPI).</summary>
/// <summary>Forme du login AD. Windows : compte seul + domaine (CRM en authentification Windows).
    /// Complet : DOMAINE\\compte (CRM en authentification par revendications, ADFS, qui refuse un compte sans domaine : ID3242).
    /// Un CRM peut accepter les deux : l'installateur essaie la forme annoncée par le serveur, puis l'autre.</summary>
    public enum FormeLogin { Complet, Windows }

        public sealed class ProfilConnexion
    {
        public string Nom { get; set; } = "";
        public ModeConnexion Mode { get; set; }
        public string Url { get; set; } = "";
        public string Domaine { get; set; }
        /// <summary>Forme du login AD qui a marché (retenue pour la chaîne du portail).</summary>
        public FormeLogin Forme { get; set; }

        /// <summary>Forme annoncée par le CRM dans le WSDL de Organization.svc ; null si inconnue.</summary>
        public static FormeLogin? FormeDepuisWsdl(string wsdl)
        {
            if (string.IsNullOrEmpty(wsdl)) return null;
            if (wsdl.IndexOf(">Federation<", StringComparison.OrdinalIgnoreCase) >= 0) return FormeLogin.Complet;
            if (wsdl.IndexOf(">ActiveDirectory<", StringComparison.OrdinalIgnoreCase) >= 0) return FormeLogin.Windows;
            return null;
        }

        /// <summary>Formes à essayer : seulement celle annoncée par le CRM ; les deux (Windows d'abord) s'il n'annonce rien.
        /// Chaque tentative refusée compte pour le verrouillage du compte AD : pas d'essai inutile.</summary>
        public static IReadOnlyList<FormeLogin> Essais(FormeLogin? detectee)
        {
            return detectee.HasValue ? new[] { detectee.Value } : new[] { FormeLogin.Windows, FormeLogin.Complet };
        }
        public string Utilisateur { get; set; }
        public string MotDePasse { get; set; }
        /// <summary>Identifiant d'application Entra ID. Vide en OAuth : application publique de Microsoft.</summary>
        public string ClientId { get; set; }
        public string SecretClient { get; set; }
        /// <summary>Entra : locataire (domaine ou GUID), facultatif avec CrmServiceClient.</summary>
        public string Autorite { get; set; }
        public string Empreinte { get; set; }
        public bool MarqueProduction { get; set; }
        /// <summary>Empreinte du certificat HTTPS du CRM approuvée explicitement (autorité interne non reconnue par ce poste).</summary>
        public string CertificatApprouve { get; set; }

        /// <summary>Application publique utilisée par les exemples Microsoft pour Dynamics 365.</summary>
        public const string ClientPublic = "51f81489-12ee-4a9e-aaae-a2591f45987d";

        public string UrlOrganisation { get { return (Url ?? "").Trim().TrimEnd('/'); } }

        /// <summary>Description sûre pour le journal : jamais de mot de passe ni de secret.</summary>
        public string Masque()
        {
            var p = new List<string> { "Mode=" + Mode, "Url=" + UrlOrganisation };
            if (!string.IsNullOrEmpty(Domaine)) p.Add("Domaine=" + Domaine);
            if (!string.IsNullOrEmpty(Utilisateur)) p.Add("Utilisateur=" + Utilisateur);
            if (!string.IsNullOrEmpty(MotDePasse)) p.Add("MotDePasse=****");
            if (!string.IsNullOrEmpty(ClientId)) p.Add("ClientId=" + ClientId);
            if (!string.IsNullOrEmpty(SecretClient)) p.Add("SecretClient=****");
            if (!string.IsNullOrEmpty(Autorite)) p.Add("Autorite=" + Autorite);
            if (!string.IsNullOrEmpty(Empreinte)) p.Add("Certificat=" + Empreinte);
            return string.Join(" ; ", p);
        }

        /// <summary>Chaîne de connexion CrmServiceClient (même forme que CrmFactory) ; valeurs échappées (« ; », « = », guillemets).</summary>
        public string Chaine()
        {
            var b = new System.Data.Common.DbConnectionStringBuilder();
            switch (Mode)
            {
                case ModeConnexion.AdUtilisateurCourant:
                    b["AuthType"] = "AD"; b["Url"] = UrlOrganisation; break;
                case ModeConnexion.AdIdentifiants:
                    // Comme Synchro2CRM : le login part complet (DOMAINE\compte). Un serveur en authentification par
                    // revendications (ADFS) refuse un compte sans domaine (ID3242).
                    var u = (Utilisateur ?? "").Trim(); var d = (Domaine ?? "").Trim();
                    var i = u.IndexOf('\\');
                    if (i > 0 && d.Length == 0) d = u.Substring(0, i);
                    else if (i < 0 && !u.Contains("@") && d.Length > 0) u = d + "\\" + u;
                    if (Forme == FormeLogin.Windows && u.IndexOf('\\') > 0) u = u.Substring(u.IndexOf('\\') + 1);
                    b["AuthType"] = "AD"; b["Url"] = UrlOrganisation;
                    if (d.Length > 0) b["Domain"] = d;
                    b["Username"] = u; b["Password"] = MotDePasse ?? "";
                    break;
                case ModeConnexion.OAuth:
                    b["AuthType"] = "OAuth"; b["Url"] = UrlOrganisation; b["Username"] = (Utilisateur ?? "").Trim(); b["Password"] = MotDePasse ?? "";
                    b["AppId"] = string.IsNullOrWhiteSpace(ClientId) ? ClientPublic : ClientId.Trim(); b["RedirectUri"] = RedirectionPublique; b["LoginPrompt"] = "Never";
                    break;
                case ModeConnexion.SecretClient:
                    b["AuthType"] = "ClientSecret"; b["Url"] = UrlOrganisation; b["ClientId"] = (ClientId ?? "").Trim(); b["ClientSecret"] = SecretClient ?? ""; break;
                case ModeConnexion.Certificat:
                    b["AuthType"] = "Certificate"; b["Url"] = UrlOrganisation; b["ClientId"] = (ClientId ?? "").Trim();
                    b["Thumbprint"] = new string((Empreinte ?? "").Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant(); break;
            }
            b["RequireNewInstance"] = "True";
            return b.ConnectionString;
        }

        /// <summary>Adresse de redirection de l'application publique de Microsoft pour Dynamics 365.</summary>
        public const string RedirectionPublique = "app://58145B91-0C36-4500-8554-080854F2AC97";

        public IReadOnlyList<string> Erreurs()
        {
            var e = new List<string>();
            Uri u;
            if (!Uri.TryCreate(UrlOrganisation, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) e.Add("URL de l'organisation invalide.");
            switch (Mode)
            {
                case ModeConnexion.AdIdentifiants:
                case ModeConnexion.OAuth:
                    if (string.IsNullOrWhiteSpace(Utilisateur)) e.Add("Utilisateur obligatoire.");
                    if (string.IsNullOrEmpty(MotDePasse)) e.Add("Mot de passe obligatoire.");
                    break;
                case ModeConnexion.SecretClient:
                case ModeConnexion.Certificat:
                    if (string.IsNullOrWhiteSpace(ClientId)) e.Add("Identifiant d'application obligatoire.");
                    if (Mode == ModeConnexion.SecretClient && string.IsNullOrEmpty(SecretClient)) e.Add("Secret client obligatoire.");
                    if (Mode == ModeConnexion.Certificat && string.IsNullOrWhiteSpace(Empreinte)) e.Add("Empreinte du certificat obligatoire.");
                    break;
            }
            return e;
        }
    }

    /// <summary>Garde-fou : une organisation de production demande de recopier son nom exact.</summary>
    public static class GardeFouProduction
    {
        public static bool ConfirmationRequise(string organisation, string url, bool marque)
        {
            return marque || Contient(organisation, "prod") || Contient(url, "prod");
        }

        public static bool Confirme(string saisie, string organisation)
        {
            return !string.IsNullOrEmpty(organisation) && string.Equals((saisie ?? "").Trim(), organisation, StringComparison.Ordinal);
        }

        static bool Contient(string s, string x) { return s != null && s.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0; }
    }
}
