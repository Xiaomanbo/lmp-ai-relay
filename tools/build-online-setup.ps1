param(
    [string]$OverlayZip = "",
    [string]$OutFile = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

if (-not $OverlayZip) { $OverlayZip = Join-Path $root "build\BdaRelay-core-0.6.2.zip" }
if (-not $OutFile) { $OutFile = Join-Path $root "BdaRelayUpdater.exe" }

$OverlayZip = (Resolve-Path -LiteralPath $OverlayZip).Path
if (-not (Test-Path $OverlayZip)) { throw "找不到 BdaRelay 叠加包：$OverlayZip" }

$csc = Join-Path $root "vendor\roslyn\tasks\net472\csc.exe"
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { throw "找不到 C# 编译器" }

$fx = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$refs = @(
    (Join-Path $fx "System.dll"),
    (Join-Path $fx "System.Core.dll"),
    (Join-Path $fx "System.IO.Compression.dll"),
    (Join-Path $fx "System.IO.Compression.FileSystem.dll"),
    (Join-Path $fx "System.Web.Extensions.dll")
)

$cscArgs = @(
    "/nologo",
    "/target:exe",
    "/platform:x64",
    "/optimize+",
    "/langversion:5",
    "/codepage:65001",
    "/win32manifest:$PSScriptRoot\BdaRelaySetup.manifest",
    "/out:$OutFile",
    "/resource:$OverlayZip,BdaRelayOverlay.zip"
)
foreach ($ref in $refs) { $cscArgs += "/reference:$ref" }
$cscArgs += (Join-Path $PSScriptRoot "BdaRelayOnlineSetup.cs")

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "在线安装器编译失败，退出码 $LASTEXITCODE" }

Write-Host "已生成在线安装器: $OutFile"
Get-Item $OutFile | Select-Object FullName, Length, LastWriteTime
