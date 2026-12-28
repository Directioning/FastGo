#Requires -RunAsAdministrator
$ErrorActionPreference='Stop'
$local=[ipaddress](Read-Host '专线 Windows 网卡的内网 IPv4')
$remote=[ipaddress](Read-Host '开发电脑的出口公网 IPv4')
if($local.AddressFamily -ne 'InterNetwork' -or $remote.AddressFamily -ne 'InterNetwork' -or $remote.ToString() -match '^(0|127|10|192\.168|169\.254)\.' ){throw '请核实地址'}
Get-NetIPAddress -IPAddress $local.ToString() -ErrorAction Stop|Out-Null
$name='FastGo-WAN-Benchmark-Temporary'
$bt=Read-Host 'BT 节点数 1 到 4，回车默认 1'
if(!$bt){$bt='1'}
if($bt -notmatch '^[1-4]$'){throw 'BT 节点数必须为 1 到 4'}
$ports=@('18880-18886','18904-18905','18920-18923')+(18910..(18909+[int]$bt))
New-NetFirewallRule -Name $name -DisplayName $name -Direction Inbound -Action Allow -Protocol TCP -LocalPort $ports -RemoteAddress $remote.ToString() -LocalAddress $local.ToString()|Out-Null
try{Read-Host '请单独双击测速程序，测试结束后回这里按回车撤销临时规则'}
finally{Remove-NetFirewallRule -Name $name}




