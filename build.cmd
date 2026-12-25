@echo off
cd /d "%~dp0"
"%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /resource:Riftborn.ru,Riftborn.ru /resource:Riftborn.files,Riftborn.files /resource:Hero.png,Hero.png /resource:Russian\ru_ru.json,CampRussian.json /resource:Russian\dialogs.json,Dialogs.json /resource:Russian\CampLanguage.jar,CampLanguage.jar /out:Camp.exe Camp.cs Sync.cs Skins.cs Avatar.cs Installer.cs Dashboard.cs Launch.cs Updates.cs Localize.cs Repair.cs RiftPatch.cs
