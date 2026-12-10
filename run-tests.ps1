param(
    [string]$ServerDir = "C:\LMPServer"
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$csc = Join-Path $root "vendor\roslyn\tasks\netcore\bincore\csc.dll"

# 纯引用 LmpAiRelay.dll 的冒烟测试：验证插件能被 .NET 6 加载、生命周期可调用、
# DecisionParser 和 AiClient 行为符合预期。
$harness = Join-Path $root "build\harness"
New-Item -ItemType Directory -Force -Path $harness | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $harness "Plugins\AiRelay") | Out-Null

Copy-Item (Join-Path $root "dist\LmpAiRelay.dll") $harness -Force
Get-ChildItem $ServerDir -Filter *.dll | Copy-Item -Destination $harness -Force
if (Test-Path (Join-Path $ServerDir "Config")) {
    Copy-Item (Join-Path $ServerDir "Config") $harness -Recurse -Force
}

# 用一份真实飞船存档测试遥测解析（优先挑有人驾驶的 Ship/Probe，避免被类型过滤掉）。
$vesselDir = Join-Path $ServerDir "Universe\Vessels"
if (Test-Path $vesselDir) {
    $candidate = Get-ChildItem $vesselDir -Filter *.txt |
        Where-Object { (Select-String -Path $_.FullName -Pattern '^\s*type\s*=\s*(Ship|Probe|Lander|Station|Base|Plane|Relay)\s*$' -Quiet) } |
        Select-Object -First 1
    if ($null -eq $candidate) {
        $candidate = Get-ChildItem $vesselDir -Filter *.txt | Select-Object -First 1
    }
    if ($null -ne $candidate) {
        Copy-Item $candidate.FullName (Join-Path $harness "test-vessel.txt") -Force
    }

    $bda = Get-ChildItem $vesselDir -Filter *.txt |
        Where-Object {
            (Select-String -Path $_.FullName -Pattern 'ModuleWeapon|MissileFire' -Quiet) -and
            (Select-String -Path $_.FullName -Pattern '(?m)^\s*Hitpoints\s*=' -Quiet)
        } |
        Select-Object -First 1
    if ($null -ne $bda) {
        Copy-Item $bda.FullName (Join-Path $harness "test-bda-vessel.txt") -Force
    }
}

$lines = @()
Get-ChildItem (Join-Path $root "vendor\net6ref\ref\net6.0") -Filter *.dll | ForEach-Object {
    $lines += '/reference:"' + $_.FullName + '"'
}
$lines += '/reference:"' + (Join-Path $harness "LmpAiRelay.dll") + '"'
$lines += ""
$lines += '"' + (Join-Path $root "tests\Harness.cs") + '"'
$rsp = Join-Path $root "build\harness.rsp"
Set-Content -Path $rsp -Value $lines -Encoding UTF8

& dotnet exec $csc /nologo /nostdlib+ /langversion:10 /target:exe "/out:$harness\Harness.dll" "@$rsp"
if ($LASTEXITCODE -ne 0) { throw "测试程序编译失败" }

Copy-Item (Join-Path $root "vendor\roslyn\tasks\netcore\bincore\csc.runtimeconfig.json") (Join-Path $harness "Harness.runtimeconfig.json") -Force

# 测试用配置：指向本地 mock，缩短超时，不输出到控制台以免干扰断言。
$config = @'
{
  "enabled": true,
  "checkIntervalSeconds": 600,
  "minSecondsBetweenMessages": 0,
  "maxMessagesPerHour": 10,
  "maxApiCallsPerHour": 10,
  "onlyWhenPlayersOnline": false,
  "onlyActiveVessels": false,
  "ai": {
    "baseUrl": "http://127.0.0.1:18081/v1",
    "apiKey": "test-key",
    "model": "mock-model",
    "timeoutSeconds": 10,
    "useJsonMode": true,
    "plainTextFallback": false
  },
  "output": { "console": false, "gameChat": false, "prefix": "[AI]" }
}
'@
Set-Content -Path (Join-Path $harness "Plugins\AiRelay\config.json") -Value $config -Encoding UTF8

Push-Location $harness
try {
    & dotnet Harness.dll
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
