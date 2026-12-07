#!/usr/bin/env bash
# Tests hors ligne (sans NuGet). Usage : scripts/test.sh [filtre]
# Avec accès à nuget.org, préférer : dotnet test tests/Enquetes.Domain.Tests --filter ...
set -e
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build tests/Enquetes.Domain.Tests -p:UseXunitShim=true -p:DomainTfm=net8.0 -p:RestoreConfigFile=$PWD/scripts/nuget.offline.config -v q -nologo -clp:ErrorsOnly
dotnet tests/Enquetes.Domain.Tests/bin/Debug/net8.0/Enquetes.Domain.Tests.dll "$@"
# Service Enquêtes
dotnet build tests/Enquetes.Service.Tests -p:UseXunitShim=true -p:DomainTfm=net8.0 -p:RestoreConfigFile=$PWD/scripts/nuget.offline.config -v q -nologo -clp:ErrorsOnly
dotnet tests/Enquetes.Service.Tests/bin/Debug/net8.0/Enquetes.Service.Tests.dll "$@"
# Installateur
dotnet build tests/Enquetes.Installateur.Tests -p:UseXunitShim=true -p:DomainTfm=net8.0 -p:RestoreConfigFile=$PWD/scripts/nuget.offline.config -v q -nologo -clp:ErrorsOnly
dotnet tests/Enquetes.Installateur.Tests/bin/Debug/net8.0/Enquetes.Installateur.Tests.dll "$@"
