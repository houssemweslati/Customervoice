# Enquêtes CRM — équivalent de Customer Voice pour Dynamics 365 (on-premise v9 et online)

- Conception : `docs/superpowers/specs/2026-11-28-enquetes-conception-v1.md`
- Plan 1 (noyau CRM) : `docs/superpowers/plans/2026-11-28-enquetes-plan-1-noyau-crm.md`
- V2 lot 1 : conception `docs/superpowers/specs/2026-12-07-v2-lot1-design.md` · plan noyau v2 `docs/superpowers/plans/2026-12-07-noyau-v2.md`
  (logique d'enquête, 13 types de questions, variables CRM, désinscription et consentement, relances, retours à traiter)
- Schéma à créer : `docs/schema.md` · Enregistrement : `docs/registration.md` · Recette : `docs/recette.md`

## Solution Visual Studio (`CustomerVoice.sln`)

| Projet | Rôle | Cible |
|---|---|---|
| `src/CustomerVoice.Shared` (.shproj) | Code commun **compilé dans chaque projet** : domaine (scores, règles, SurveyJS, jetons, logique, variables, retours), accès CRM (`IEnquetesStore`, `SdkStore` FetchXML), JSON | projet partagé |
| `src/CustomerVoice.Plugins` | Plugins CRM et Custom APIs (online) | .NET Framework 4.6.2, signé |
| `src/CustomerVoice.Workflows` | Activités de workflow : envoyer, relancer, expirer, clôturer, campagnes, escalades, anonymisation | .NET Framework 4.6.2, signé |
| `src/CustomerVoice.WebResources` | Les 8 web resources (build npm intégré) | Node.js 18+ |
| `src/CustomerVoice.Portal` | Portail public `/survey/{jeton}` (SurveyJS), file locale si le CRM est injoignable | ASP.NET MVC 5, .NET Framework 4.8 |
| `src/CustomerVoice.Installer` | Installateur web (assistant) : connexion SDK `CrmServiceClient`, schéma, plugins, workflows, web resources, script IIS du portail, export/import de solution gérée | ASP.NET MVC 5, .NET Framework 4.8 |
| `tests/CustomerVoice.Tests` | Tests du domaine, du portail, des workflows et de l'installateur | net8.0 |

Pas de projets Core/Business/Data séparés : un projet partagé évite ILMerge et les conflits de fusion d'assemblies dans
le bac à sable des plugins — chaque DLL enregistrée dans le CRM est autonome.

## Construire (Windows)

`scripts\construire.cmd` : MSBuild de Visual Studio 2022 / Build Tools (charges « Développement web et ASP.NET » et .NET desktop, packs de
ciblage 4.6.2, 4.8), Node.js et accès à nuget.org. Produit `crm\plugins\*.dll`, `portail\` et `installateur\`.

## Tester sans accès à NuGet

```bash
scripts/test.sh [filtre]           # tests xUnit via un mini-exécuteur compatible
scripts/build-plugins-stub.sh      # compile les plugins contre une imitation du SDK CRM (tools/XrmStub), non déployable
scripts/package.sh                 # paquet zip (web resources, sources, documentation)
```
