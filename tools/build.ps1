# RaftMoreFoods.rmod 만들기 (Windows PowerShell)
# 사용: pwsh -ExecutionPolicy Bypass -File tools/build.ps1  -> dist/RaftMoreFoods.rmod
$root = Split-Path $PSScriptRoot -Parent
$b = Join-Path $root 'dist/build'; Remove-Item $b -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $b | Out-Null
Copy-Item (Join-Path $root 'src/*') $b
Get-ChildItem (Join-Path $root 'assets/icons/*.png') | Where-Object { $_.Name -ne 'paper.png' } | Copy-Item -Destination $b
Get-ChildItem (Join-Path $root 'assets/soups/*.png') | ForEach-Object { Copy-Item $_.FullName (Join-Path $b ('soup_' + $_.Name)) }
Get-ChildItem (Join-Path $root 'assets/models/*.glb') | ForEach-Object { Copy-Item $_.FullName (Join-Path $b ('model_' + $_.Name)) }
# 0.8~0.11에 더한 요리·재료·통발·보상의 아이콘과 3D 모델
Get-ChildItem (Join-Path $root 'assets/planned/icons/*.png') | Copy-Item -Destination $b
Get-ChildItem (Join-Path $root 'assets/planned/models/*.glb') | ForEach-Object { Copy-Item $_.FullName (Join-Path $b ('model_' + $_.Name)) }
# 요리 도감 화면 그림(종이 배경, 탭, 숙련도 도장, 별·칸, 글자판 cb_font.png와 글자 위치표 cb_font.txt)
Get-ChildItem (Join-Path $root 'assets/ui/*') -Include *.png, *.txt | Copy-Item -Destination $b
# 안 쓰는 그림은 빼기 (food_*: 모든 접시 요리가 3D 조각 배치를 씀 / tex_*: 김밥 도형에 쓰는 2장만 사용)
Get-ChildItem (Join-Path $root 'assets/plates/*.png') | Where-Object { $_.Name -notlike 'food_*' -and ($_.Name -notlike 'tex_*' -or $_.Name -in @('tex_kimbap_top.png','tex_seaweed.png')) } | Copy-Item -Destination $b
# 모드 안 파일 목록 (모드가 이 목록으로 파일이 있는지 확인함)
((Get-ChildItem $b -File | ForEach-Object { $_.Name }) + 'files.txt') -join "`n" | Set-Content -Path (Join-Path $b 'files.txt') -Encoding utf8NoBOM
$zip = Join-Path $root 'dist/RaftMoreFoods.zip'; Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive (Join-Path $b '*') $zip
Move-Item $zip (Join-Path $root 'dist/RaftMoreFoods.rmod') -Force
# 확인용 해시: dist/version.sha256 ("버전 해시" 한 줄). 1.0.2까지 설치한 사람의 옛 자동 업데이트가 이 값과 맞을 때만 1.0.3으로 바꿈(1.0.3부터 자동 업데이트 없음).
# 배포 순서: 1) 릴리스에 RaftMoreFoods.rmod 올리기 2) 이 파일을 레포 맨 위 version.sha256으로 커밋 3) version.txt를 마지막에 올리기
$ver = (Get-Content (Join-Path $root 'src/modinfo.json') -Raw | ConvertFrom-Json).version
"$ver " + (Get-FileHash (Join-Path $root 'dist/RaftMoreFoods.rmod') -Algorithm SHA256).Hash.ToLowerInvariant() | Set-Content (Join-Path $root 'dist/version.sha256') -NoNewline -Encoding ascii
