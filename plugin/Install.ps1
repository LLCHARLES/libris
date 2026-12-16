param([string]$AltiumSystem,[switch]$CheckOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Installer.Common.ps1')
$consoleContext=Initialize-LibrarySearchConsole
try{
 Write-Host '正在校验 Libris安装包，请稍候…'
 $entries=@(Assert-LibrarySearchPayload)
 $release=Get-LibrarySearchRelease
 $manifest=Get-LibrarySearchHostManifest
 Write-Host '正在查找 Altium Designer…'
 if($AltiumSystem){Write-Host ('指定 AD System 目录：'+$AltiumSystem)}
 $system=Get-LibrarySearchSystem $AltiumSystem -NoDialog:$CheckOnly -RequirePayload
 $info=Get-LibrarySearchAdInfo $system
 Write-Host ('找到 AD'+$info.AdMajor+' / '+$info.AdVersion+'：'+$system)
 $target=Select-LibrarySearchHost $info $manifest
 Assert-LibrarySearchRuntime $info
 if([int]$target.AdMajor -ne [int]$info.AdMajor){Write-Host ('兼容安装：AD'+$info.AdMajor+' 使用 AD'+$target.AdMajor+' 适配器，请在此版本 AD 中自行验证。') -ForegroundColor Yellow}
 if($CheckOnly){Write-Host ('包校验通过。目标 AD'+$info.AdMajor+' / '+$info.AdVersion+'；宿主：'+[IO.Path]::GetFileName($target.Dll));exit 0}
 if(Get-Process X2 -ErrorAction SilentlyContinue){throw '请先保存工程并完全关闭所有 AD 实例，再安装。安装器不会关闭 AD。'}
 if(!(Test-LibrarySearchAdmin)){
  $elevatedExit=Start-LibrarySearchElevated $PSCommandPath $system
  if($elevatedExit -eq 0){
   Write-Host ('安装完成：Libris v0.1（内部版本 '+$release.Version+'） / AD'+$info.AdMajor) -ForegroundColor Green
   Write-Host '重新打开 AD，通过右下角 Panels → Libris 打开面板。'
  }
  exit $elevatedExit
 }
 $version=$release.Version
 $registration=Join-Path $system 'Libris.ins'
 if((Test-Path -LiteralPath $registration) -and (Get-Content -Raw -LiteralPath $registration) -notmatch "EditorName\s*=\s*'Libris'"){throw '同名注册文件属于其他插件，停止覆盖。'}
 # Legacy LibrarySearch registration: backed up into state and removed on
 # success so Panels shows only Libris; uninstall restores it.
 $legacyRegistrationPath=Join-Path $system 'LibrarySearch.ins'
 $legacyRegistration=$null
 if((Test-Path -LiteralPath $legacyRegistrationPath) -and (Get-Content -Raw -LiteralPath $legacyRegistrationPath) -match "EditorName\s*=\s*'LibrarySearch'"){$legacyRegistration=[IO.File]::ReadAllBytes($legacyRegistrationPath)}
 $payload=Join-Path $system ('Libris\'+$version+'-'+$release.RuntimeRevision)
 $stateFile=Join-Path $system 'Libris\install-state.json'
 $previousStateBytes=if(Test-Path -LiteralPath $stateFile){[IO.File]::ReadAllBytes($stateFile)}else{$null}
 $previousState=$null
 if($previousStateBytes){$previousState=[Text.Encoding]::UTF8.GetString($previousStateBytes).TrimStart([char]0xFEFF) | ConvertFrom-Json}
 $previousRegistration=if(Test-Path -LiteralPath $registration){[IO.File]::ReadAllBytes($registration)}else{$null}
 $sameInstall=$previousState -and $previousState.Version -eq $version -and $previousState.AdMajor -eq $info.AdMajor -and $previousRegistration -and (Get-FileHash -LiteralPath $registration).Hash -eq $previousState.RegistrationHash
 $sourceHost=Resolve-LibrarySearchPayloadPath $target.Dll
 $selectedCore=if($target.CorePath){$target.CorePath}else{$manifest.CorePath}
 $sourceCore=Resolve-LibrarySearchPayloadPath $selectedCore
 $sourceRegistration=Resolve-LibrarySearchPayloadPath $target.Registration
 $hostName=[IO.Path]::GetFileName($target.Dll);$coreName=[IO.Path]::GetFileName($selectedCore)
 $hostPath=Join-Path $system $hostName;$corePath=Join-Path $system $coreName
 $oldHost=if(Test-Path -LiteralPath $hostPath){[IO.File]::ReadAllBytes($hostPath)}else{$null}
 $oldCore=if(Test-Path -LiteralPath $corePath){[IO.File]::ReadAllBytes($corePath)}else{$null}
 # WebView2 managed assemblies + native loader go beside the core DLL.
 # AD's own copies (different hash) are left untouched and untracked;
 # only files we place (or already placed) are recorded for uninstall.
 $webView2Flavor=if($info.ManagedRuntime -eq 'netfx48'){'net462'}else{'netcore'}
 $webView2Plan=@()
 foreach($webView2File in @(@('Microsoft.Web.WebView2.Core.dll',('online\bin\webview2\'+$webView2Flavor+'\Microsoft.Web.WebView2.Core.dll')),@('Microsoft.Web.WebView2.WinForms.dll',('online\bin\webview2\'+$webView2Flavor+'\Microsoft.Web.WebView2.WinForms.dll')),@('WebView2Loader.dll','online\bin\webview2\WebView2Loader.dll'))){
  $entry=@($entries | Where-Object {$_.Path -eq $webView2File[1]})
  if($entry.Count -ne 1){throw ('校验清单缺少 WebView2 文件：'+$webView2File[1])}
  $targetPath=Join-Path $system $webView2File[0]
  $existingHash=if(Test-Path -LiteralPath $targetPath){(Get-FileHash -LiteralPath $targetPath).Hash}else{$null}
  $deploy=(!$existingHash -or $existingHash -eq $entry[0].SHA256)
  if(!$deploy){Write-Host ('AD 目录已有 '+$webView2File[0]+'，保留 AD 自带版本。')}
  $webView2Plan+=@{Name=$webView2File[0];SourcePath=(Resolve-LibrarySearchPayloadPath $webView2File[1]);TargetPath=$targetPath;SHA256=$entry[0].SHA256;Deploy=$deploy;OldBytes=if($existingHash){[IO.File]::ReadAllBytes($targetPath)}else{$null}}
 }
 # A rebuilt release may keep its public version. Reuse rollback state only
 # when both installed binaries already match this build.
 if($sameInstall){
  $sameInstall=$oldCore -and $oldHost -and (Get-FileHash -LiteralPath $corePath).Hash -eq $target.CoreSHA256 -and (Get-FileHash -LiteralPath $hostPath).Hash -eq $target.DllSHA256
 }
 $backup=Join-Path $system ('LibrisBackups\AD'+$info.AdMajor+'-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,6))
 New-Item -ItemType Directory -Force -Path $backup | Out-Null
 if($previousRegistration){[IO.File]::WriteAllBytes((Join-Path $backup 'Libris.ins'),$previousRegistration)}
 if($legacyRegistration){[IO.File]::WriteAllBytes((Join-Path $backup 'LibrarySearch.ins'),$legacyRegistration)}
 if($previousStateBytes){[IO.File]::WriteAllBytes((Join-Path $backup 'install-state.json'),$previousStateBytes)}
 if($oldHost){[IO.File]::WriteAllBytes((Join-Path $backup $hostName),$oldHost)}
 if($oldCore){[IO.File]::WriteAllBytes((Join-Path $backup $coreName),$oldCore)}
 $runtimeEntries=@($entries | Where-Object {$_.Path -match '^(online|docs|licenses|ui)\\' -or $_.Path -in @('README.md','THIRD-PARTY-NOTICES.md','Release.psd1')})
 $payloadConflict=$false
 if(Test-Path -LiteralPath $payload){
  foreach($entry in $runtimeEntries){$file=Join-Path $payload $entry.Path;if(!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file).Hash -ne $entry.SHA256){$payloadConflict=$true;break}}
 }
 if($payloadConflict){
  # Same public version rebuilt (local.x): back up the old runtime folder
  # instead of refusing, so double-click upgrade works.
  $payloadBackup=$payload+'.bak-'+(Get-Date -Format 'yyyyMMdd-HHmmss')
  Write-Host ('同版本运行目录内容不同，旧目录备份到：'+$payloadBackup) -ForegroundColor Yellow
  Move-Item -LiteralPath $payload -Destination $payloadBackup
 }
 if(!(Test-Path -LiteralPath $payload)){
  $parent=Split-Path $payload -Parent;New-Item -ItemType Directory -Force -Path $parent | Out-Null
  $stage=Join-Path $parent ('.install-'+[Guid]::NewGuid().ToString('N'))
  New-Item -ItemType Directory -Path $stage | Out-Null
  foreach($directory in @('online','docs','licenses','ui')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $directory) -Destination $stage -Recurse}
  foreach($file in @('README.md','THIRD-PARTY-NOTICES.md','Release.psd1','SHA256SUMS.json')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $stage}
  foreach($entry in $runtimeEntries){if((Get-FileHash -LiteralPath (Join-Path $stage $entry.Path)).Hash -ne $entry.SHA256){throw ('运行文件部署校验失败：'+$entry.Path)}}
  # Both paths are fixed children of the validated AD System/Libris.
  $prefix=[IO.Path]::GetFullPath($parent).TrimEnd('\')+'\'
  if(![IO.Path]::GetFullPath($stage).StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or ![IO.Path]::GetFullPath($payload).StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw 'Invalid deployment paths'}
  Move-Item -LiteralPath $stage -Destination $payload
 }
 $previousBinaries=@()
 foreach($pair in @(@($hostName,$oldHost),@($coreName,$oldCore))){if($null -ne $pair[1]){$previousBinaries+=@{Name=$pair[0];SHA256=(Get-FileHash -LiteralPath (Join-Path $backup $pair[0])).Hash}}}
 $state=[ordered]@{SchemaVersion=3;Version=$version;RuntimeRevision=$release.RuntimeRevision;WebView2Files=@($webView2Plan | Where-Object {$_.Deploy} | ForEach-Object {@{Name=$_.Name;SHA256=$_.SHA256}});System=$system;AdMajor=$info.AdMajor;AdVersion=$info.AdVersion;AdapterAdMajor=$target.AdMajor;CompatibilityTrial=([int]$target.AdMajor -ne [int]$info.AdMajor);HostDll=$hostName;CoreDll=$coreName;InstalledUtc=[DateTime]::UtcNow.ToString('o');RegistrationHash=$target.RegistrationSHA256;PreviousExists=[bool]($null -ne $previousRegistration);PreviousRegistration=if($null -ne $previousRegistration){[Convert]::ToBase64String($previousRegistration)}else{''};PreviousState=if($previousStateBytes){[Convert]::ToBase64String($previousStateBytes)}else{''};Backup=$backup;PreviousBinaries=$previousBinaries;LegacyRegistrationExists=[bool]($null -ne $legacyRegistration);LegacyRegistration=if($null -ne $legacyRegistration){[Convert]::ToBase64String($legacyRegistration)}else{''}}
 if($sameInstall){$state.PreviousExists=$previousState.PreviousExists;$state.PreviousRegistration=$previousState.PreviousRegistration;$state.PreviousState=$previousState.PreviousState;if($previousState.PSObject.Properties['LegacyRegistrationExists']){$state.LegacyRegistrationExists=$previousState.LegacyRegistrationExists;$state.LegacyRegistration=$previousState.LegacyRegistration}}
 if($sameInstall -and $previousState.SchemaVersion -eq 3){$state.Backup=$previousState.Backup;$state.PreviousBinaries=@($previousState.PreviousBinaries)}
 try{
  Copy-Item -LiteralPath $sourceCore -Destination $corePath -Force
  Copy-Item -LiteralPath $sourceHost -Destination $hostPath -Force
  if((Get-FileHash -LiteralPath $corePath).Hash -ne $target.CoreSHA256 -or (Get-FileHash -LiteralPath $hostPath).Hash -ne $target.DllSHA256){throw '宿主或核心 DLL 部署校验失败。'}
  Initialize-LibrarySearchInstalledBinary $corePath $target.CoreSHA256
  Initialize-LibrarySearchInstalledBinary $hostPath $target.DllSHA256
  foreach($webView2File in $webView2Plan){
   if(!$webView2File.Deploy){continue}
   Copy-Item -LiteralPath $webView2File.SourcePath -Destination $webView2File.TargetPath -Force
   Initialize-LibrarySearchInstalledBinary $webView2File.TargetPath $webView2File.SHA256
  }
  foreach($entry in $runtimeEntries){
   if([IO.Path]::GetExtension($entry.Path) -in @('.exe','.dll')){Initialize-LibrarySearchInstalledBinary (Join-Path $payload $entry.Path) $entry.SHA256}
  }
  Copy-Item -LiteralPath $sourceRegistration -Destination $registration -Force
  if((Get-FileHash -LiteralPath $registration).Hash -ne $target.RegistrationSHA256){throw '插件注册部署校验失败。'}
  if($legacyRegistration){Remove-Item -LiteralPath $legacyRegistrationPath -Force}
  $state | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 -LiteralPath $stateFile
 }catch{
  if($null -ne $previousRegistration){[IO.File]::WriteAllBytes($registration,$previousRegistration)}elseif(Test-Path -LiteralPath $registration){Remove-Item -LiteralPath $registration}
  if($null -ne $legacyRegistration){[IO.File]::WriteAllBytes($legacyRegistrationPath,$legacyRegistration)}
  if($null -ne $oldCore){[IO.File]::WriteAllBytes($corePath,$oldCore)}elseif(Test-Path -LiteralPath $corePath){Remove-Item -LiteralPath $corePath}
  if($null -ne $oldHost){[IO.File]::WriteAllBytes($hostPath,$oldHost)}elseif(Test-Path -LiteralPath $hostPath){Remove-Item -LiteralPath $hostPath}
  foreach($webView2File in $webView2Plan){
   if(!$webView2File.Deploy){continue}
   if($null -ne $webView2File.OldBytes){[IO.File]::WriteAllBytes($webView2File.TargetPath,$webView2File.OldBytes)}elseif(Test-Path -LiteralPath $webView2File.TargetPath){Remove-Item -LiteralPath $webView2File.TargetPath}
  }
  if($previousStateBytes){[IO.File]::WriteAllBytes($stateFile,$previousStateBytes)}elseif(Test-Path -LiteralPath $stateFile){Remove-Item -LiteralPath $stateFile}
  throw
 }
 Write-Host ('安装完成：Libris v0.1（内部版本 '+$version+'） / AD'+$info.AdMajor) -ForegroundColor Green
 Write-Host '重新打开 AD，通过右下角 Panels → Libris 打开面板。'
 Write-Host ('备份：'+$backup)
}catch{$msg=$_.Exception.Message;if(!$msg){$msg=[string]$_};Write-Host ('安装未完成：'+$msg) -ForegroundColor Red;Write-Host $_.ScriptStackTrace -ForegroundColor DarkRed;exit 1}
finally{Restore-LibrarySearchConsole $consoleContext}
