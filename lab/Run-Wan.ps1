param([ValidatePattern("^[a-fA-F0-9]{64}$")][string]$Pin,[Parameter(Mandatory)][string]$Server,[ValidateRange(1,4)][int]$Rounds=1)
$BuildPath="$PSScriptRoot\.."
$ErrorActionPreference='Stop'
$ip=[IPAddress]::Parse($Server)
if($ip.ToString() -ne $Server -or $ip.AddressFamily -ne "InterNetwork"){throw "Expected IPv4"}
$cfg=Invoke-RestMethod "http://$($Server):18880/config.json" -TimeoutSec 6 -NoProxy -MaximumRedirection 0
if($cfg -is [string]){$cfg=$cfg|ConvertFrom-Json}
if($cfg.wan -ne 1 -or $cfg.nodes -ne 4 -or [string]$cfg.mib -notmatch "^(16|64|256|512|1024|2048)$"){throw "Wrong server"}
$build=(Resolve-Path $BuildPath).Path
$dir=New-Item -ItemType Directory "$PSScriptRoot\Reports\wan-$([guid]::NewGuid().ToString('N'))"
$dir.FullName
Push-Location $dir
try{
 $files='App.cs Job.cs TransferWindow.cs Protocols.cs Ed2k.cs Features.cs Bridge.cs Direct.cs Shell.cs TorrentPicker.cs Mirrors.cs Language.cs TorrentSession.cs'.Split(' ')
 foreach($f in $files){Copy-Item "$build\$f" .}
 # Only the isolated test binary accepts the configured server's own emulated peer ports.
 $ed=Get-Content Ed2k.cs -Raw
 $ed=$ed.Replace('if(tcp!=0&&(IPAddress.IsLoopback(session.server.Address)?IPAddress.IsLoopback(new IPAddress(ip)):PublicIP(ip)))','if(tcp>=18883&&tcp<=18886&&ip.All(v=>v==0))')
 if(!$ed.Contains('tcp>=18883')){throw 'Unexpected peer filter'}
 $ed=$ed.Replace('found.Add(new IPEndPoint(new IPAddress(ip),tcp));','found.Add(new IPEndPoint(session.server.Address,tcp));').Replace('entries.Distinct().Take(cap*2)','entries.Distinct().Take(Environment.GetEnvironmentVariable("FASTGO_CASE")=="ed1"?1:4)')
 if(!$ed.Contains('session.server.Address,tcp') -or !$ed.Contains('FASTGO_CASE')){throw 'Source mismatch'}
 Set-Content Ed2k.cs $ed
 $code=(Get-Content "$PSScriptRoot\Bench.cs" -Raw).Replace('bool local=host=="lab";','bool local=true;').Replace('127.0.0.1:1/announce',"$($Server):18880/announce").Replace('127.0.0.1',$Server).Replace('if(now>90)','if(now>300)')
 $code=$code.Replace('try{Run(test,r);}', 'try{Environment.SetEnvironmentVariable("FASTGO_CASE",test);Run(test,r);}')

 Set-Content pin none;Set-Content ready ok
 $cases="http1,http16,ed1,ed4"
 if($Pin){
  $addr=$Server
  $pin=$Pin.ToUpperInvariant()
   $config=& "$PSScriptRoot\server\runtime\python.exe" -I -B -c 'import ssl,http.client,hashlib,sys;c=ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT);c.check_hostname=False;c.verify_mode=ssl.CERT_NONE;h=http.client.HTTPSConnection(sys.argv[1],18904,context=c,timeout=10);h.connect();assert hashlib.sha256(h.sock.getpeercert(binary_form=True)).hexdigest().upper()==sys.argv[2];h.request("GET","/config.json");print(h.getresponse().read().decode())' $addr $pin
 if($LASTEXITCODE){throw 'Server verification'}
 $cfg=$config|ConvertFrom-Json
  if($cfg.ssh -notmatch '^ssh-rsa [A-Za-z0-9+/=]+$' -or $cfg.bt -notmatch '^[a-f0-9]{40}$' -or $cfg.mib -notin 16,64,256,512,1024,2048){throw 'Unexpected config'}
  "[$Server]:18905 $($cfg.ssh)"|Set-Content hostkey -Encoding ascii
   $src=(Get-Content Protocols.cs -Raw).Replace('--enable-dht=true --enable-peer-exchange=true','--enable-dht=false --enable-peer-exchange=false').Replace('-oBatchMode=yes','-F none -oUserKnownHostsFile=hostkey -oIdentitiesOnly=yes -oIdentityFile=none -oBatchMode=yes')
  Set-Content Protocols.cs $src
  Copy-Item "$build\lt","$build\aria2c.exe","$build\FastGoHost.exe" . -Recurse
  $engine=(Get-Content lt\engine.py -Raw).Replace('"enable_dht":True','"enable_dht":False').Replace('"0.0.0.0:0,[::]:0"','"0.0.0.0:0"')
  Set-Content lt\engine.py $engine
  $code=$code.Replace('if(j.External)j.RestoreLinkSize();',('if(test=="torrent"){j.quality="BT";j.url="http://HOST:18880/bench.torrent";}
  if(test=="sftp"){j.quality="SFTP";j.url="sftp://bench@HOST:18905/bench.bin";}
  if(j.External)j.RestoreLinkSize();').Replace('HOST',$Server))
  Set-Content pin $pin -NoNewline
  Set-Content ready $cfg.bt -NoNewline
  $cases="http1,http16,ed1,ed4,https1,ftp,ftps,sftp,bt1,torrent"
 }
 Set-Content Lan.cs $code
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /main:Bench /platform:x64 /optimize+ /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Lan.cs $files
 if($LASTEXITCODE){throw 'compile'}
 .\Lan.exe "http://$Server" 18880 $cfg.mib $Rounds $cases
 $rc=$LASTEXITCODE
 if($rc){throw "Check raw.csv"}
}finally{Pop-Location}


