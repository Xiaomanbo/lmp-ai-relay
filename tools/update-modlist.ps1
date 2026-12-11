#Requires -Version 5.1
param(
    [string]$KspDir = "C:\Users\Administrator\Downloads\KSP\Kerbal Space Program",
    [string]$OutFile = "C:\LMPServer\Plugins\AiRelay\modlist.json",
    [switch]$NoPause
)

$ErrorActionPreference = "Stop"

function Write-Step($text) {
    Write-Host ""
    Write-Host ("== " + $text + " ==") -ForegroundColor Cyan
}

Write-Host "LMP AI Relay - 模组清单更新" -ForegroundColor Yellow
Write-Host "KSP: $KspDir"
Write-Host "输出: $OutFile"

Write-Step "检查路径"
if (-not (Test-Path $KspDir)) {
    throw "找不到 KSP 目录：$KspDir"
}
$gameData = Join-Path $KspDir "GameData"
if (-not (Test-Path $gameData)) {
    throw "找不到 GameData：$gameData"
}
if (-not (Test-Path (Join-Path $gameData "BdaRelay\BdaRelay.dll"))) {
    Write-Warning "没有找到 GameData\BdaRelay\BdaRelay.dll，玩家将无法通过严格校验。"
}

$kspProcess = Get-Process -Name KSP_x64 -ErrorAction SilentlyContinue
if ($kspProcess) {
    Write-Warning "KSP 正在运行。建议先关闭 KSP 再生成，避免文件正在更新。"
}

Write-Step "扫描 GameData"
$modDirs = Get-ChildItem $gameData -Directory | Sort-Object Name
$mods = @()
$dlls = [ordered]@{}

foreach ($dir in $modDirs) {
    $mods += $dir.Name
    Get-ChildItem $dir.FullName -Recurse -Filter *.dll -File | Sort-Object FullName | ForEach-Object {
        $relative = $_.FullName.Substring($gameData.Length + 1).Replace('\', '/')
        $dlls[$relative] = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
}

Write-Host ("模组文件夹: " + $mods.Count)
Write-Host ("DLL: " + $dlls.Count)

Write-Step "写入清单"
$outDir = Split-Path $OutFile -Parent
if ($outDir -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}

if (Test-Path $OutFile) {
    Copy-Item $OutFile ($OutFile + ".bak") -Force
    Write-Host ("已备份旧清单: " + $OutFile + ".bak")
}

$manifest = [ordered]@{
    version = 1
    generatedUtc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    mods = $mods
    dlls = $dlls
}

$json = $manifest | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText($OutFile, $json, (New-Object System.Text.UTF8Encoding($false)))

$bdaDll = Join-Path $gameData "BdaRelay\BdaRelay.dll"
if (Test-Path $bdaDll) {
    Write-Host ("BdaRelay SHA256: " + (Get-FileHash $bdaDll -Algorithm SHA256).Hash.ToLowerInvariant())
}

Write-Host ""
Write-Host "完成。" -ForegroundColor Green
Write-Host "重要：LMP 服务端只在启动时读取 modlist.json。"
Write-Host "请重启 LMP 服务端，严格模组校验才会使用新清单。" -ForegroundColor Yellow
Write-Host ""
Write-Host "玩家需要安装与这份清单完全一致的 GameData。"

if (-not $NoPause) {
    Read-Host "按 Enter 退出"
}
