$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$vendor = Join-Path $root "vendor"
New-Item -ItemType Directory -Force -Path $vendor | Out-Null

$csc = Join-Path $vendor "roslyn\tasks\netcore\bincore\csc.dll"
$ref = Join-Path $vendor "net6ref\ref\net6.0"

function Get-Package($url, $outFile) {
    if (Test-Path $outFile) {
        Write-Host "已存在: $outFile"
        return
    }
    Write-Host "下载: $url"
    Invoke-WebRequest -Uri $url -OutFile $outFile -UseBasicParsing
}

function Expand-Package($nupkg, $dest) {
    if (Test-Path $dest) { return }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($nupkg, $dest)
}

if (-not (Test-Path $csc)) {
    $nupkg = Join-Path $vendor "roslyn.nupkg"
    Get-Package "https://api.nuget.org/v3-flatcontainer/microsoft.net.compilers.toolset/4.8.0/microsoft.net.compilers.toolset.4.8.0.nupkg" $nupkg
    Expand-Package $nupkg (Join-Path $vendor "roslyn")
}

if (-not (Test-Path $ref)) {
    $nupkg = Join-Path $vendor "net6ref.nupkg"
    Get-Package "https://api.nuget.org/v3-flatcontainer/microsoft.netcore.app.ref/6.0.36/microsoft.netcore.app.ref.6.0.36.nupkg" $nupkg
    Expand-Package $nupkg (Join-Path $vendor "net6ref")
}

Write-Host "vendor 准备完成: $vendor"
