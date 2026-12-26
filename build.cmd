@echo off
cd /d "%~dp0"
set CSC=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe /win32icon:FastGo.ico /out:FastGo.exe /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll App.cs Job.cs TransferWindow.cs Protocols.cs Ed2k.cs Features.cs Bridge.cs Direct.cs Shell.cs TorrentPicker.cs Mirrors.cs Language.cs TorrentSession.cs
if errorlevel 1 exit /b 1
"%CSC%" /nologo /codepage:65001 /platform:x64 /target:exe /win32icon:FastGo.ico /out:FastGoHost.exe /r:System.Web.Extensions.dll Host.cs
exit /b %errorlevel%



