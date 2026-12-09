#!/usr/bin/env bash
# Vérifie hors ligne que les plugins compilent (contre une imitation du SDK CRM). Ne produit PAS l'assembly déployable.
# Build réel (avec NuGet) : dotnet build src/CustomerVoice.Plugins -c Release
set -e
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/CustomerVoice.Plugins -c Release -p:XrmStub=true -p:RestoreConfigFile=$PWD/scripts/nuget.offline.config -v q -nologo -clp:ErrorsOnly 2>&1 | sed "s|$PWD/||"
