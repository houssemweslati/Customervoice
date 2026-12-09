# Enregistrement des plugins

Assembly : `CustomerVoice.Plugins.dll` (build réel `dotnet build src/CustomerVoice.Plugins -c Release`, sur un poste ayant accès à NuGet).
Plugin Registration Tool : isolation **Sandbox**, stockage **Database**.

| Plugin | Message / table | Étape | Mode | Filtre |
|---|---|---|---|---|
| PublishSurveyPlugin | Update / `inet_enquete` | Pré-opération (20) | Sync | `inet_demandepublication` |
| InvitationPlugin | Create / `inet_invitation` | Pré-opération (20) **et** Post-opération (40) | Sync | — |
| InvitationPlugin | Update / `inet_invitation` | Pré-opération (20), image avant `PreImage` (`inet_statut`, `inet_nbrelances`, `inet_enquete`, `inet_contact`, `inet_expiration`) | Sync | `inet_demanderelance` |
| InvitationPlugin | Update / `inet_invitation` | Post-opération (40) | Sync | `inet_demanderelance` |
| ResponseCompletedPlugin | Update / `inet_reponse` | Post-opération (40) | **Async** | `inet_statut` |
| ResponseCompletedPlugin | Create / `inet_reponse` | Post-opération (40) | **Async** | — |
| RetourPlugin | Update / `inet_retour` | Pré-opération (20), image avant `PreImage` (`inet_causeracine`) | Sync | `inet_statut` |
| RetourPlugin | Update / `inet_retour` | Post-opération (40) | Sync | `inet_statut` |

Images : les étapes avec image avant fonctionnent aussi sans elle (le plugin relit l'enregistrement), mais l'image évite une lecture.

Les étapes asynchrones : cocher « Supprimer la tâche système en cas de succès » selon la politique de l'organisation.

## Custom APIs (Dataverse online, ou on-prem quand la table `customapi` existe)

Enregistrées par l'installateur, non liées, de type action, exécutées par l'assembly `CustomerVoice.Plugins` (aucune étape à enregistrer) :

| Nom unique | Type de plugin | Entrées | Sorties |
|---|---|---|---|
| `inet_PublierEnquete` | `CustomerVoice.Plugins.PublierEnqueteApi` | `EnqueteId` (Guid) | `VersionId` (Guid), `Numero` (Integer) |
| `inet_EnvoyerEnquete` | `CustomerVoice.Plugins.EnvoyerEnqueteApi` | `EnqueteId`, `ContactId` (Guid) ; `Canal` (Integer, 1 e-mail / 2 téléphone), `IncidentId` (Guid) facultatifs | `InvitationId` (Guid), `Statut`, `Motif` (Integer) |
| `inet_RelancerInvitation` | `CustomerVoice.Plugins.RelancerInvitationApi` | `InvitationId` (Guid) | `Relancee` (Boolean) |

Elles passent par les déclencheurs déjà en place (`inet_demandepublication`, création d'invitation, `inet_demanderelance`) :
mêmes contrôles et mêmes plugins qu'en on-prem 9.0. L'éditeur appelle `inet_PublierEnquete` quand elle existe, sinon le déclencheur de colonne.

## Activités de workflow (`CustomerVoice.Workflows.dll`)

Enregistrées par l'installateur dans le groupe **Enquêtes CRM** (assembly signé, bac à sable) :

| Activité | Entrées | Sorties |
|---|---|---|
| Envoyer une enquête | Enquête, Contact, Incident (facultatif), Canal | Invitation, Statut |
| Relancer une invitation | Invitation | Relancée |
| Expirer les invitations | — | Nombre |
| Clôturer une campagne | Campagne | — |
| Traiter les campagnes | Fuseau (défaut « W. Central Africa Standard Time »), Lot (50) | Dernière erreur |
| Escalader les retours | — | Nombre |
| Anonymiser les réponses | Lot (200) | Nombre |

Planification : c'est le **portail** qui exécute ces tâches à chaque passage de son minuteur (toutes les minutes) :
campagnes, rebonds et expirations, escalades, anonymisation (`PlanificateurPortail`). Fuseau des plages d'envoi : `CustomerVoice:Fuseau`
dans le Web.config du portail. Les activités restent disponibles pour un workflow manuel. Un seul portail doit tourner.
