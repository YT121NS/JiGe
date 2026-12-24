param([switch]$Force)
$ErrorActionPreference='Stop'
$backend=Join-Path $PSScriptRoot 'backend\batteryhub'
$source=Join-Path $backend 'source\Wireless-Device-Battery-Monitor-2.9'
$binary=Join-Path $backend 'jige-json.exe'
$receiptPath=Join-Path $backend 'build-receipt.json'
if (!(Test-Path -LiteralPath (Join-Path $source 'Cargo.toml') -PathType Leaf)) {
    throw 'BatteryHub 完整源码缺失，请重新解压设备适配开发包。'
}
function Get-BatteryHubSourceHash([string]$Root) {
    $byPath=@{}
    foreach($file in Get-ChildItem -LiteralPath $Root -File -Recurse -Force) {
        $relative=$file.FullName.Substring($Root.Length+1).Replace('\','/')
        if ($relative -match '(^|/)(\.git|target|__pycache__|\.venv|node_modules|logs?|reports?|captures?)(/|$)') { continue }
        $byPath[$relative]=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    }
    [string[]]$paths=@($byPath.Keys)
    [Array]::Sort($paths,[StringComparer]::Ordinal)
    $lines=@($paths | ForEach-Object {"$_ $($byPath[$_])"})
    $sha=[Security.Cryptography.SHA256]::Create()
    try {
        return ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($lines -join "`n")))).Replace('-','')
    } finally { $sha.Dispose() }
}
$sourceHash=Get-BatteryHubSourceHash $source
if (!$Force -and (Test-Path -LiteralPath $binary -PathType Leaf) -and (Test-Path -LiteralPath $receiptPath -PathType Leaf)) {
    $receipt=Get-Content -LiteralPath $receiptPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $binaryHash=(Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
    if ($receipt.sourceSha256 -eq $sourceHash -and $receipt.binarySha256 -eq $binaryHash) {
        Write-Output 'BatteryHub 源码和预编译读取器一致，复用现有程序。'
        return
    }
}
Write-Output 'BatteryHub 源码或读取器已更改，开始重新编译。'
$cargo=Get-Command cargo.exe -ErrorAction SilentlyContinue
if (!$cargo) {
    throw '需要 Cargo 和 Rust 1.99 或更高版本才能重新编译修改后的 BatteryHub 源码。请 Agent 采用本机可用的 Rust/Windows 编译工具链安装或配置后重试；仅修改几格 C# 或 MyFinder 时可直接复用原读取器。'
}
$oldTarget=$env:CARGO_TARGET_DIR
$oldCli=$env:JIGE_CLI_ONLY
$target=if($oldTarget){[IO.Path]::GetFullPath($oldTarget)}else{Join-Path ([IO.Path]::GetTempPath()) ('JiGe-BatteryHub-'+$sourceHash.Substring(0,16))}
$env:CARGO_TARGET_DIR=$target
$env:JIGE_CLI_ONLY='1'
Push-Location $source
try {
    & $cargo.Source test --locked --bin jige-json
    if ($LASTEXITCODE) { throw 'BatteryHub 独立读取器测试失败。' }
    & $cargo.Source build --locked --release --bin jige-json
    if ($LASTEXITCODE) { throw 'BatteryHub 独立读取器构建失败。' }
    $built=Join-Path $target 'release\jige-json.exe'
    if (!(Test-Path -LiteralPath $built -PathType Leaf)) { throw '编译后找不到 jige-json.exe，请核对目标架构及 CARGO_TARGET_DIR。' }
    if ((Get-BatteryHubSourceHash $source) -ne $sourceHash) { throw '编译期间 BatteryHub 源码发生变化，请重新构建。' }
    Copy-Item -LiteralPath $built -Destination $binary -Force
    [pscustomobject]@{
        schema=1
        engineVersion='2.9.0'
        sourceSha256=$sourceHash
        binarySha256=(Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
    } | ConvertTo-Json | Set-Content -LiteralPath $receiptPath -Encoding UTF8
    Write-Output 'BatteryHub 重新编译完成，已更新源码与读取器校验记录。'
} finally {
    Pop-Location
    $env:CARGO_TARGET_DIR=$oldTarget
    $env:JIGE_CLI_ONLY=$oldCli
}

