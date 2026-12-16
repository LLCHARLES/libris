param([string]$AltiumSystem,[switch]$CheckOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Installer.Common.ps1')
$consoleContext=Initialize-LibrarySearchConsole
try{
 Write-Host '正在检查 Libris安装记录，请稍候…'
 $release=Get-LibrarySearchRelease
 $system=Get-LibrarySearchSystem $AltiumSystem -NoDialog:$CheckOnly
 $info=Get-LibrarySearchAdInfo $system
 $stateFile=Join-Path $system 'Libris\install-state.json'
 if(!(Test-Path -LiteralPath $stateFile)){throw '未找到此目录的安装记录。'}
 $currentStateBytes=[IO.File]::ReadAllBytes($stateFile)
 $state=Get-Content -Raw -Encoding UTF8 -LiteralPath $stateFile | ConvertFrom-Json
 if($state.SchemaVersion -notin @(2,3) -or $state.Version -ne $release.Version -or $state.AdMajor -ne $info.AdMajor -or ![string]::Equals($state.System,$system,[StringComparison]::OrdinalIgnoreCase)){throw '安装记录与当前插件版本、AD 版本或目录不符。'}
 $registration=Join-Path $system 'Libris.ins'
 if(!(Test-Path -LiteralPath $registration) -or (Get-FileHash -LiteralPath $registration).Hash -ne $state.RegistrationHash){throw '插件注册文件已变化，请检查备份；本次不覆盖。'}
 $currentRegistration=[IO.File]::ReadAllBytes($registration)
 $legacyRegistrationPath=Join-Path $system 'LibrarySearch.ins'
 $legacyRegistration=if($state.PSObject.Properties['LegacyRegistrationExists'] -and $state.LegacyRegistrationExists){[Convert]::FromBase64String($state.LegacyRegistration)}else{$null}
 $currentLegacyRegistration=if(Test-Path -LiteralPath $legacyRegistrationPath){[IO.File]::ReadAllBytes($legacyRegistrationPath)}else{$null}
 $previousRegistration=if($state.PreviousExists){[Convert]::FromBase64String($state.PreviousRegistration)}else{$null}
 $previousState=if($state.PreviousState){[Convert]::FromBase64String($state.PreviousState)}else{$null}
 if($previousState){
  $previousInfo=[Text.Encoding]::UTF8.GetString($previousState).TrimStart([char]0xFEFF) | ConvertFrom-Json
  if(![string]::Equals($previousInfo.System,$system,[StringComparison]::OrdinalIgnoreCase)){throw '旧安装记录目录不匹配，停止回退。'}
 }
 $restore=@()
 if($state.SchemaVersion -eq 3 -and @($state.PreviousBinaries).Count -gt 0){
  $boundaries=@('LibrisBackups','LibrarySearchBackups') | ForEach-Object {[IO.Path]::GetFullPath((Join-Path $system $_)).TrimEnd('\')+'\'}
  $backup=[IO.Path]::GetFullPath($state.Backup)
  if(!@($boundaries | Where-Object {$backup.StartsWith($_,[StringComparison]::OrdinalIgnoreCase)}).Count){throw '旧程序备份路径不在本 AD 目录内。'}
  foreach($entry in $state.PreviousBinaries){
   if($entry.Name -notin @($state.HostDll,$state.CoreDll) -or [IO.Path]::GetFileName($entry.Name) -cne $entry.Name){throw '旧程序备份名称无效。'}
   $saved=Join-Path $backup $entry.Name;$current=Join-Path $system $entry.Name
   if(!(Test-Path -LiteralPath $saved) -or (Get-FileHash -LiteralPath $saved).Hash -ne $entry.SHA256){throw '旧程序备份校验失败，停止回退。'}
   $restore+=@{Path=$current;Previous=[IO.File]::ReadAllBytes($saved);Current=if(Test-Path -LiteralPath $current){[IO.File]::ReadAllBytes($current)}else{$null}}
  }
 }
 if($CheckOnly){Write-Host ('AD'+$info.AdMajor+' 回退条件检查通过。');exit 0}
 if(Get-Process X2 -ErrorAction SilentlyContinue){throw '请先保存工程并完全关闭所有 AD 实例。'}
 if(!(Test-LibrarySearchAdmin)){exit (Start-LibrarySearchElevated $PSCommandPath $system)}
 try{
  foreach($item in $restore){[IO.File]::WriteAllBytes($item.Path,$item.Previous)}
  if($state.PreviousExists){[IO.File]::WriteAllBytes($registration,$previousRegistration)}else{Remove-Item -LiteralPath $registration}
  if($legacyRegistration){[IO.File]::WriteAllBytes($legacyRegistrationPath,$legacyRegistration)}
  if($previousState){[IO.File]::WriteAllBytes($stateFile,$previousState)}else{Remove-Item -LiteralPath $stateFile}
 }catch{foreach($item in $restore){if($null -ne $item.Current){[IO.File]::WriteAllBytes($item.Path,$item.Current)}};[IO.File]::WriteAllBytes($registration,$currentRegistration);if($null -ne $currentLegacyRegistration){[IO.File]::WriteAllBytes($legacyRegistrationPath,$currentLegacyRegistration)}elseif(Test-Path -LiteralPath $legacyRegistrationPath){Remove-Item -LiteralPath $legacyRegistrationPath};[IO.File]::WriteAllBytes($stateFile,$currentStateBytes);throw}
 # Clean up what this version deployed: WebView2 files beside the core
 # (only ours, hash-checked, and not needed by the restored previous
 # install) and this version's ui folder. User data is never touched.
 try{
  $previousWebView2=@()
  if($previousState){$previousWebView2=@($previousInfo.WebView2Files)}
  foreach($webView2File in @($state.WebView2Files)){
   if($webView2File.Name -notin @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll')){continue}
   if(@($previousWebView2 | Where-Object {$_.Name -eq $webView2File.Name -and $_.SHA256 -eq $webView2File.SHA256}).Count -gt 0){continue}
   $webView2Path=Join-Path $system $webView2File.Name
   if((Test-Path -LiteralPath $webView2Path) -and (Get-FileHash -LiteralPath $webView2Path).Hash -eq $webView2File.SHA256){Remove-Item -LiteralPath $webView2Path -Force}
  }
  $runtimeRevision=if($state.RuntimeRevision){$state.RuntimeRevision}else{$release.RuntimeRevision}
  $uiPath=[IO.Path]::GetFullPath((Join-Path $system ('Libris\'+$state.Version+'-'+$runtimeRevision+'\ui')))
  $betaBoundary=[IO.Path]::GetFullPath((Join-Path $system 'Libris')).TrimEnd('\')+'\'
  if($uiPath.StartsWith($betaBoundary,[StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $uiPath -PathType Container)){Remove-Item -LiteralPath $uiPath -Recurse -Force}
 }catch{Write-Host ('WebView2/ui 清理未完成：'+$_.Exception.Message) -ForegroundColor Yellow}
 Write-Host '已恢复安装前的插件注册和安装记录。重新打开 AD 后生效。'
 Write-Host '各 AD 安装目录独立处理；用户工程、元件库、日志及程序备份均保留。'
}catch{Write-Host ('未完成回退：'+$_.Exception.Message) -ForegroundColor Red;exit 1}
finally{Restore-LibrarySearchConsole $consoleContext}
