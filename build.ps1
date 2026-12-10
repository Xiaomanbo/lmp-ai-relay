param(
    [string]$ServerDir = "C:\LMPServer",
    [string]$OutDir = "$PSScriptRoot\dist"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$csc = Join-Path $root "vendor\roslyn\tasks\netcore\bincore\csc.dll"
$netRef = Join-Path $root "vendor\net6ref\ref\net6.0"

if (-not (Test-Path $csc)) {
    Write-Host "vendor 不存在，先下载编译器..."
    & (Join-Path $root "setup-vendor.ps1")
}
if (-not (Test-Path $csc)) {
    throw "找不到编译器：$csc。请先运行 setup-vendor.ps1，或改用 dotnet build。"
}
if (-not (Test-Path $netRef)) {
    throw "找不到 net6 引用程序集：$netRef"
}
if (-not (Test-Path (Join-Path $ServerDir "Server.dll"))) {
    throw "找不到 $ServerDir\Server.dll。请把 -ServerDir 指向你的 LMP 服务端目录。"
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $root "build") | Out-Null

$lines = @()
Get-ChildItem $netRef -Filter *.dll | ForEach-Object {
    $lines += '/reference:"' + $_.FullName + '"'
}
foreach ($dll in @("Server.dll", "LunaConfigNode.dll", "Lidgren.Core.dll", "Newtonsoft.Json.dll")) {
    $path = Join-Path $ServerDir $dll
    if (Test-Path $path) {
        $lines += '/reference:"' + $path + '"'
    }
}
$lines += ""
Get-ChildItem (Join-Path $root "src") -Filter *.cs | ForEach-Object {
    $lines += '"' + $_.FullName + '"'
}

$rsp = Join-Path $root "build\plugin.rsp"
Set-Content -Path $rsp -Value $lines -Encoding UTF8

$outDll = Join-Path $OutDir "LmpAiRelay.dll"
& dotnet exec $csc /nologo /nostdlib+ /langversion:10 /target:library /optimize+ "/out:$outDll" "@$rsp"
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码 $LASTEXITCODE"
}

Copy-Item (Join-Path $root "config.example.json") (Join-Path $OutDir "config.json") -Force
Write-Host ""
Write-Host "编译成功: $outDll"
Write-Host "安装:"
Write-Host "  1) 把 LmpAiRelay.dll 复制到 $ServerDir\Plugins\"
Write-Host "  2) 把 config.json 复制到 $ServerDir\Plugins\AiRelay\config.json 并填写 API Key"
Write-Host "  3) 重启 LMP 服务端"
