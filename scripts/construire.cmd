@echo off
rem Compile sous Windows ce qui ne peut pas l'être ailleurs : la DLL des plugins (SDK CRM depuis NuGet)
rem et l'installateur WPF (.NET Framework 4.7.1). Prérequis : SDK .NET 8, pack de ciblage .NET Framework 4.7.1, accès à nuget.org.
setlocal
set RACINE=%~dp0..
set SORTIE=%~dp0..\..
pushd "%RACINE%"
echo === Plugins (net462, signés) ===
dotnet build src\CustomerVoice.Plugins -c Release || goto :erreur
if not exist "%SORTIE%\crm\plugins" mkdir "%SORTIE%\crm\plugins"
copy /Y src\CustomerVoice.Plugins\bin\Release\net462\CustomerVoice.Plugins.dll "%SORTIE%\crm\plugins\" >nul || goto :erreur
echo === Installateur (net471) ===
dotnet build src\CustomerVoice.Installer -c Release || goto :erreur
if not exist "%SORTIE%\installateur" mkdir "%SORTIE%\installateur"
xcopy /Y /E /I src\CustomerVoice.Installer\bin\Release\net471\* "%SORTIE%\installateur\" >nul || goto :erreur
popd
echo.
echo Terminé. Lancez installateur\EnquetesCRM.Installateur.exe
exit /b 0
:erreur
popd
echo ECHEC de la compilation.
exit /b 1
