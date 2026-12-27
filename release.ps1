$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
.\sync-version.ps1
$version=(Get-Content VERSION -Raw).Trim()
.\build.cmd
if($LASTEXITCODE){throw 'Compilation failed'}
$files=@('FastGo.exe','FastGoHost.exe','FastGo.ico','aria2c.exe','node.exe','ffmpeg.exe','ffprobe.exe','yt-dlp.exe','components.ps1','setup.cmd','使用说明.txt','build.cmd','App.cs','Job.cs','Features.cs','Bridge.cs','Host.cs','Direct.cs','Protocols.cs','Shell.cs','Mirrors.cs','Language.cs','TorrentSession.cs','TransferWindow.cs','Ed2k.cs','TorrentPicker.cs')
foreach($d in 'Extension','Firefox','aria2','licenses','lt'){
 $files+=Get-ChildItem $d -File -Recurse|ForEach-Object {$_.FullName.Substring($PWD.Path.Length+1)}
}
$files+=@('Registration.cs','Uninstall.cs','Uninstall.exe')
($files+@('native-host.json','SHA256.txt'))|Set-Content files.txt -Encoding utf8BOM
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /target:winexe /win32icon:FastGo.ico /out:Uninstall.exe /resource:files.txt,files.txt Registration.cs Uninstall.cs
if($LASTEXITCODE){throw 'Uninstaller compilation failed'}
$lines=foreach($file in $files){(Get-FileHash -LiteralPath $file).Hash+'  '+$file}
$lines|Set-Content SHA256.txt -Encoding utf8BOM
$zipPath=Join-Path $PWD 'FastGo.zip'
$zip=[IO.Compression.ZipArchive]::new([IO.File]::Create($zipPath),[IO.Compression.ZipArchiveMode]::Create)
try{
 foreach($file in $files+'SHA256.txt'){
  $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Resolve-Path -LiteralPath $file).Path,$file.Replace('\','/'),'Optimal')
 }
}finally{$zip.Dispose()}
('static class Package { public const string Digest="'+(Get-FileHash $zipPath).Hash+'"; }')|Set-Content Package.cs -Encoding ascii
$exe="FastGo-$version-Setup-x64.exe"
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe /win32icon:FastGo.ico "/out:$exe" /resource:FastGo.ico,FastGo.ico /resource:FastGo.zip,FastGo.zip /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Setup.cs Package.cs Registration.cs
if($LASTEXITCODE){throw 'Setup compilation failed'}
$dir=New-Item -ItemType Directory -Path ('test-install-'+[guid]::NewGuid().ToString('N'))
$migration=New-Item -ItemType Directory -Path "$dir\Programs\FastBox-1.3.3\FastBox"
'[{"state":"暂停","path":"test.txt","url":"https://example.org/test.txt","quality":"文件"}]'|Set-Content "$migration\queue.json"
$result=Start-Process -FilePath "$PWD\$exe" -ArgumentList @('--test-install',('"' + $dir.FullName + '"')) -WindowStyle Hidden -PassThru -Wait
if($result.ExitCode){Get-Content "$dir\error.txt";throw 'Install check failed'}
$target="$dir\Programs\FastGo-2.0\FastGo"
if((Get-FileHash "$target\queue.json").Hash -ne (Get-FileHash "$migration\queue.json").Hash){throw 'Task migration failed'}
if(!(Test-Path "$dir\Desktop\FastGo $(([version]$version).ToString(2)).lnk")){throw 'Shortcut missing'}
foreach($file in $files){if((Get-FileHash -LiteralPath "$target\$file").Hash -ne (Get-FileHash -LiteralPath $file).Hash){throw "Bad hash $file"}}
$probe='import ctypes,libtorrent,pathlib,sys; b=ctypes.create_unicode_buffer(2048); k=ctypes.windll.kernel32; k.GetModuleFileNameW(ctypes.c_void_p(ctypes.WinDLL("msvcp140.dll")._handle),b,len(b)); print(b.value); assert pathlib.Path(b.value).parent==pathlib.Path(sys.executable).parent'
& "$target\lt\python.exe" -I -B -c $probe
if($LASTEXITCODE){throw 'Bundled libtorrent/VC runtime check failed'}
$preview=Start-Process -FilePath "$PWD\$exe" -ArgumentList @('--preview',('"' + $PWD.Path + '\Installer.png"')) -WindowStyle Hidden -PassThru -Wait
if($preview.ExitCode){throw 'Setup preview failed'}
"OK $($files.Count) components, migration, shortcut. Test directory $dir"
Get-Item $exe|Select-Object FullName,Length
.\test-upgrade.ps1 -Installer (Resolve-Path $exe).Path
((Get-FileHash $exe).Hash+'  '+$exe)|Set-Content "$exe.sha256" -Encoding ascii
Get-FileHash $exe|Format-List










