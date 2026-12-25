@echo off
cd /d "%~dp0"
"%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /resource:Riftborn.ru,Riftborn.ru /out:Camp.exe Camp.cs Sync.cs Skins.cs Avatar.cs
