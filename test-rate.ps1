$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$files='App.cs Job.cs TransferWindow.cs Protocols.cs Ed2k.cs Features.cs Bridge.cs Direct.cs Shell.cs TorrentPicker.cs Mirrors.cs Language.cs TorrentSession.cs RateTest.cs'.Split(' ')
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /main:Job /target:exe /out:RateTest.exe /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll @files
if($LASTEXITCODE){throw 'compile'}
.\RateTest.exe
if($LASTEXITCODE){throw 'rate out of range'}
