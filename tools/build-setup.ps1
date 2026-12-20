param(
    [string]$PayloadZip = "",
    [string]$OverlayZip = "",
    [string]$OutFile = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

if (-not $OverlayZip) { $OverlayZip = Join-Path $root "BdaRelay-v0.6.10.zip" }
if (-not $OutFile) { $OutFile = Join-Path $root "LMP-Modpack-Setup-v17o.exe" }
if (-not $PayloadZip) {
    $PayloadZip = Join-Path $root "build\LMP-pack-v17-trimmed.zip"
}

$PayloadZip = (Resolve-Path -LiteralPath $PayloadZip).Path
$OverlayZip = (Resolve-Path -LiteralPath $OverlayZip).Path
if (-not (Test-Path $PayloadZip)) { throw "找不到完整模组包：$PayloadZip" }
if (-not (Test-Path $OverlayZip)) { throw "找不到 BdaRelay 叠加包：$OverlayZip" }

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

$stub = Join-Path $root "build\BdaRelaySetup.stub.exe"
New-Item -ItemType Directory -Force -Path (Split-Path $stub -Parent) | Out-Null

$cscArgs = @(
    "/nologo",
    "/target:exe",
    "/platform:x64",
    "/optimize+",
    "/langversion:5",
    "/codepage:65001",
    "/out:$stub",
    "/win32manifest:$PSScriptRoot\BdaRelaySetup.manifest",
    "/resource:$OverlayZip,BdaRelayOverlay.zip"
)
foreach ($ref in $refs) { $cscArgs += "/reference:$ref" }
$cscArgs += (Join-Path $PSScriptRoot "BdaRelaySetup.cs")

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "安装器编译失败，退出码 $LASTEXITCODE" }

Copy-Item -LiteralPath $stub -Destination $OutFile -Force
$outStream = [IO.File]::Open($OutFile, [IO.FileMode]::Append, [IO.FileAccess]::Write, [IO.FileShare]::None)
$inStream = [IO.File]::Open($PayloadZip, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
try {
    $payloadLength = $inStream.Length
    $buffer = New-Object byte[] (4 * 1024 * 1024)
    while (($read = $inStream.Read($buffer, 0, $buffer.Length)) -gt 0) {
        $outStream.Write($buffer, 0, $read)
    }

    $trailer = New-Object byte[] 16
    $lenBytes = [BitConverter]::GetBytes([long]$payloadLength)
    [Array]::Copy($lenBytes, 0, $trailer, 0, 8)
    $markerBytes = [Text.Encoding]::ASCII.GetBytes("BDARLY01")
    [Array]::Copy($markerBytes, 0, $trailer, 8, 8)
    $outStream.Write($trailer, 0, 16)
}
finally {
    $inStream.Dispose()
    $outStream.Dispose()
}

Write-Host "已生成完整包自解压安装器: $OutFile"
Get-Item $OutFile | Select-Object FullName, Length, LastWriteTime
