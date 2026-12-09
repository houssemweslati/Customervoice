#!/usr/bin/env bash
# Tous les tests hors ligne : CustomerVoice.Tests (mini-exécuteur xUnit) et tests JavaScript des web resources.
set -eo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build tests/CustomerVoice.Tests -p:UseXunitShim=true -p:RestoreConfigFile=$PWD/scripts/nuget.offline.config -v q -nologo -clp:ErrorsOnly 2>&1 | sed "s|$PWD/||"; [ "${PIPESTATUS[0]}" = 0 ] || { echo "ÉCHEC de la compilation des tests"; exit 1; }
dotnet tests/CustomerVoice.Tests/bin/Debug/net8.0/CustomerVoice.Tests.dll "$@"
