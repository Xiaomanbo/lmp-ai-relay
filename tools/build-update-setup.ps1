param(
    [string]$UpdateZip = "",
    [string]$OutFile = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
if (-not $UpdateZip) { $UpdateZip = Join-Path $root "LMP-Modpack-Update-v17p.zip" }
if (-not $OutFile) { $OutFile = Join-Path $root "LMP-Modpack-Update-Setup-v17p.exe" }
if (-not (Test-Path -LiteralPath $UpdateZip)) { throw "找不到更新包：$UpdateZip" }

$csc = Join-Path $root "vendor\roslyn\tasks\net472\csc.exe"
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe" }
$fx = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"

$cscArgs = @(
    "/nologo",
    "/target:exe",
    "/platform:x64",
    "/optimize+",
    "/langversion:5",
    "/codepage:65001",
    "/out:$OutFile",
    "/win32manifest:$PSScriptRoot\BdaRelaySetup.manifest",
    "/resource:$UpdateZip,BdaRelayUpdate.zip",
    "/reference:$(Join-Path $fx 'System.dll')",
    "/reference:$(Join-Path $fx 'System.Core.dll')",
    "/reference:$(Join-Path $fx 'System.IO.Compression.dll')",
    "/reference:$(Join-Path $fx 'System.IO.Compression.FileSystem.dll')",
    "$PSScriptRoot\BdaRelayUpdateSetup.cs"
)

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "增量更新安装器编译失败，退出码 $LASTEXITCODE" }

Write-Host "已生成增量更新安装器: $OutFile"
Get-Item $OutFile | Select-Object FullName, Length, LastWriteTime
