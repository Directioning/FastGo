param([Parameter(Mandatory)][string]$Installer)
$ErrorActionPreference='Stop'
$base=New-Item -ItemType Directory ("test-rollback-"+[guid]::NewGuid().ToString('N'))
function Invoke-FixtureInstall([int]$Expected){
 $result=Start-Process $Installer -ArgumentList @('--test-install',('"'+$base.FullName+'"')) -WindowStyle Hidden -Wait -PassThru
 if($result.ExitCode -ne $Expected){throw "Unexpected setup result $($result.ExitCode)"}
}
$parent="$base\Programs\FastGo-2.0"
$dest="$parent\FastGo"
New-Item $dest -ItemType Directory -Force|Out-Null
Set-Content "$dest\queue.json" '[]'
Set-Content "$dest\user.txt" 'original'
# Leave unrelated directories next to the active installation.
$other=New-Item "$parent\stage-$([guid]::NewGuid().ToString('N'))" -ItemType Directory
$backup=New-Item "$parent\previous-$([guid]::NewGuid().ToString('N'))" -ItemType Directory
Set-Content "$other\user.txt" 'other'
Set-Content "$backup\user.txt" 'backup'
function Assert-FailedInstall {
 $stages=@(Get-ChildItem -LiteralPath $parent -Directory -Filter 'stage-*')
 if($stages.Count -ne 1 -or $stages[0].FullName -ne $other.FullName){throw 'Unexpected staging directory after failure'}
 if((Get-Content "$other\user.txt") -ne 'other' -or (Get-Content "$backup\user.txt") -ne 'backup'){throw 'Unrelated state changed'}
 if((Get-Content "$dest\queue.json") -ne '[]' -or (Get-Content "$dest\user.txt") -ne 'original' -or (Test-Path "$dest\FastGo.exe")){throw 'Rollback failed'}
}
# Fail migration before the destination is moved.
$lock=[IO.File]::Open("$dest\queue.json",'Open','ReadWrite','None')
try { Invoke-FixtureInstall 1 } finally { $lock.Dispose() }
if((Get-Content "$base\error.txt" -Raw) -notmatch 'queue\.json'){throw 'Expected migration failure'}
Assert-FailedInstall
# Fail shortcut creation after the destination is moved.
Set-Content "$base\Desktop" 'block shortcut to simulate failure'
Invoke-FixtureInstall 1
if((Get-Content "$base\error.txt" -Raw) -notmatch 'Desktop'){throw 'Expected shortcut failure'}
Assert-FailedInstall
'PASS failed migration and shortcut rollback, no new stage, unrelated stage and backup intact'
Rename-Item -LiteralPath "$base\Desktop" -NewName 'test-blocker.txt'
Invoke-FixtureInstall 0
if(!(Test-Path "$dest\lt\engine.py")){throw 'Missing engine fixture'}
Set-Content "$dest\keep.txt" 'user'
Set-Content "$dest\components.ps1" 'modified'
Invoke-FixtureInstall 0
$old=(Get-ChildItem $parent -Directory -Filter 'previous-*'|Where-Object {Test-Path "$_\keep.txt"}).FullName
if(!$old){throw 'Missing test backup'}
Invoke-FixtureInstall 0
if((Get-Content "$old\keep.txt") -ne 'user' -or (Get-Content "$old\components.ps1") -ne 'modified' -or (Test-Path "$old\ffmpeg.exe") -or !(Test-Path "$old\queue.json")){throw 'Unsafe duplicate cleanup'}
if(Test-Path "$old\lt"){throw 'Empty engine directory retained'}
if(!(Get-ChildItem $parent -Directory -Filter 'previous-*'|Where-Object {Test-Path "$_\ffmpeg.exe"})){throw 'No rollback version'}
'PASS upgrade, rollback, retained user data, duplicate trimming'
