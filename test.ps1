param([switch]$Long)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!(Test-Path FastGo.exe)){throw 'Run build.cmd first'}
$cases='KadCheck','LegacyCheck','ExchangeCheck','MuleCheck','LargeCheck','ResumeCheck','HeadCheck','HeadGuardCheck'
if($Long){$cases+='RefreshCheck'}
foreach($n in $cases){
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /r:FastGo.exe "$n.cs"
 if($LASTEXITCODE){throw "Compile $n"}
 & ".\$n.exe"
 if($LASTEXITCODE){throw "Failed $n"}
}
foreach($case in 'missing','corrupt','complete','resume'){
 & .\LargeCheck.exe $case
 if($LASTEXITCODE){throw "eD2k resume failed: $case"}
}
./test-rate.ps1
./test-links.ps1

