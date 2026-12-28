param([Parameter(Mandatory)][string]$Csv,[int]$Rounds=1,[int]$Nodes=4)
$ErrorActionPreference='Stop'
if($Rounds -lt 1 -or $Rounds -gt 4 -or $Nodes -lt 1 -or $Nodes -gt 4){throw 'Unsupported rounds or node count'}
$rows=Import-Csv -LiteralPath $Csv
$cases=@('http1','http16','ed1','ed4','https1','ftp','ftps','sftp','bt1','torrent')
if($Nodes -gt 1){$cases+="bt$Nodes"}
$failed=@()
'|测试项|预热 MiB/s|正式轮均速 MiB/s|校验通过 / 预期|'
'|---|---:|---:|---:|'
foreach($case in $cases){
 $subset=@($rows|Where-Object Case -eq $case)
 $valid=0
 $warm='—'
 $rates=@()
 foreach($round in 0..$Rounds){
  $one=@($subset|Where-Object Round -eq $round)
  if($one.Count -ne 1 -or $one[0].Valid -ne 'True'){continue}
  $rate=[double]::Parse($one[0].MiBps,[cultureinfo]::InvariantCulture)
  if($rate -le 0 -or [double]::IsNaN($rate) -or [double]::IsInfinity($rate)){continue}
  $valid++
  if($round -eq 0){$warm=$rate}else{$rates+=$rate}
 }
 $mean='—'
 if($rates.Count -eq $Rounds){$mean=[math]::Round(($rates|Measure-Object -Average).Average,2)}
 if($subset.Count -ne ($Rounds+1) -or $valid -ne ($Rounds+1)){$failed+=$case}
 "|$case|$warm|$mean|$valid / $($Rounds+1)|"
}
if($failed.Count){throw ("Missing, duplicate or invalid results: "+($failed -join ', '))}
