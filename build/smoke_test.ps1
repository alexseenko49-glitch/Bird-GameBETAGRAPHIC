# BIRD GAME — Windows smoke test (CI only).
# GitHub's Windows runners have no GPU, so this copies the packaged game to a temp folder, adds Mesa3D's
# software OpenGL (llvmpipe) next to BirdGame.exe (TEST ONLY — never shipped), then:
#   1. runs BirdGame.exe --probe-gl            (OpenGL 3.3 context creation on Windows)
#   2. runs the game and saves screenshots of menu / bird select / gameplay
#   3. captures launcher screenshots (main screen + setup wizard pages)
param([string]$Package, [string]$Out)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$log = Join-Path $Out "smoke_log.txt"
function Log($m) { $m | Tee-Object -FilePath $log -Append }

$test = Join-Path $env:RUNNER_TEMP "birdgame-smoke"
if (Test-Path $test) { Remove-Item -Recurse -Force $test }
Copy-Item -Recurse $Package $test

# --- Mesa3D for Windows (software rasterizer) ---
$rel = Invoke-RestMethod -Headers @{ "User-Agent" = "birdgame-ci" } "https://api.github.com/repos/pal1000/mesa-dist-win/releases/latest"
$asset = $rel.assets | Where-Object { $_.name -like "*release-msvc.7z" } | Select-Object -First 1
if (-not $asset) { $asset = $rel.assets | Where-Object { $_.name -like "*release-mingw.7z" } | Select-Object -First 1 }
Log "Mesa package: $($asset.name)"
$archive = Join-Path $env:RUNNER_TEMP "mesa.7z"
Invoke-WebRequest -Headers @{ "User-Agent" = "birdgame-ci" } $asset.browser_download_url -OutFile $archive
& 7z x $archive "-o$env:RUNNER_TEMP\mesa" -y | Out-Null
Copy-Item "$env:RUNNER_TEMP\mesa\x64\*.dll" $test
$env:GALLIUM_DRIVER = "llvmpipe"
$env:BIRDGAME_DATA_DIR = Join-Path $env:RUNNER_TEMP "birdgame-data"

$exe = Join-Path $test "BirdGame.exe"
$failed = $false

# 1. OpenGL probe
$probe = Join-Path $Out "glprobe.txt"
$p = Start-Process -FilePath $exe -ArgumentList @("--probe-gl", "`"$probe`"") -WorkingDirectory $test -PassThru -Wait
Log "probe exit code: $($p.ExitCode)"
if (Test-Path $probe) { Log (Get-Content $probe -Raw) } else { Log "no probe output"; $failed = $true }

# 2. Game screenshots
function Shoot($name, $extra, $timeout) {
  $a = @("--width", "1024", "--height", "640", "--windowed") + $extra + @("--quit-after-shots")
  $proc = Start-Process -FilePath $exe -ArgumentList $a -WorkingDirectory $test -PassThru
  if (-not $proc.WaitForExit($timeout * 1000)) { Log "$name timed out"; try { $proc.Kill() } catch {} ; return $false }
  Log "$name exit code: $($proc.ExitCode)"
  return ($proc.ExitCode -eq 0)
}
if (-not (Shoot "menu" @("--scene", "menu", "--shots", "12:`"$Out\win_menu.png`"") 240)) { $failed = $true }
Shoot "select" @("--scene", "select", "--shots", "10:`"$Out\win_select.png`"") 240 | Out-Null
Shoot "game" @("--scene", "game", "--bird", "eagle", "--shots", "20:`"$Out\win_game.png`"") 300 | Out-Null
$gameLog = Join-Path $env:BIRDGAME_DATA_DIR "birdgame.log"
if (Test-Path $gameLog) { Copy-Item $gameLog (Join-Path $Out "birdgame.log") }

# 3. Launcher screenshots (no GPU needed)
$launcher = Join-Path $test "BIRD GAME LAUNCHER.exe"
foreach ($s in @(@("--screenshot-wizard", "0", "$Out\launcher_setup_language.png"),
                 @("--screenshot-wizard", "1", "$Out\launcher_setup_syscheck.png"),
                 @("--screenshot-wizard", "2", "$Out\launcher_setup_graphics.png"),
                 @("--screenshot", "$Out\launcher_main.png"),
                 @("--lang", "ru", "--screenshot", "$Out\launcher_main_ru.png"))) {
  $q = Start-Process -FilePath $launcher -ArgumentList ($s | ForEach-Object { "`"$_`"" }) -WorkingDirectory $test -PassThru
  if (-not $q.WaitForExit(90000)) { try { $q.Kill() } catch {}; Log "launcher screenshot timed out: $s" }
}
Get-ChildItem $Out | ForEach-Object { Log $_.Name }
if ($failed) { exit 1 }
