# Enregistrement des plugins

Assembly : `Enquetes.Plugins.dll` (build réel `dotnet build src/Enquetes.Plugins -c Release`, sur un poste ayant accès à NuGet).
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
