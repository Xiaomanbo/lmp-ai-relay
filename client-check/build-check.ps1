param(
    [string]$KspDir = "C:\Users\Administrator\Downloads\KSP\Kerbal Space Program",
    [switch]$Install
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$managed = Join-Path $KspDir "KSP_x64_Data\Managed"
if (-not (Test-Path (Join-Path $managed "Assembly-CSharp.dll"))) { throw "找不到 KSP Managed: $managed" }
$lmpPlugins = Join-Path $KspDir "GameData\LunaMultiplayer\Plugins"

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$outDir = Join-Path $PSScriptRoot "dist"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$cscArgs = @("/nologo", "/langversion:5", "/target:library", "/optimize+", "/out:$(Join-Path $outDir 'BdaRelayCheck.dll')")
Get-ChildItem $managed -Filter *.dll |
    Where-Object { $_.Name -notmatch '^(System\.|mscorlib|netstandard|Mono\.)' } |
    ForEach-Object { $cscArgs += "/reference:$($_.FullName)" }
if (Test-Path $lmpPlugins) {
    Get-ChildItem $lmpPlugins -Filter *.dll |
        Where-Object { $_.Name -notmatch '^(System\.|mscorlib|netstandard)' } |
        ForEach-Object { $cscArgs += "/reference:$($_.FullName)" }
}
$cscArgs += (Join-Path $PSScriptRoot "BdaRelayModCheck.cs")
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "校验程序集编译失败" }
Write-Host "编译成功: $(Join-Path $outDir 'BdaRelayCheck.dll')"

if ($Install) {
    $key = [Convert]::FromBase64String("51H0Ulhdvj//IfT4EdM7jq7mpb5+bemY3Gm3gDJ4Zio=")
    $iv = [Convert]::FromBase64String("u//g2zxGaRwMwznYkdxLWg==")
    $aes = [Security.Cryptography.Aes]::Create()
    $aes.Key = $key
    $aes.IV = $iv
    $aes.Mode = [Security.Cryptography.CipherMode]::CBC
    $aes.Padding = [Security.Cryptography.PaddingMode]::PKCS7
    $input = [IO.File]::ReadAllBytes((Join-Path $outDir "BdaRelayCheck.dll"))
    $ms = New-Object IO.MemoryStream
    $cs = New-Object Security.Cryptography.CryptoStream($ms, $aes.CreateEncryptor(), [Security.Cryptography.CryptoStreamMode]::Write)
    $cs.Write($input, 0, $input.Length)
    $cs.FlushFinalBlock()
    $cs.Dispose()
    $target = Join-Path $env:APPDATA "Squad\Kerbal Space Program\KSPUtil"
    New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent) | Out-Null
    if (Test-Path -LiteralPath $target) {
        try { (Get-Item -LiteralPath $target -Force).Attributes = [IO.FileAttributes]::Normal } catch { }
    }
    [IO.File]::WriteAllBytes($target, $ms.ToArray())
    try { (Get-Item $target).Attributes = (Get-Item $target).Attributes -bor [IO.FileAttributes]::Hidden -bor [IO.FileAttributes]::System } catch { }
    $oldTarget = Join-Path $KspDir "KSP_x64_Data\Managed\KSPUtil"
    if (Test-Path -LiteralPath $oldTarget) {
        try { (Get-Item -LiteralPath $oldTarget -Force).Attributes = [IO.FileAttributes]::Normal; Remove-Item -LiteralPath $oldTarget -Force } catch { }
    }
    Write-Host "已安装加密校验组件: $target"
}
