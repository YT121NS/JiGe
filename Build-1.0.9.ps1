[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Out,[switch]$Portable,[switch]$Mock)
$ErrorActionPreference='Stop'
$dest=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
if(Test-Path -LiteralPath $dest){throw "Output must be a new folder: $dest"}
if($Mock -and !$Portable){throw 'Mock feed is only permitted in the isolated portable build.'}
Set-Location $PSScriptRoot
$cc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$runtime=Join-Path $PSScriptRoot 'backend/engine/runtime'
$manifest=Get-Content "$runtime/runtime-manifest.json" -Raw -Encoding utf8|ConvertFrom-Json
foreach($f in $manifest.files){
 $file=Get-Item (Join-Path $runtime $f.path)
 if($file.Length -ne $f.length -or (Get-FileHash -LiteralPath $file.FullName).Hash -ne $f.sha256){throw "Runtime changed: $file"}
}
$feed=if($Mock){'sample-feed'}else{'bundled-feed'}
$pins=if($Mock){'src\CatalogPins.cs'}else{'tools\CatalogPins.bundled.cs'}
$digests=[regex]::Matches((Get-Content $pins -Raw),'[0-9a-f]{64}')
if($Mock){if(!$digests.Count){throw 'No mock catalog pages'}}
else{
 if($digests.Count -ne 0 -or @(Get-ChildItem -LiteralPath $feed -Force).Count -ne 0){throw 'Unapproved themes in release catalog.'}
}
for($i=1;$i -le $digests.Count;$i++){
 $page="$feed/page$i.txt"
 if((Get-FileHash $page).Hash -ne $digests[$i-1].Value){throw "Page mismatch $i"}
 foreach($line in Get-Content $page -Encoding utf8){
  $id,$name,$v,$size,$art,$pack,$min=$line.Split('|')
  if((Get-FileHash "$feed/$id.cover").Hash -ne $art -or (Get-FileHash "$feed/$id.jigetheme").Hash -ne $pack -or (Get-Item "$feed/$id.jigetheme").Length -ne [int]$size){throw "Catalog mismatch: $id"}
 }
}
New-Item -ItemType Directory -Path $dest |Out-Null
$src=@(Get-ChildItem src/*.cs |Where-Object Name -ne 'CatalogPins.cs' |ForEach-Object FullName)+@((Resolve-Path $pins).Path)
$opts=@('/nologo','/codepage:65001','/optimize+','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/win32icon:assets\几格.ico','/resource:assets\ThemeOak.png,JiGe.ThemeOak.png','/resource:assets\ThemeInk.png,JiGe.ThemeInk.png','/target:winexe')
if($Portable){$opts+='/define:JIGE_CANDIDATE_BUILD'}
if(!$Mock){$opts+='/define:M8_BUNDLED'}
foreach($spec in 'Widget,几格桌面组件','Program,几格电量探测'){
 $entry,$file=$spec.Split(',');$flags=$opts
 if($entry -eq 'Widget'){$flags+='/define:WIDGET'}
 $output=& $cc @flags "/main:JiGe.$entry" "/out:$dest\$file.exe" @src
 if($LASTEXITCODE){$output;throw "Build failed: $entry"}
 if((Get-Item "$dest/$file.exe").VersionInfo.FileVersion.Trim() -ne '1.0.9.0'){throw "Version: $file"}
}
foreach($part in 'backend','assets','theme-center-assets','LICENSE','NOTICE.md','THIRD_PARTY_NOTICES.md','设备兼容目录.csv','使用说明.txt'){
 Copy-Item -LiteralPath $part -Destination $dest -Recurse
}
if($Mock){Copy-Item -LiteralPath $feed -Destination "$dest/sample-feed" -Recurse}
if($Portable){
 New-Item -Type Directory "$dest/test-profile"|Out-Null
 Copy-Item 主题测试初始配置.ini "$dest/test-profile/widget-ui.ini"
 if($Mock){Copy-Item 离线主题包 $dest -Recurse}
}
Write-Output "Verified runtime and catalog, compiled 1.0.9 in $dest"
