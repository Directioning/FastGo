param([ValidatePattern("^[a-fA-F0-9]{64}$")][string]$Pin,[Parameter(Mandatory)][string]$Server,[ValidateRange(1,4)][int]$Rounds=1,[switch]$Compare,[switch]$Baseline,[switch]$InspectPeers,[switch]$BlockPicker,[switch]$Matrix)
$BuildPath="$env:LOCALAPPDATA\Programs\FastGo-2.0\FastGo"
$ErrorActionPreference='Stop'
$ip=[IPAddress]::Parse($Server)
if($ip.ToString() -ne $Server -or $ip.AddressFamily -ne "InterNetwork"){throw "Expected IPv4"}
$cfg=Invoke-RestMethod "http://$($Server):18880/config.json" -TimeoutSec 6 -NoProxy -MaximumRedirection 0
if($cfg -is [string]){$cfg=$cfg|ConvertFrom-Json}
if($cfg.wan -ne 1 -or $cfg.nodes -ne 4 -or [string]$cfg.mib -notmatch "^(16|64|256|512|1024|2048)$"){throw "Wrong server"}
$build=(Resolve-Path $BuildPath).Path
$dir=New-Item -ItemType Directory "$PSScriptRoot\Reports\gigabit-$([guid]::NewGuid().ToString('N'))"
$dir.FullName
Push-Location $dir
try{
 Copy-Item "$build\FastGo.exe" .
 $code=(Get-Content "$PSScriptRoot\Bench.cs" -Raw).Replace('bool local=host=="lab";','bool local=true;').Replace('127.0.0.1:1/announce',"$($Server):18880/announce").Replace('127.0.0.1',$Server).Replace('if(now>90)','if(now>300)')
 $code=$code.Replace('try{Run(test,r);}', 'try{Environment.SetEnvironmentVariable("FASTGO_CASE",test);Run(test,r);}')

 Set-Content pin none;Set-Content ready ok
 $loopFixture=$Server -eq "127.0.0.1" -and $cfg.mib -eq 16 -and $cfg.bt -eq "3569a40ca693926a37d15dfb66a87fee86ee717d"
 if(!$loopFixture -and ($cfg.mib -ne 256 -or $cfg.bt -ne "7dac7c1d690865f7ded473a095a65c88d609945e")){throw "Unexpected fixture"}
 if($loopFixture -or $cfg.mib -eq 256){
  Copy-Item "$build\lt","$build\aria2c.exe","$build\FastGoHost.exe" . -Recurse
  $engine=(Get-Content lt\engine.py -Raw).Replace('"enable_dht":True','"enable_dht":False').Replace('"0.0.0.0:0,[::]:0"','"0.0.0.0:0"')
  if($null -ne $cfg.bt_count -and [string]$cfg.bt_count -notmatch '^[1-4]$'){throw 'Invalid BT node count'}
  if($cfg.bt_count -gt 1){

   $code=$code.Replace('Job.Turbo=!test.Contains("eco");','Job.Turbo=!test.Contains("eco");j.btMultiPort=test=="torrent";')
   $code=$code.Replace('for(int k=0;k<(test=="bt1"?1:4);k++)','if(test=="bt1")j.url=j.url.Split(new[]{"&tr="},StringSplitOptions.None)[0]+"&tr=http://127.0.0.1:1/announce";for(int k=0;k<(test=="bt1"?1:4);k++)')
   $code=$code.Replace('test=="bt1"?1:4','test=="bt1"?1:'+[int]$cfg.bt_count)
  }
  if($InspectPeers){
   $diag=@"
                with open('peer-samples.csv','a',encoding='ascii') as trace:
                    for peer in h.get_peer_info():
                        if peer.ip[1] in range(18910,18914):
                            print(os.getpid(),round(now-start,3),peer.ip[1]-18910,peer.total_download,peer.rtt,peer.download_queue_length,int(bool(peer.flags & lt.peer_info.remote_choked)),file=trace,sep=',')
                previous=current
"@
   $engine=$engine.Replace('                previous=current',$diag)
   if(!$engine.Contains('peer-samples.csv')){throw 'Missing measurement point'}
  }
  if($BlockPicker){
   $engine=$engine.Replace('    h=sess.add_torrent(p)','    if multiport:sess.apply_settings({"whole_pieces_threshold":0})'+[char]10+'    h=sess.add_torrent(p)')
  }
  Set-Content lt\engine.py $engine
  $code=$code.Replace('if(j.External)j.RestoreLinkSize();',('if(test=="torrent"){j.quality="BT";j.url="http://HOST:18880/bench.torrent";}
  if(test=="sftp"){j.quality="SFTP";j.url="sftp://bench@HOST:18905/bench.bin";}
  if(j.External)j.RestoreLinkSize();').Replace('HOST',$Server))
  Set-Content pin none -NoNewline
  Set-Content ready $cfg.bt -NoNewline
  $cases="torrent,bt1"
  if($cfg.bt_count -gt 1){$cases+=",bt"+[int]$cfg.bt_count}
 }
 $code=$code.Replace('if(test.StartsWith("bt")){var match','if(test.StartsWith("bt")&&j.quality!="BT"){var match').Replace('if(test.StartsWith("bt")&&j.peerStats!=null)','if(j.quality=="BT"&&j.peerStats!=null)').Replace('if(now-prev>=.1){','if(now-prev>=1){File.AppendAllText("progress.csv",test+","+round+","+now+","+b+","+j.peerStats+Environment.NewLine);')
 if($Compare){
  if($cfg.bt_count -ne 4){throw 'Select four BT nodes'}
  $cases=if($InspectPeers){"bt4,torrent"}else{"bt1,bt4,torrent"}
  $code=[regex]::Replace($code,'foreach\(string test in args\[4\].Split\(.*?\)\)\{\s*for\(int r=0;r<=int.Parse\(args\[3\]\);r\+\+\)\{',"for(int r=0;r<=int.Parse(args[3]);r++){foreach(string test in args[4].Split(',')){")
 }
 if($Matrix){if(!$Compare -or !$InspectPeers){throw "Comparison diagnostics required"};$cases="http1,bt1,http16,bt4,torrent"}
 if($Baseline){$cases='http1,http16'}
 Set-Content Lan.cs $code
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /r:FastGo.exe /main:Bench /platform:x64 /optimize+ /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Lan.cs
 if($LASTEXITCODE){throw 'compile'}
 .\Lan.exe "http://$Server" 18880 $cfg.mib $Rounds $cases
 $rc=$LASTEXITCODE
 if($rc){throw "Check raw.csv"}
}finally{Pop-Location}













