@echo off
rem Produit le paquet de livraison sans ouvrir Visual Studio : même résultat que
rem « clic droit sur CustomerVoice.Livraison › Générer » en Release.
rem Sortie : livraison\CustomerVoice-2.0-<date>.zip (installateur avec son paquet, portail, plugins, web resources, docs).
rem Prérequis : Visual Studio 2022+ ou Build Tools (charges « Développement web et ASP.NET » et « .NET desktop »,
rem packs de ciblage 4.6.2 et 4.8), Node.js, accès à nuget.org.
setlocal
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do set MSBUILD=%%i
if not defined MSBUILD ( echo MSBuild introuvable : installez Visual Studio ou les Build Tools. & exit /b 1 )
"%MSBUILD%" "%~dp0..\src\CustomerVoice.Livraison\CustomerVoice.Livraison.csproj" -restore -nologo -v:m -p:Configuration=Release || ( echo ECHEC de la production du paquet. & exit /b 1 )
echo.
echo Terminé : voir le dossier livraison\ à la racine de la solution.
exit /b 0
