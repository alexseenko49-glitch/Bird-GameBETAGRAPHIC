# BIRD GAME — Windows smoke test (CI only).
# GitHub's Windows runners have no GPU, so this copies the packaged game to a temp folder, adds Mesa3D's
# software OpenGL (llvmpipe) next to BirdGame.exe (TEST ONLY — never shipped), then:
#   1. runs BirdGame.exe --probe-gl            (OpenGL 3.3 context creation on Windows)
#   2. runs the game and saves screenshots of menu / bird select / gameplay
#   0. generates all maps with the x64 AND the x86 exe and compares the worlds (multiplayer depends on it; fails the build)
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

$exe = Join-Path $test "BirdGame.exe"
$failed = $false

# 0. World determinism: 64-bit and 32-bit players must stand in the same world (no GPU needed)
$x86 = $Package -replace "x64", "x86"
$worldsOk = $false
if ($x86 -ne $Package -and (Test-Path (Join-Path $x86 "BirdGame.exe"))) {
  $h64 = Join-Path $Out "world_x64.txt"; $h86 = Join-Path $Out "world_x86.txt"; $cmp = Join-Path $Out "world_compare.txt"
  Remove-Item $h64, $h86, "$h64.bin", "$h86.bin", $cmp -ErrorAction SilentlyContinue
  $exe86 = (Resolve-Path (Join-Path $x86 "BirdGame.exe")).Path
  function RunTool($file, $arguments) {
    $t = Start-Process -FilePath $file -ArgumentList $arguments -WorkingDirectory (Split-Path $file) -PassThru
    $null = $t.Handle # keeps ExitCode readable
    if (-not $t.WaitForExit(300000)) { try { $t.Kill() } catch {}; return -1 }
    return $t.ExitCode
  }
  $c64 = RunTool $exe @("--world-hash", "`"$h64`"")
  $c86 = RunTool $exe86 @("--world-hash", "`"$h86`"")
  $cc = -1
  if ($c64 -eq 0 -and $c86 -eq 0) { $cc = RunTool $exe @("--world-compare", "`"$h64`"", "`"$h86`"", "`"$cmp`"") }
  Log "world hash exit codes: x64 $c64, x86 $c86, compare $cc"
  foreach ($f in @($h64, $h86, $cmp)) { if (Test-Path $f) { Log (Get-Content $f -Raw) } }
  $worldsOk = ($cc -eq 0)
  Remove-Item "$h64.bin", "$h86.bin" -ErrorAction SilentlyContinue
} else { Log "x86 package not found: $x86" }
if ($worldsOk) { Log "WORLD DETERMINISM: PASS" }
else {
  Log "############ WORLD DETERMINISM: FAIL - x64 and x86 generate different maps (see DIFFERENT lines above) ############"
  Write-Host "::error::World determinism check failed: x64 and x86 builds generate different maps"
  $failed = $true
}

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

# 2b. Multiplayer: two real BirdGame.exe processes on this runner (host + client over loopback TCP).
#     Informational: a slow software renderer can make it time out, so it never fails the build;
#     the result line "MULTIPLAYER SMOKE: ..." is in smoke_log.txt.
$hostDir = Join-Path $env:RUNNER_TEMP "mp-host"; $clientDir = Join-Path $env:RUNNER_TEMP "mp-client"
New-Item -ItemType Directory -Force -Path $hostDir, $clientDir | Out-Null
$low = '{"SchemaVersion":2,"Language":"en","FirstRunCompleted":true,"Graphics":{"Preset":0,"ResolutionWidth":800,"ResolutionHeight":450,"ShadowQuality":0,"TextureQuality":0,"ViewDistance":250,"AntiAliasing":0,"EffectsQuality":0}}'
Set-Content -Path (Join-Path $hostDir "settings.json") -Value $low -Encoding ASCII
Set-Content -Path (Join-Path $clientDir "settings.json") -Value $low -Encoding ASCII
$ha = @("--width", "800", "--height", "450", "--windowed", "--data-dir", "`"$hostDir`"", "--scene", "game", "--bird", "eagle",
        "--set", "spawn=-410,0", "--set", "yaw=180", "--set", "mp=host", "--set", "mpname=Alice", "--set", "netlog=1", "--set", "servername=CI-Server",
        "--set", "port=47790", "--set", "sendchat=HelloFromHost", "--set", "sendchatat=24", "--set", "attackrepeat=1.2",
        "--shots", "12:`"$Out\win_mp_host.png`",30:`"$Out\win_mp_host_2.png`"", "--quit-after-shots")
$hp = Start-Process -FilePath $exe -ArgumentList $ha -WorkingDirectory $test -PassThru
Start-Sleep -Seconds 20
$ca = @("--width", "800", "--height", "450", "--windowed", "--data-dir", "`"$clientDir`"", "--scene", "game", "--bird", "toucan",
        "--set", "spawn=-410,-1.8", "--set", "yaw=0", "--set", "mp=join:127.0.0.1:47790", "--set", "mpname=Bob", "--set", "netlog=1",
        "--set", "sendchat=HiFromBob", "--set", "sendchatat=4", "--set", "attackrepeat=1.2", "--set", "playerlist=1",
        "--shots", "10:`"$Out\win_mp_client.png`",90:`"$Out\win_mp_client_after_host_left.png`"", "--quit-after-shots")
$cp = Start-Process -FilePath $exe -ArgumentList $ca -WorkingDirectory $test -PassThru
if (-not $hp.WaitForExit(600000)) { Log "mp host timed out"; try { $hp.Kill() } catch {} }
if (-not $cp.WaitForExit(600000)) { Log "mp client timed out"; try { $cp.Kill() } catch {} }
$hl = Join-Path $hostDir "birdgame.log"; $cl = Join-Path $clientDir "birdgame.log"
if (Test-Path $hl) { Copy-Item $hl (Join-Path $Out "mp_host.log") }
if (Test-Path $cl) { Copy-Item $cl (Join-Path $Out "mp_client.log") }
$checks = [ordered]@{
  "server started"      = ((Test-Path $hl) -and (Select-String -Path $hl -Pattern "Server 'CI-Server' \(ID [A-Z0-9]{4}-[A-Z0-9]{4}\) started" -Quiet))
  "client joined"       = ((Test-Path $hl) -and (Select-String -Path $hl -Pattern "player 1 'Bob' joined" -Quiet))
  "client connected"    = ((Test-Path $cl) -and (Select-String -Path $cl -Pattern "Connected to 'CI-Server'" -Quiet))
  "host sees client"    = ((Test-Path $hl) -and (Select-String -Path $hl -Pattern "'Bob' at" -Quiet))
  "client sees host"    = ((Test-Path $cl) -and (Select-String -Path $cl -Pattern "'Alice' at" -Quiet))
  "chat host->client"   = ((Test-Path $cl) -and (Select-String -Path $cl -Pattern "HelloFromHost" -Quiet))
  "server stopped"      = ((Test-Path $hl) -and (Select-String -Path $hl -Pattern "Server stopped" -Quiet))
}
foreach ($k in $checks.Keys) { Log ("  mp check: {0} = {1}" -f $k, $checks[$k]) }
if (($checks.Values | Where-Object { -not $_ }).Count -eq 0) { Log "MULTIPLAYER SMOKE: PASS" } else { Log "MULTIPLAYER SMOKE: INCOMPLETE (see mp_host.log / mp_client.log)" }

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
