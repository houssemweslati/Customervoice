# Enquêtes CRM — équivalent de Customer Voice pour Dynamics 365 (on-premise v9 et online)

- Conception : `docs/superpowers/specs/2026-11-28-enquetes-conception-v1.md`
- Plan 1 (noyau CRM) : `docs/superpowers/plans/2026-11-28-enquetes-plan-1-noyau-crm.md`
- V2 lot 1 : conception `docs/superpowers/specs/2026-12-07-v2-lot1-design.md` · plan noyau v2 `docs/superpowers/plans/2026-12-07-noyau-v2.md`
  (logique d'enquête, 13 types de questions, variables CRM, désinscription et consentement, relances, retours à traiter)
- Schéma à créer : `docs/schema.md` · Enregistrement : `docs/registration.md` · Recette : `docs/recette.md`

## Structure

- `src/Enquetes.Domain` : logique métier (netstandard2.0, aucune dépendance) : scores, règles, compilation SurveyJS, jetons,
  logique d'enquête (`Logic/`), variables CRM (`Variables/`), retours à traiter (`Retours/`).
- `src/Enquetes.Plugins` : plugins CRM (net462) — publication, invitation (envoi, relance), réponse terminée, retour ; compile les sources du domaine en lien, ce qui donne **un seul assembly**, compatible avec le bac à sable cloud.
- `tests/Enquetes.Domain.Tests` : tests xUnit.

## Construire et tester (poste avec accès à NuGet)

```bash
dotnet test tests/Enquetes.Domain.Tests
dotnet build src/Enquetes.Plugins -c Release   # → src/Enquetes.Plugins/bin/Release/net462/Enquetes.Plugins.dll (signé)
```

## Sans accès à NuGet (vérification uniquement)

```bash
scripts/test.sh [filtre]           # mêmes tests, via un mini-exécuteur compatible avec la syntaxe xUnit
scripts/build-plugins-stub.sh      # compile les plugins contre une imitation du SDK CRM (tools/XrmStub), non déployable
```
