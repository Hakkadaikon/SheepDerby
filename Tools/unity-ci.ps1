# テストとビルドをまとめて実行する。Unity Hub を起動してから使うこと（ライセンス取得のため）。
#   powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step test|scene|build|build-mono|build-web|check
#   build: 配布版 (IL2CPP)。check: ビルドした exe を自動で操作し、画像と合否を TestResults\check に出す
param([ValidateSet('test', 'scene', 'build', 'build-mono', 'build-web', 'check')][string]$Step = 'test', [string]$Exe)
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$results = "$root\TestResults"
New-Item -ItemType Directory -Force "$root\Logs", $results | Out-Null

if ($Step -eq 'check') {
  if (-not $Exe) { $Exe = "$root\Build\SheepDerby\SheepDerby.exe" }
  if (-not (Test-Path $Exe)) { Write-Host "exe がありません。先に -Step build を実行してください: $Exe"; exit 1 }
  # 前回の合格を今回の結果と取り違えず、前回の設定と記録も引き継がないようにする
  if (Test-Path "$results\check") { Get-ChildItem "$results\check" -File | Remove-Item }
  $options = @('-capture', "`"$results\check`"", '-screen-fullscreen', '0', '-screen-width', '1600', '-screen-height', '900', '-logFile', "`"$root\Logs\player.log`"")
  $p = Start-Process $Exe -PassThru -ArgumentList $options
  $null = $p.Handle
  # 使ったメモリの最大も記録する（終わったあとでは読めないので、動いている間に見る）
  $peak = 0; $limit = (Get-Date).AddSeconds(300); $done = $false
  while (-not $done -and (Get-Date) -lt $limit) { $done = $p.WaitForExit(500); if (-not $done) { $p.Refresh(); $peak = [Math]::Max($peak, $p.PeakWorkingSet64) } }
  if (-not $done) { $p.Kill() }
  $report = @(Get-Content "$results\check\result.txt" -Encoding UTF8 -ErrorAction SilentlyContinue)
  $report
  "INFO メモリ（ワーキングセットの最大） $([Math]::Round($peak / 1MB))MB"
  if (-not $done) { Write-Host 'TIMEOUT'; exit 1 }
  # 途中で窓を閉じると終了コードは 0 になるので、最後まで進んだことも確かめる
  if ($report -notcontains 'PASSED') { Write-Host 'NOT PASSED'; exit 1 }
  exit $p.ExitCode
}

$version = ((Get-Content "$root\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion:') -split ':\s*')[1].Trim()
$unity = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
if (-not (Get-Process 'Unity Hub' -ErrorAction SilentlyContinue)) {
  Write-Host 'Unity Hub が動いていません。ライセンスを取得できないので、先に起動してください。'
  Write-Host '  ストア版: explorer.exe shell:AppsFolder\UnityTechnologies.UnityHub_2vrhnee42bhxm!UnityHub'
}
$log = "$root\Logs\$Step.log"
$a = @('-batchmode', '-projectPath', "`"$root`"", '-logFile', "`"$log`"")
$a += @('-buildTarget', $(if ($Step -eq 'build-web') { 'WebGL' } else { 'Win64' }))
switch ($Step) {
  'test'       { $a += @('-runTests', '-testPlatform', 'EditMode', '-testResults', "`"$results\editmode.xml`"") }
  'scene'      { $a += @('-quit', '-executeMethod', 'SheepDerby.Editor.SceneBuilder.Build') }
  'build'      { $a += @('-quit', '-executeMethod', 'SheepDerby.Editor.BuildScript.BuildIl2Cpp') }
  'build-mono' { $a += @('-quit', '-executeMethod', 'SheepDerby.Editor.BuildScript.BuildMono') }
  'build-web'  { $a += @('-quit', '-executeMethod', 'SheepDerby.Editor.BuildScript.BuildWeb') }
}
if ($Step -eq 'test' -and (Test-Path "$results\editmode.xml")) { Remove-Item "$results\editmode.xml" }
$p = Start-Process $unity -PassThru -Wait -ArgumentList $a
Get-Content $log -Encoding UTF8 | Where-Object { $_ -match 'error CS\d+|\[SD\]|No valid Unity|Exception:' } | Select-Object -Unique
if ($Step -eq 'test' -and (Test-Path "$results\editmode.xml")) {
  $r = ([xml](Get-Content "$results\editmode.xml" -Encoding UTF8)).'test-run'
  "total=$($r.total) passed=$($r.passed) failed=$($r.failed)"
}
exit $p.ExitCode
