param([ValidateRange(1,100)][int]$Rounds=20,[string]$Build="$PSScriptRoot\..")
$ErrorActionPreference='Stop'
$Build=(Resolve-Path $Build).Path
$dir=New-Item -ItemType Directory "$PSScriptRoot\Reports\stress-$([guid]::NewGuid().ToString('N'))"
$dir.FullName
Push-Location $dir
try{
 Copy-Item "$Build\FastGo.exe" .
 (Get-FileHash .\FastGo.exe).Hash|Set-Content hash.txt
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /optimize+ /r:FastGo.exe "$PSScriptRoot\Stress.cs"
 if($LASTEXITCODE){throw 'compile'}
 .\Stress.exe $Rounds
 if($LASTEXITCODE){throw "stress failed $LASTEXITCODE"}
}finally{Pop-Location}

