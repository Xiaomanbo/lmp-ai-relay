param(
    [Parameter(Mandatory = $true)]
    [string]$KspDir,
    [string]$OutFile = "modlist.json"
)

$ErrorActionPreference = "Stop"

$KspDir = (Resolve-Path -LiteralPath $KspDir).Path
$gameData = Join-Path $KspDir "GameData"
if (-not (Test-Path $gameData)) {
    throw "找不到 GameData：$gameData"
}

$excluded = @("Squad", "SquadExpansion")
$modDirs = Get-ChildItem $gameData -Directory | Where-Object { $excluded -notcontains $_.Name } | Sort-Object Name
$mods = @()
$dlls = [ordered]@{}

foreach ($dir in $modDirs) {
    $mods += $dir.Name
}

Get-ChildItem $gameData -Recurse -Filter *.dll -File | Sort-Object FullName | ForEach-Object {
    $relative = $_.FullName.Substring($gameData.Length + 1).Replace('\', '/')
    $top = $relative.Split('/')[0]
    if ($excluded -contains $top) { return }
    $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $dlls[$relative] = $hash
}

$manifest = [ordered]@{
    version = 1
    generatedUtc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    mods = $mods
    dlls = $dlls
}

$json = $manifest | ConvertTo-Json -Depth 6
$outPath = [System.IO.Path]::GetFullPath($OutFile)
$outDir = Split-Path $outPath -Parent
if ($outDir -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}
[System.IO.File]::WriteAllText($outPath, $json, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "已生成模组校验清单: $outPath"
Write-Host ("模组文件夹: " + $mods.Count)
Write-Host ("DLL: " + $dlls.Count)
