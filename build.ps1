param(
 [ValidateSet('Ui','Payload','Installer')][string]$Mode='Ui',
 [Parameter(Mandatory=$true)][string]$OutputDirectory,
 [string]$RuntimeDirectory,
 [string]$BatteryReader,
 [string]$InnoCompiler
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$out=[IO.Path]::GetFullPath($OutputDirectory)
if(Test-Path -LiteralPath $out){if((Get-ChildItem -LiteralPath $out -Force|Select-Object -First 1)){throw "Build output must be empty: $out"}}else{[void][IO.Directory]::CreateDirectory($out)}
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$assets=Join-Path $root 'assets'
$common=@('/nologo','/codepage:65001','/optimize+','/platform:anycpu','/warnaserror+','/r:System.Web.Extensions.dll',"/win32icon:$assets\几格.ico","/resource:$assets\ThemeOak.png,JiGe.ThemeOak.png","/resource:$assets\ThemeInk.png,JiGe.ThemeInk.png")
$files=@(Get-ChildItem -LiteralPath "$root\src" -Filter *.cs -File|ForEach-Object FullName)
$payload=if($Mode -eq 'Ui'){$out}else{Join-Path $out 'payload-1.0.2-licensed'}
[void][IO.Directory]::CreateDirectory($payload)
& $csc @common /main:JiGe.Program /target:winexe "/out:$payload\几格电量探测.exe" @files
if($LASTEXITCODE){throw 'Control panel build failed'}
& $csc @common /define:WIDGET /main:JiGe.Widget /target:winexe "/out:$payload\几格桌面组件.exe" @files
if($LASTEXITCODE){throw 'Desktop widget build failed'}
Write-Output "Built both UI entry points at $payload; neither has been started."
if($Mode -eq 'Ui'){return}
if(!$RuntimeDirectory){throw 'For a full package, supply -RuntimeDirectory (verified release-runtime files, BUILD.md).'}
$runtime=(Resolve-Path -LiteralPath $RuntimeDirectory).Path
$manifest=Get-Content -LiteralPath "$root\backend\engine\runtime\runtime-manifest.json" -Raw|ConvertFrom-Json
foreach($f in $manifest.files){
 $path=Join-Path $runtime $f.path
 if(!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -ne $f.length -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $f.sha256){throw "Pinned release runtime mismatch: $($f.path)"}
}
Copy-Item -LiteralPath "$root\backend" -Destination $payload -Recurse
foreach($f in $manifest.files){
 $path=Join-Path "$payload\backend\engine\runtime" $f.path
 [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
 Copy-Item -LiteralPath (Join-Path $runtime $f.path) -Destination $path -Force
}
# The original runtime notices and dist-info metadata are already in the source.
foreach($name in 'LICENSE','NOTICE.md','THIRD_PARTY_NOTICES.md','设备兼容目录.csv','使用说明.txt'){Copy-Item -LiteralPath "$root\$name" -Destination $payload}
# Build GPL-3.0-or-later BatteryHub CLI from the corresponding source; or reuse only
# the exact previously released reader authenticated by the source-and-binary receipt.
$readerWork=Join-Path $out 'reader-build';[void][IO.Directory]::CreateDirectory("$readerWork\backend")
Copy-Item -LiteralPath "$root\backend\batteryhub" -Destination "$readerWork\backend" -Recurse
Copy-Item -LiteralPath "$root\batteryhub-build.ps1" -Destination $readerWork
if($BatteryReader){
 $reader=(Resolve-Path -LiteralPath $BatteryReader).Path
 $receipt=Get-Content -LiteralPath "$root\backend\batteryhub\build-receipt.json" -Raw|ConvertFrom-Json
 if((Get-FileHash -LiteralPath $reader -Algorithm SHA256).Hash -ine $receipt.binarySha256){throw 'Supplied reader does not match release receipt'}
 Copy-Item -LiteralPath $reader -Destination "$readerWork\backend\batteryhub\jige-json.exe"
}
& "$readerWork\batteryhub-build.ps1"
Copy-Item -LiteralPath "$readerWork\backend\batteryhub\jige-json.exe","$readerWork\backend\batteryhub\build-receipt.json" -Destination "$payload\backend\batteryhub" -Force
if($Mode -eq 'Installer'){
 if(!$InnoCompiler){throw 'Specify the path to Inno Setup 7.1.1 ISCC.exe. See BUILD.md.'}
 $iscc=(Resolve-Path -LiteralPath $InnoCompiler).Path
 Copy-Item -LiteralPath "$root\installer\JiGe-1.0.2.iss" -Destination "$out\JiGe-1.0.2.iss"
 Copy-Item -LiteralPath "$root\assets" -Destination "$out\assets" -Recurse
 [void][IO.Directory]::CreateDirectory("$out\installer")
 & $iscc /Q /NI /DPayloadDir=payload-1.0.2-licensed "/O$out\installer" "$out\JiGe-1.0.2.iss"
 if($LASTEXITCODE){throw 'Installer build failed'}
 Get-FileHash -LiteralPath "$out\installer\JiGe-1.0.2-Setup-x64.exe" -Algorithm SHA256
}
