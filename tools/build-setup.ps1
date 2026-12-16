param(
    [string]$ClientZip = "",
    [string]$OutFile = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

if (-not $ClientZip) { $ClientZip = Join-Path $root "BdaRelay-v0.6.0.zip" }
if (-not $OutFile) { $OutFile = Join-Path $root "BdaRelay-Setup-v0.6.0.exe" }

$ClientZip = (Resolve-Path -LiteralPath $ClientZip).Path
if (-not (Test-Path $ClientZip)) { throw "找不到客户端压缩包：$ClientZip" }
if (-not (Test-Path (Join-Path $PSScriptRoot "BdaRelaySetup.cs"))) { throw "找不到 BdaRelaySetup.cs" }

$csc = Join-Path $root "vendor\roslyn\tasks\net472\csc.exe"
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { throw "找不到 C# 编译器" }

$fx = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$refs = @(
    (Join-Path $fx "System.dll"),
    (Join-Path $fx "System.Core.dll"),
    (Join-Path $fx "System.IO.Compression.dll"),
    (Join-Path $fx "System.IO.Compression.FileSystem.dll")
)

$cscArgs = @(
    "/nologo",
    "/target:exe",
    "/platform:anycpu",
    "/optimize+",
    "/langversion:5",
    "/codepage:65001",
    "/out:$OutFile",
    "/resource:$ClientZip,BdaRelayPayload.zip"
)
foreach ($ref in $refs) { $cscArgs += "/reference:$ref" }
$cscArgs += (Join-Path $PSScriptRoot "BdaRelaySetup.cs")

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "安装器编译失败，退出码 $LASTEXITCODE" }

Write-Host "已生成自解压安装器: $OutFile"
Get-Item $OutFile | Select-Object FullName, Length, LastWriteTime
