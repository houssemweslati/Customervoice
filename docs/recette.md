# Recette du noyau CRM (plan 1)

Prérequis : schéma créé (`docs/schema.md`), assembly enregistré (`docs/registration.md`), un enregistrement
`inet_configuration` avec `inet_urlportail` = `https://enq.exemple.tn`, un contact de test avec une adresse e-mail.

| # | Action | Résultat attendu | OK |
|---|---|---|---|
| 1 | Créer une enquête (langues `fr,ar,en`) avec `sat` (étoiles, CSAT, page 1, ordre 1), `nps` (NPS, page 1, ordre 2), `commentaire` (texte long, page 2, condition `{"champ":"q:sat","op":"inferieurOuEgal","valeur":"2"}`), puis passer `inet_demandepublication` à « oui » | Version n°1 créée ; `inet_definition` est un JSON valide ; enquête au statut Publiée | ☐ |
| 2 | Vider le libellé arabe de `sat` et repasser `inet_demandepublication` à « oui » | Erreur « Question « sat » : libellé arabe manquant. » ; aucune nouvelle version | ☐ |
| 3 | Remettre le libellé ; créer une règle active : conditions `{"logique":"et","conditions":[{"champ":"q:sat","op":"inferieurOuEgal","valeur":"2"}]}`, type Incident, titre `Client insatisfait — {contact}` | — | ☐ |
| 4 | Créer une invitation e-mail pour le contact | Statut Envoyée ; `inet_jetonhash` de 64 caractères ; e-mail envoyé contenant `/r/` suivi de 43 caractères | ☐ |
| 4b | Créer une seconde invitation e-mail pour le même contact | Statut Ignorée ; aucun e-mail | ☐ |
| 5 | Créer une `inet_reponse` (version n°1, contact, invitation de l'étape 4) au statut Terminée avec `inet_donnees` = `{"sat":2,"nps":3}` | En moins d'une minute : `inet_npscontribution` = −100, `inet_csatcontribution` = 0 ; incident « Client insatisfait — <contact> » ; journal Succès ; invitation Répondue ; 2 lignes `inet_reponsequestion` | ☐ |
| 6 | Relancer la tâche système de cette réponse | Aucun second incident | ☐ |
| 7 | Exporter la solution gérée, l'importer dans une organisation **online** de test, rejouer 1, 4 et 5 | Mêmes résultats | ☐ |
