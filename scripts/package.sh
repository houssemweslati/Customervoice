#!/usr/bin/env bash
# Produit CustomerVoice-v2.0.zip : web resources prêtes, sources (CustomerVoice.sln) et documentation.
# Plugins, workflows, portail MVC et installateur web MVC se compilent sous Windows : sources\scripts\construire.cmd (une seule commande).
set -e
cd "$(dirname "$0")/.."
RACINE=$PWD
SORTIE=${1:-$RACINE/out}
P=$SORTIE/CustomerVoice-v2.0
rm -rf "$P" "$SORTIE/CustomerVoice-v2.0.zip"
mkdir -p "$P/crm/plugins" "$P/portail" "$P/installateur" "$P/docs"

echo "== Web resources"
(cd src/CustomerVoice.WebResources && npm run build --silent)
cp -r crm/webresources "$P/crm/"

echo "== Sources"
git archive --format=tar --prefix=sources/ HEAD | tar -x -C "$P"

echo "== Documentation"
cp docs/schema.md docs/registration.md docs/recette.md "$P/docs/" 2>/dev/null || true
cp docs/superpowers/specs/2026-12-07-v2-lot1-design.md "$P/docs/conception-v2.md"
cp scripts/LISEZMOI-paquet.md "$P/LISEZMOI.md"
A='Compiler sous Windows : sources\scripts\construire.cmd'
printf '%s\nCustomerVoice.Plugins.dll et CustomerVoice.Workflows.dll seront copiées ici.\n' "$A" > "$P/crm/plugins/A-COMPILER.txt"
printf '%s\nLe portail MVC publié sera copié ici (installé dans IIS par l installateur).\n' "$A" > "$P/portail/A-COMPILER.txt"
printf '%s\nL installateur web publié sera copié ici (à héberger dans IIS).\n' "$A" > "$P/installateur/A-COMPILER.txt"

(cd "$SORTIE" && zip -qr CustomerVoice-v2.0.zip CustomerVoice-v2.0)
echo "Paquet : $SORTIE/CustomerVoice-v2.0.zip ($(du -h "$SORTIE/CustomerVoice-v2.0.zip" | cut -f1))"
