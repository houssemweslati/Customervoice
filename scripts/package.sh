#!/usr/bin/env bash
# Produit EnquetesCRM-v2.0.zip : web resources prêtes, Service Enquêtes publié, sources et documentation.
# La DLL des plugins et l'installateur WPF se compilent sous Windows : sources\scripts\construire.cmd (une seule commande).
set -e
cd "$(dirname "$0")/.."
RACINE=$PWD
SORTIE=${1:-$RACINE/out}
P=$SORTIE/EnquetesCRM-v2.0
rm -rf "$P" "$SORTIE/EnquetesCRM-v2.0.zip"
mkdir -p "$P/crm/plugins" "$P/service" "$P/installateur" "$P/docs"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

echo "== Web resources"
(cd webresources && npm run build --silent)
cp -r crm/webresources "$P/crm/"

echo "== Service Enquêtes (publication indépendante du système : nécessite le runtime ASP.NET Core 8)"
dotnet publish src/Enquetes.Service -c Release -o "$P/service" -p:DomainTfm=net8.0 -p:RestoreConfigFile=$RACINE/scripts/nuget.offline.config -v q -nologo -clp:ErrorsOnly
rm -f "$P/service/"*.pdb
cp src/Enquetes.Service/README.md "$P/service/LISEZMOI.md"

echo "== Sources"
git archive --format=tar --prefix=sources/ HEAD | tar -x -C "$P"

echo "== Documentation"
cp docs/schema.md docs/registration.md docs/recette.md "$P/docs/" 2>/dev/null || true
cp docs/superpowers/specs/2026-12-07-v2-lot1-design.md "$P/docs/conception-v2.md"
cp scripts/LISEZMOI-paquet.md "$P/LISEZMOI.md"
printf 'Compiler sous Windows : sources\\scripts\\construire.cmd\nLa DLL CustomerVoice.Plugins.dll sera copiée ici.\n' > "$P/crm/plugins/A-COMPILER.txt"
printf 'Compiler sous Windows : sources\\scripts\\construire.cmd\nL installateur EnquetesCRM.Installateur.exe sera copié ici.\n' > "$P/installateur/A-COMPILER.txt"

(cd "$SORTIE" && zip -qr EnquetesCRM-v2.0.zip EnquetesCRM-v2.0)
echo "Paquet : $SORTIE/EnquetesCRM-v2.0.zip ($(du -h "$SORTIE/EnquetesCRM-v2.0.zip" | cut -f1))"
