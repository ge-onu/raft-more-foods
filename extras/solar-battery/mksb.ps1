param([string]$ver = "0.1.0")
$Root='C:\Users\ggyoo\.aside\u\0\sessions\2026-11-17_fTZN3ORheg22iqXw\tmp\raft'; $W='\\wsl.localhost\Ubuntu\home\geonu\workspace\raft-more-foods\extras\solar-battery'; $dc="$Root\decomp"
$chk = pwsh -NoProfile -File "$dc\check_real.ps1" -d $dc -src "$W\src\AdvancedSolarBattery.cs"
"$chk"
if ("$chk" -notmatch 'errors: 0') { exit 1 }
$mi = Get-Content "$W\src\modinfo.json" -Raw; $mi = $mi -replace '"version": "\d+\.\d+\.\d+"',('"version": "' + $ver + '"'); [IO.File]::WriteAllText("$W\src\modinfo.json",$mi,[Text.UTF8Encoding]::new($false))
$B="$Root\build_sb"; Remove-Item $B -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $B | Out-Null
Copy-Item "$W\src\*" $B
$out="$Root\AdvancedSolarBattery.zip"; Remove-Item $out -ErrorAction SilentlyContinue; Compress-Archive "$B\*" $out
Copy-Item $out 'D:\SteamLibrary\steamapps\common\Raft\mods\AdvancedSolarBattery.rmod' -Force -ErrorAction Stop; "installed sb $ver " + (Get-Item $out).Length