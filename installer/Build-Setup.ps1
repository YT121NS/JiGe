# Requires Inno Setup 7.1.1. Produces an installer without executing it.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Payload,
    [Parameter(Mandatory=$true)][string]$Out,
    [string]$InnoCompiler=(Join-Path $PSScriptRoot '..\qa\install-tools\compiler\ISCC.exe'),
    [switch]$Fixture
)
$ErrorActionPreference='Stop'
$Payload=(Resolve-Path -LiteralPath $Payload).Path.TrimEnd('\')
$InnoCompiler=(Resolve-Path -LiteralPath $InnoCompiler).Path
$sig=Get-AuthenticodeSignature -LiteralPath $InnoCompiler
if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch '(^|, )CN=Pyrsys B\.V\.([,]|$)'){throw "Check compiler signature: $InnoCompiler"}
$target=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out).TrimEnd('\')
if(($target+'\').StartsWith($Payload+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Put installer output outside its payload.'}
$script=Join-Path $PSScriptRoot 'JiGe-1.0.9.iss'
foreach($name in '几格桌面组件.exe','几格电量探测.exe'){
    if((Get-Item -LiteralPath (Join-Path $Payload $name)).VersionInfo.FileVersion.Trim() -ne '1.0.9.0'){throw "Unexpected version of $name"}
}
foreach($name in 'backend\engine\runtime\python.exe','backend\batteryhub\jige-json.exe','assets\几格.ico','theme-center-assets\star-cover.png','使用说明.txt','设备兼容目录.csv','LICENSE','NOTICE.md','THIRD_PARTY_NOTICES.md'){
    if(!(Test-Path -LiteralPath (Join-Path $Payload $name) -PathType Leaf)){throw "Missing file: $name"}
}
if(Test-Path -LiteralPath (Join-Path $Payload 'sample-feed')){throw 'Release payload must not contain test theme catalog.'}
if(Get-ChildItem -LiteralPath $Payload -Recurse -Force|Where-Object {($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $_.Name -in 'test-profile','test-profile-smoke','__pycache__','.git','widget-ui.ini'}){throw 'Payload contains unexpected build, profile or linked files.'}
[void][IO.Directory]::CreateDirectory($target)
$flags=@('/Q','/NI',"/DPayloadDir=$Payload","/O$target")
$name='JiGe-1.0.9-Setup-x64'
if($Fixture){$flags+='/DFixture';$name+='-FIXTURE'}
& $InnoCompiler @flags $script
if($LASTEXITCODE){throw "ISCC exited $LASTEXITCODE"}
$installer=Join-Path $target "$name.exe"
if((Get-Item -LiteralPath $installer).VersionInfo.FileVersion.Trim() -ne '1.0.9.0'){throw 'Wrong setup version'}
$digest=(Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
$proof=if($Fixture){"$name.sha256"}else{'SHA256.txt'}
[IO.File]::WriteAllText((Join-Path $target $proof),"$digest  $name.exe"+[Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Output "$digest  $installer"

