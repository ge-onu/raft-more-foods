# RaftMoreFoods.rmod 만들기 (Windows PowerShell)
# 사용: pwsh tools/build.ps1  -> dist/RaftMoreFoods.rmod
$root = Split-Path $PSScriptRoot -Parent
$b = Join-Path $root 'dist/build'; Remove-Item $b -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $b | Out-Null
Copy-Item (Join-Path $root 'src/*') $b
Get-ChildItem (Join-Path $root 'assets/icons/*.png') | Where-Object { $_.Name -ne 'paper.png' } | Copy-Item -Destination $b
Get-ChildItem (Join-Path $root 'assets/soups/*.png') | ForEach-Object { Copy-Item $_.FullName (Join-Path $b ('soup_' + $_.Name)) }
Get-ChildItem (Join-Path $root 'assets/models/*.glb') | ForEach-Object { Copy-Item $_.FullName (Join-Path $b ('model_' + $_.Name)) }
Get-ChildItem (Join-Path $root 'assets/plates/*.png') | Copy-Item -Destination $b
$zip = Join-Path $root 'dist/RaftMoreFoods.zip'; Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive (Join-Path $b '*') $zip
Move-Item $zip (Join-Path $root 'dist/RaftMoreFoods.rmod') -Force





