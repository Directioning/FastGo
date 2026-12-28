$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!(Test-Path runtime/python.exe)){throw 'Install the Python embeddable runtime in runtime/ first.'}
Copy-Item service.py runtime/service.py -Force
$zip=[IO.Compression.ZipFile]::Open("$PWD/runtime.zip",'Create')
try{
 foreach($f in (Get-ChildItem runtime -Recurse -File)){
  $path=$f.FullName.Substring($PWD.Path.Length+1).Replace('\','/')
  [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$f.FullName,$path)|Out-Null
 }
}finally{$zip.Dispose()}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32icon:..\..\FastGo.ico /out:FastGo-WAN-1.5-x64.exe /resource:runtime.zip,runtime.zip /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Server.cs
if($LASTEXITCODE){throw 'compile'}
Get-FileHash .\FastGo-WAN-1.5-x64.exe





