@echo off
rem Compile sous Windows toute la solution CustomerVoice.sln et prépare le paquet :
rem   crm\plugins\CustomerVoice.Plugins.dll et CustomerVoice.Workflows.dll (net462, signées),
rem   portail\  : portail public MVC publié (à installer dans IIS avec installer-portail.ps1 produit par l'installateur),
rem   installateur\ : installateur web MVC publié (à héberger dans IIS, authentification Windows), paquet inclus dans App_Data\paquet.
rem Prérequis : Visual Studio 2022+ ou Build Tools avec les charges « Développement web et ASP.NET » et « .NET desktop »,
rem packs de ciblage 4.6.2 et 4.8, Node.js, accès à nuget.org.
setlocal
set RACINE=%~dp0..
set SORTIE=%~dp0..\..
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do set MSBUILD=%%i
if not defined MSBUILD ( echo MSBuild introuvable : installez Visual Studio ou les Build Tools. & exit /b 1 )
pushd "%RACINE%"
echo === Solution CustomerVoice.sln (Release) ===
"%MSBUILD%" CustomerVoice.sln -restore -m -v:m -p:Configuration=Release || goto :erreur
echo === Plugins et workflows ===
if not exist "%SORTIE%\crm\plugins" mkdir "%SORTIE%\crm\plugins"
copy /Y src\CustomerVoice.Plugins\bin\Release\net462\CustomerVoice.Plugins.dll "%SORTIE%\crm\plugins\" >nul || goto :erreur
copy /Y src\CustomerVoice.Workflows\bin\Release\net462\CustomerVoice.Workflows.dll "%SORTIE%\crm\plugins\" >nul || goto :erreur
echo === Portail (dossier « portail ») ===
"%MSBUILD%" src\CustomerVoice.Portal\CustomerVoice.Portal.csproj -v:m -p:Configuration=Release -p:DeployOnBuild=true -p:WebPublishMethod=FileSystem -p:PublishUrl="%SORTIE%\portail" -p:DeleteExistingFiles=true || goto :erreur
echo === Installateur web (dossier « installateur ») ===
"%MSBUILD%" src\CustomerVoice.Installer\CustomerVoice.Installer.csproj -v:m -p:Configuration=Release -p:DeployOnBuild=true -p:WebPublishMethod=FileSystem -p:PublishUrl="%SORTIE%\installateur" -p:DeleteExistingFiles=true || goto :erreur
xcopy /Y /E /I "%SORTIE%\crm\plugins" "%SORTIE%\installateur\App_Data\paquet\plugins" >nul || goto :erreur
if exist "%SORTIE%\crm\webresources" xcopy /Y /E /I "%SORTIE%\crm\webresources" "%SORTIE%\installateur\App_Data\paquet\webresources" >nul
if not exist "%SORTIE%\installateur\App_Data\paquet\webresources" xcopy /Y /E /I crm\webresources "%SORTIE%\installateur\App_Data\paquet\webresources" >nul
popd
echo.
echo Terminé. Hébergez le dossier « installateur » dans IIS (authentification Windows) et ouvrez-le dans le navigateur.
exit /b 0
:erreur
popd
echo ECHEC de la compilation.
exit /b 1
