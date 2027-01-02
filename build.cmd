@echo off
cd /d "%~dp0"
setlocal
set "campOutput=Camp.exe"
if /i "%~1"=="release" (
  if not exist ".camp\release" mkdir ".camp\release"
  set "campOutput=.camp\release\Camp.exe"
)
"%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /r:"%windir%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" /r:"%windir%\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" /codepage:65001 /r:Microsoft.VisualBasic.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /resource:Riftborn.ru,Riftborn.ru /resource:Riftborn.files,Riftborn.files /resource:Hero.png,Hero.png /resource:CampNight.png,CampNight.png /resource:CampLandscapes.png,CampLandscapes.png /resource:Camp-Tent.ico,Camp.ico /resource:Russian\ru_ru.json,CampRussian.json /resource:Russian\dialogs.json,Dialogs.json /resource:Russian\CampLanguage.jar,CampLanguage.jar /resource:SkinLink\CampSkins.jar,CampSkins.jar /win32icon:Camp-Tent.ico /out:"%campOutput%" Camp.cs Sync.cs Skins.cs Avatar.cs Installer.cs Dashboard.cs Launch.cs Updates.cs Localize.cs Repair.cs RiftPatch.cs SkinBridge.cs Worlds.cs Adventure.cs Host.cs Delta.cs Bundles.cs Countdown.cs Lobby.cs Library.cs PackBin.cs ServerChoice.cs Theme.cs DialogTheme.cs ServerGuide.cs ServerSetup.cs ServerModes.cs Profiles.cs LoaderRuntime.cs ModReview.cs ManifestImport.cs ControlCenter.cs Catalog.cs Admin.cs Experience.cs Activity.cs Visuals.cs Workbench.cs Analysis.cs Collection.cs LocalWorlds.cs Tuning.cs Studio.cs Inspector.cs Market.cs ServerTools.cs Sessions.cs Discord.cs Languages.cs /resource:Languages.txt,Languages.txt
