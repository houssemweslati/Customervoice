@echo off
rem Compile sous Windows toute la solution CustomerVoice.sln (ce qui ne peut pas l'être ailleurs) :
rem   CustomerVoice.Plugins.dll et CustomerVoice.Workflows.dll (net462, signées), le portail MVC (net48)
rem   et l'installateur WPF (net471). Prérequis : Visual Studio 2022 ou Build Tools 2022 avec les charges
rem   « Développement web ASP.NET » et « .NET desktop », packs de ciblage 4.6.2 / 4.7.1 / 4.8, accès à nuget.org.
setlocal
set RACINE=%~dp0..
set SORTIE=%~dp0..\..
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do set MSBUILD=%%i
if not defined MSBUILD ( echo MSBuild introuvable : installez Visual Studio 2022 ou les Build Tools. & exit /b 1 )
pushd "%RACINE%"
echo === Solution CustomerVoice.sln (Release) ===
"%MSBUILD%" CustomerVoice.sln -restore -m -v:m -p:Configuration=Release || goto :erreur
echo === Plugins et workflows ===
if not exist "%SORTIE%\crm\plugins" mkdir "%SORTIE%\crm\plugins"
copy /Y src\CustomerVoice.Plugins\bin\Release\net462\CustomerVoice.Plugins.dll "%SORTIE%\crm\plugins\" >nul || goto :erreur
copy /Y src\CustomerVoice.Workflows\bin\Release\net462\CustomerVoice.Workflows.dll "%SORTIE%\crm\plugins\" >nul || goto :erreur
echo === Portail (publication dans le dossier « portail ») ===
"%MSBUILD%" src\CustomerVoice.Portal\CustomerVoice.Portal.csproj -v:m -p:Configuration=Release -p:DeployOnBuild=true -p:WebPublishMethod=FileSystem -p:PublishUrl="%SORTIE%\portail" -p:DeleteExistingFiles=true || goto :erreur
echo === Installateur ===
if not exist "%SORTIE%\installateur" mkdir "%SORTIE%\installateur"
xcopy /Y /E /I src\CustomerVoice.Installer\bin\Release\net471\* "%SORTIE%\installateur\" >nul || goto :erreur
popd
echo.
echo Terminé. Lancez installateur\CustomerVoice.Installer.exe (en administrateur pour installer le portail IIS).
exit /b 0
:erreur
popd
echo ECHEC de la compilation.
exit /b 1
