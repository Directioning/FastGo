param([switch]$Https)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$dir=New-Item -ItemType Directory -Path ('integration-'+[guid]::NewGuid().ToString('N'))
Copy-Item FastGo.exe,FastGo.ico -Destination $dir.FullName
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /codepage:65001 /target:exe /r:System.Web.Extensions.dll "/r:$dir\FastGo.exe" "/out:$dir\Perf.exe" Integration.cs
if($LASTEXITCODE){throw 'compile'}
Push-Location $dir
try{
 if($Https){ & .\Perf.exe https; if($LASTEXITCODE){throw 'https'};return }
 & .\Perf.exe ui; if($LASTEXITCODE){throw 'ui'}; & .\Perf.exe network; if($LASTEXITCODE){throw 'network'} }finally{Pop-Location}
