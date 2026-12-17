using System;
using System.Collections.Generic;
using System.Web;
using CustomerVoice.Installer.Logique;
using Microsoft.Xrm.Tooling.Connector;

namespace CustomerVoice.Installer.Models
{
    /// <summary>
    /// État de l'assistant pour un administrateur (session ASP.NET, en mémoire du serveur) : connexion CRM ouverte, plan, travail en cours.
    /// Le mot de passe saisi ne sert qu'à ouvrir la connexion : il n'est ni gardé ni écrit nulle part.
    /// </summary>
    public sealed class SessionInstallateur : IDisposable
    {
        public ProfilConnexion Profil { get; set; }
        public CrmServiceClient Client { get; set; }
        public BackendSdk Backend { get; set; }
        public InfosConnexion Infos { get; set; }
        public OptionsInstallation Options { get; set; }
        public IReadOnlyList<ElementPlan> Plan { get; set; }
        public bool ProductionConfirmee { get; set; }
        public Travail Travail { get; } = new Travail();

        public static SessionInstallateur De(HttpSessionStateBase session)
        {
            var s = session["CustomerVoice.Installateur"] as SessionInstallateur;
            if (s == null) session["CustomerVoice.Installateur"] = s = new SessionInstallateur();
            return s;
        }

        public void Fermer()
        {
            if (Client != null) { try { Client.Dispose(); } catch (Exception) { } }
            Client = null; Backend = null; Infos = null; Plan = null; Options = null; ProductionConfirmee = false;
        }

        public void Dispose() { Fermer(); }
    }

    public sealed class RequeteConnexion
    {
        public int Mode { get; set; }
        public string Url { get; set; }
        public string Domaine { get; set; }
        public string Utilisateur { get; set; }
        public string MotDePasse { get; set; }
        public string ClientId { get; set; }
        public string SecretClient { get; set; }
        public string Empreinte { get; set; }
        /// <summary>Empreinte du certificat HTTPS du CRM approuvée par l'administrateur (autorité interne).</summary>
        public string CertificatApprouve { get; set; }
    }

    public sealed class RequetePlan
    {
        public string UrlPortail { get; set; }
        public string FileExpeditrice { get; set; }
        public bool ChargerDemo { get; set; }
        public bool Onglets { get; set; } = true;
        /// <summary>Identifiants des formulaires qui reçoivent l'onglet « Enquêtes », séparés par des virgules ; null : tous.</summary>
        public string Formulaires { get; set; }
        public string CompteService { get; set; }
        public string ConfirmationProduction { get; set; }
        /// <summary>Nom unique de l'éditeur du CRM qui reçoit la solution ; vide : « inet ».</summary>
        public string Editeur { get; set; }
    }
}
