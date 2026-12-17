param(
    [string]$KspDir,
    [switch]$Install,
    [string]$OutDir = "$PSScriptRoot\dist-client"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

# 不假设 Steam/GOG/任何固定安装路径：
# 1) -KspDir 可传相对或绝对路径
# 2) 或设置环境变量 KSP_DIR
if (-not $KspDir) { $KspDir = $env:KSP_DIR }
if (-not $KspDir) {
    throw "请传入 KSP 目录（可相对路径），例如：-KspDir `"..\..\Kerbal Space Program`"，或设置环境变量 KSP_DIR。"
}

$KspDir = (Resolve-Path -LiteralPath $KspDir).Path
$managed = Join-Path $KspDir "KSP_x64_Data\Managed"
if (-not (Test-Path $managed)) {
    $managed = Join-Path $KspDir "KSP_Data\Managed"
}
if (-not (Test-Path (Join-Path $managed "Assembly-CSharp.dll"))) {
    throw "$managed 里没有 Assembly-CSharp.dll，KSP 路径不对。"
}

$csc = Join-Path $root "vendor\roslyn\tasks\net472\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "找不到 C# 编译器。请安装 .NET Framework 4.x，或保留 vendor\roslyn\tasks\net472\csc.exe。"
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$lines = @()
Get-ChildItem $managed -Filter *.dll | ForEach-Object {
    $lines += '/reference:"' + $_.FullName + '"'
}
$lmpPlugins = Join-Path $KspDir "GameData\LunaMultiplayer\Plugins"
if (Test-Path $lmpPlugins) {
    Get-ChildItem $lmpPlugins -Filter *.dll |
        Where-Object { $_.Name -notmatch '^(System\.|mscorlib|netstandard)' } |
        ForEach-Object {
            $lines += '/reference:"' + $_.FullName + '"'
        }
}
$blob = Join-Path $root "build\BdaRelayCheck.dat"
if (Test-Path $blob) {
    $lines += '/resource:"' + $blob + '",BdaRelayCheck.dat'
}
$lines += ""
Get-ChildItem $PSScriptRoot -Filter *.cs | ForEach-Object {
    $lines += '"' + $_.FullName + '"'
}

$rsp = Join-Path $OutDir "client.rsp"
Set-Content -Path $rsp -Value $lines -Encoding UTF8

$outDll = Join-Path $OutDir "BdaRelay.dll"
& $csc /nologo /nostdlib+ /langversion:5 /target:library /optimize+ "/out:$outDll" "@$rsp"
if ($LASTEXITCODE -ne 0) {
    throw "客户端编译失败，退出码 $LASTEXITCODE"
}

Write-Host ""
Write-Host "编译成功: $outDll"

if ($Install) {
    $gdata = Join-Path $KspDir "GameData\BdaRelay"
    New-Item -ItemType Directory -Force -Path $gdata | Out-Null
    Copy-Item $outDll (Join-Path $gdata "BdaRelay.dll") -Force
    Copy-Item (Join-Path $PSScriptRoot "GameData\BdaRelay\BdaRelay.version") $gdata -Force
    Copy-Item (Join-Path $PSScriptRoot "GameData\BdaRelay\README.txt") $gdata -Force
    Write-Host "已安装到: $gdata"
} else {
    Write-Host "安装：把 $outDll 复制到 <KSP>\GameData\BdaRelay\BdaRelay.dll"
    Write-Host "或者重新运行并加 -Install 自动安装（路径可以是相对路径）。"
}
