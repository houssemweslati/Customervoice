# Enregistrement des plugins

Assembly : `Enquetes.Plugins.dll` (build réel `dotnet build src/Enquetes.Plugins -c Release`, sur un poste ayant accès à NuGet).
Plugin Registration Tool : isolation **Sandbox**, stockage **Database**.

| Plugin | Message / table | Étape | Mode | Filtre |
|---|---|---|---|---|
| PublishSurveyPlugin | `new_PublierEnquete` / `new_enquete` | Post-opération (40) | Sync | — |
| InvitationPlugin | Create / `new_invitation` | Pré-opération (20) **et** Post-opération (40) | Sync | — |
| ResponseCompletedPlugin | Update / `new_reponse` | Post-opération (40) | **Async** | `new_statut` |
| ResponseCompletedPlugin | Create / `new_reponse` | Post-opération (40) | **Async** | — |

Les étapes asynchrones : cocher « Supprimer la tâche système en cas de succès » selon la politique de l'organisation.
