$ErrorActionPreference='Stop'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$ProgressPreference='SilentlyContinue'
$stage=New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ([guid]::NewGuid().ToString()))
function Get-VerifiedComponent($uri,$sum,$name,$pattern){
 Write-Host "Downloading $name ..."
 $target=Join-Path $stage.FullName $name
 $expected=(Invoke-WebRequest -UseBasicParsing $sum).Content
 if($expected -is [byte[]]){$expected=[Text.Encoding]::UTF8.GetString($expected)}
 if($expected -notmatch $pattern){throw "Checksum unavailable: $name"}
 $hash=$Matches[1]
 Invoke-WebRequest -UseBasicParsing $uri -OutFile $target
 if((Get-FileHash $target).Hash -ne $hash){throw "Checksum mismatch: $name"}
 if($name.EndsWith('.zip')){
 Expand-Archive -LiteralPath $target -DestinationPath ($target+'.files')
 Get-ChildItem ($target+'.files') -Recurse -File | Where-Object {$_.Name -in @('ffmpeg.exe','ffprobe.exe','deno.exe')} | Copy-Item -Destination $PSScriptRoot -Force
 }else{Copy-Item $target $PSScriptRoot -Force}
}
$yt='https://github.com/yt-dlp/yt-dlp/releases/latest/download/'
Get-VerifiedComponent ($yt+'yt-dlp.exe') ($yt+'SHA2-256SUMS') 'yt-dlp.exe' '(?im)^([a-f0-9]{64})\s+\*?yt-dlp\.exe\s*$'
$ff='https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip'
Get-VerifiedComponent $ff ($ff+'.sha256') 'ff.zip' '(?i)([a-f0-9]{64})'
Write-Host 'Video tools ready. Installing optional Deno ...'
$d='https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip'
Get-VerifiedComponent $d ($d+'.sha256sum') 'deno.zip' '(?i)([a-f0-9]{64})'
if($stage.Parent.FullName -eq $PSScriptRoot -and $stage.Name -match '^[0-9a-f-]{36}$'){Remove-Item -LiteralPath $stage.FullName -Force -Recurse}
Write-Host 'Ready.'
