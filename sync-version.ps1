$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$version=(Get-Content VERSION -Raw).Trim()
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Expected major.minor.patch'}
foreach($manifest in 'Extension/manifest.json','Firefox/manifest.json'){
 $path=(Resolve-Path $manifest).Path
 $src=[IO.File]::ReadAllText($path)
 $new=$src -replace '(?<="version": ")\d+(?:\.\d+){1,3}(?=")',$version
 if(($new | ConvertFrom-Json).version -ne $version){throw "Version mismatch in $manifest"}
 if($new -cne $src){[IO.File]::WriteAllText($path,$new,[Text.UTF8Encoding]::new([IO.File]::ReadAllBytes($path)[0] -eq 239))}
}
foreach($file in 'App.cs','Job.cs','Language.cs','Setup.cs','lt/engine.py'){
 $path=(Resolve-Path $file).Path
 $src=[IO.File]::ReadAllText($path)
 $new=$src -replace '(?<=x64     •     )\d+\.\d+\.\d+',$version -replace '(?<=FastGo[ /])\d+\.\d+\.\d+',$version -replace '(?<=   /   )\d+\.\d+\.\d+',$version -replace '(?<=AssemblyVersion\(")\d+\.\d+\.\d+',$version -replace '(?<=AssemblyFileVersion\(")\d+\.\d+\.\d+',$version
 if($src -cne $new){[IO.File]::WriteAllText($path,$new,[Text.UTF8Encoding]::new(!$file.EndsWith('.py')))}
}

