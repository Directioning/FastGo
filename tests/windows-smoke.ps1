# Windows desktop, PowerShell 7, Node 22+, Playwright, Chrome and Edge.
# Run from the repository with: pwsh -File tests/windows-smoke.ps1
$ErrorActionPreference='Stop'
$source=Split-Path $PSScriptRoot
$id=[guid]::NewGuid().ToString('N')
$root=Join-Path $source "smoke-$id"
$hostName="com.fastgo.test$id"
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
function Read-TestWindows($proc){
$condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc.Id)
[System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children,$condition)
}
function Start-TestForm {
$p=Start-Process "$pwd\FastGo.exe" -WindowStyle Hidden -PassThru
$script:app=$p
$p.WaitForInputIdle(5000)|Out-Null
Start-Sleep -Milliseconds 1600
$p
}

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class FormTest {
[DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
[DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder s,int n);
delegate bool Callback(IntPtr h,IntPtr x);
[DllImport("user32.dll")] static extern bool EnumThreadWindows(int tid,Callback c, IntPtr x);
public static void Close(int tid){ EnumThreadWindows(tid,delegate(IntPtr h,IntPtr x){var s=new System.Text.StringBuilder(128);GetWindowText(h,s,128);if(s.ToString().StartsWith("FastGo"))PostMessage(h,16,IntPtr.Zero,IntPtr.Zero);return true;},IntPtr.Zero);}
}
'@
function Close-TestForm($proc){
if($proc.Path -ne "$pwd\FastGo.exe"){throw 'pid'}
$proc.Threads | ForEach-Object {[FormTest]::Close($_.Id)}
if(!$proc.WaitForExit(6000)){throw 'Test instance did not close'}
}

function Test-Browser($channel,$vendor) {
  $key="HKCU:\Software\$vendor\NativeMessagingHosts\$hostName"
  if(Test-Path $key){throw 'Unexpected native host registration'}
  New-Item $key -Value "$root\host.json" | Out-Null
  try {
    & node "$PSScriptRoot\browser.cjs" $channel
    if($LASTEXITCODE){throw "$channel failed"}
  } finally {
    if((Get-Item $key).GetValue('') -eq "$root\host.json"){Remove-Item -LiteralPath $key}
  }
}

New-Item -ItemType Directory $root | Out-Null
Push-Location $root
$app=$null
try {
  Copy-Item "$source\*.cs","$source\FastGo.ico","$source\build.cmd" -Destination .
  Copy-Item "$source\Extension" . -Recurse
  $code=[IO.File]::ReadAllText("$root\App.cs")
  foreach($symbol in 'FastBox_q_v13','FastGo_Show_2'){
    if(!$code.Contains($symbol)){throw "Missing $symbol"}
    $code=$code.Replace($symbol,$symbol+$id)
  }
  $code=$code.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FastGo","log"','Application.StartupPath,"isolated-log"')
  if(!$code.Contains('Application.StartupPath,"isolated-log"')){throw 'Log isolation failed'}
  [IO.File]::WriteAllText("$root\App.cs",$code)
  .\build.cmd
  if($LASTEXITCODE){throw 'Test build failed'}
  New-Item files -ItemType Directory | Out-Null
  Set-Content clipboard.off 1
  @{Tray=$false;Workers=4;Parallel=2;Folder="$root\files";English=$false;Notify=$false} |
    ConvertTo-Json | Set-Content preferences.json -Encoding utf8

  $app=Start-TestForm
  $lock=[IO.File]::Open("$root\preferences.json",'Open','ReadWrite','None')
  try { Close-TestForm $app } finally { $lock.Dispose() }
  if(!(Test-Path isolated-log\exit.pending) -or (Get-Content isolated-log\exit.log -Raw) -notmatch 'StoreSettings IOException'){throw 'Expected save failure'}
  $app=Start-TestForm
  $dialog=Read-TestWindows $app | Where-Object {$_.Current.ClassName -eq '#32770'} | Select-Object -First 1
  if(!$dialog){throw 'Expected exit warning'}
  $items=$dialog.FindAll([System.Windows.Automation.TreeScope]::Children,[System.Windows.Automation.Condition]::TrueCondition)
  $message='上次退出时设置未保存成功，请检查磁盘空间和目录权限。'
  if($message -notin ($items | ForEach-Object {$_.Current.Name})){throw 'Wrong warning text'}
  $ok=$items | Where-Object {$_.Current.Name -eq '确定'}
  $ok.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
  if(Test-Path isolated-log\exit.pending){throw 'Warning still pending'}
  Write-Output "PASS $message"

  # Only the disposable extension copy records native replies.
  $worker="$root\Extension\worker.js"
  $js=[IO.File]::ReadAllText($worker).Replace('com.fastbox.desktop',$hostName).Replace('{kind,url,page}))?.ok','{kind,url,page}).then(r=>{(globalThis.receipts??=[]).push(r);return r}))?.ok')
  if(!$js.Contains($hostName) -or !$js.Contains('globalThis.receipts')){throw 'Worker isolation failed'}
  [IO.File]::WriteAllText($worker,$js)
  @{name=$hostName;description='FastGo local regression';path="$root\FastGoHost.exe";type='stdio'
    allowed_origins=@('chrome-extension://memmfgejnelbjifolhapmjggejbadcfp/')} |
    ConvertTo-Json | Set-Content host.json -Encoding utf8
  Test-Browser chrome 'Google\Chrome'
  Test-Browser msedge 'Microsoft\Edge'
} finally {
  Pop-Location
  if($app -and !$app.HasExited){
    if($app.Path -ne "$root\FastGo.exe"){throw 'Unexpected process'}
    $app.Threads | ForEach-Object {[FormTest]::Close($_.Id)}
    if(!$app.WaitForExit(6000)){throw "Test instance still active in $root"}
  }
  if((Resolve-Path -LiteralPath $root).Path -eq (Join-Path $source "smoke-$id") -and !(Get-Item $root).LinkType){
    Remove-Item -LiteralPath $root -Recurse -Force
  }
}
