$ErrorActionPreference='Stop'
$prefix='FastGoTest'+[guid]::NewGuid().ToString('N')
# Use unique, temporary URL schemes. Never write the actual magnet or ed2k keys.
$a=$prefix+'a'
$b=$prefix+'b'
$source=(Get-Content "$PSScriptRoot\Registration.cs" -Raw).Replace('"magnet","ed2k"',('"'+$a+'","'+$b+'"')).Replace('class Registration','class '+$prefix)
$type=Add-Type -TypeDefinition $source -PassThru
$base='HKCU:\Software\Classes'
$dir=Join-Path $env:TEMP 'test installation'
try{
 New-Item "$base\$a" -Value other | Out-Null
 $type::AddLinks($dir)
 if((Get-Item "$base\$a").GetValue('') -ne 'other'){throw 'Changed another handler'}
 $path="$base\$b\shell\open\command"
 if((Get-Item $path).GetValue('') -ne ('"'+$dir+'\FastGo.exe" --link "%1"')){throw 'Command quoting'}
 $type::RemoveLinks($dir+'2')
 if(!(Test-Path $path)){throw 'Removed foreign handler'}
 $type::RemoveLinks($dir)
 if(Test-Path "$base\$b"){throw 'Owned handler left behind'}
 'PASS default protection, quoting, uninstall ownership'
}finally{
 foreach($name in $a,$b){
  if($name -notmatch '^FastGoTest[0-9a-f]{32}[ab]$'){throw 'Invalid test key'}
  $key="HKCU:\Software\Classes\$name"
  if(Test-Path -LiteralPath $key){Remove-Item -LiteralPath $key -Recurse -Force}
 }
}
