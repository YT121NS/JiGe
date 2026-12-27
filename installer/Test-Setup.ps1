# Isolated Inno exercise. Does not run the widget or any production installer.
[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$Payload,
 [Parameter(Mandatory=$true)][string]$PreviousPayload,
 [string]$InnoCompiler=(Join-Path $PSScriptRoot '..\qa\install-tools\compiler\ISCC.exe')
)
$ErrorActionPreference='Stop'
$Payload=(Resolve-Path -LiteralPath $Payload).Path.TrimEnd('\')
$PreviousPayload=(Resolve-Path -LiteralPath $PreviousPayload).Path.TrimEnd('\')
$InnoCompiler=(Resolve-Path -LiteralPath $InnoCompiler).Path
$project=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$work=Join-Path $project ('qa\install-run-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
$media=Join-Path $work 'media'
$app=Join-Path $work 'qa-runs\升级 测试'
[void][IO.Directory]::CreateDirectory($media)
[void][IO.Directory]::CreateDirectory($app)
$report=Join-Path $work 'checks.txt'
function Assert-InstallResult([bool]$ok,[string]$label) {
    if(!$ok){ throw "FAIL $label" }
    "PASS $label" |Tee-Object -FilePath $report -Append
}
function Test-InstallFiles([string]$source,[string]$test){
    $items=@(Get-ChildItem -LiteralPath $source -Recurse -File -Force)
    foreach($file in $items){
        $path=Join-Path $app ($file.FullName.Substring($source.Length+1))
        if(!(Test-Path -LiteralPath $path -PathType Leaf) -or ($file.Length -ne (Get-Item -LiteralPath $path).Length) -or
           ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $path).Hash)){
            throw "Mismatch after $test -> $path"
        }
    }
    Assert-InstallResult ($items.Count -gt 0) "$test - $($items.Count) files SHA256 verified"
}
function Invoke-SetupFixture([string]$test,[string]$exe,[string[]]$options=@()) {
    $log=Join-Path $work ($test+'.log')
    $params=@('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',"/LOG=""$log""")
    if($exe -match '-FIXTURE.exe$'){ $params+=@('/SP-',"/DIR=""$app""") }
    elseif ($exe -ne "$app\unins000.exe"){throw "Not a fixture"}
    $p=Start-Process -FilePath $exe -ArgumentList ($params+$options) -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode -ne 0){throw "$test failed ($($p.ExitCode)). See $log"}
    Assert-InstallResult (Test-Path -LiteralPath $log) "$test exit 0"
}
function Read-InstallFixtureRegistry {
    foreach($key in 'Run','Explorer\StartupApproved\Run','Uninstall\{A96B2F55-75A3-4F43-9DD8-47318F50EF16}_is1'){
        $k=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey("Software\Microsoft\Windows\CurrentVersion\$key")
        if($null -eq $k){"missing";continue}
        try {
            $v=if($key -like 'Uninstall*'){$k.GetValue('InstallLocation')}else{$k.GetValue('JiGeDesktopWidget')}
            if($v -is [byte[]]){[Convert]::ToBase64String($v)}else{"$v"}
        }finally{$k.Close()}
    }
}
$before=(Read-InstallFixtureRegistry) -join '|'
Write-Output "QA $work"
& (Join-Path $PSScriptRoot 'Build-Setup.ps1') -Payload $Payload -Out $media -InnoCompiler $InnoCompiler -Fixture
foreach ($name in '几格桌面组件.exe','几格电量探测.exe'){
    Assert-InstallResult ((Get-Item -LiteralPath (Join-Path $PreviousPayload $name)).VersionInfo.FileVersion.Trim() -eq '1.0.3.0') "Previous $name version"
}
$oldScript=Join-Path $work 'JiGe-1.0.3.iss'
Copy-Item -LiteralPath "$project\qa\baseline\JiGe-1.0.3-source\installer\JiGe-1.0.3.iss" -Destination $oldScript
[void][IO.Directory]::CreateDirectory("$work\assets")
foreach ($name in '几格.ico','logo-small.png','wizard-dark.png','wizard-light.png'){
    Copy-Item -LiteralPath "$Payload\assets\$name" -Destination "$work\assets"
}
& $InnoCompiler /Q /NI /DFixture "/DPayloadDir=$PreviousPayload" "/O$media" "$oldScript"
if($LASTEXITCODE){throw '1.0.3 fixture compilation failed'}
$old=Join-Path $media 'JiGe-1.0.3-Setup-x64-FIXTURE.exe'
$new=Join-Path $media 'JiGe-1.0.5-Setup-x64-FIXTURE.exe'
$startup=Join-Path $app 'startup.fixture'
$expected='"'+$app+'\几格桌面组件.exe"'
Invoke-SetupFixture '01-install' $old @('/TASKS=desktopicon')
Test-InstallFiles $PreviousPayload '1.0.3 clean install'
[IO.File]::WriteAllText($startup,$expected)
[IO.File]::WriteAllText("$app\unmanaged.txt","unchanged")
# Simulate remnants from the withdrawn M8 candidates, only under isolated app root.
Copy-Item -LiteralPath (Join-Path $project 'sample-feed') -Destination (Join-Path $app 'sample-feed') -Recurse
Assert-InstallResult (Test-Path -LiteralPath "$app\sample-feed\page2.txt") 'Stale mock catalog seeded only in fixture'
Invoke-SetupFixture '02-upgrade' $new
Assert-InstallResult (!(Test-Path -LiteralPath "$app\sample-feed")) 'Upgrade removes obsolete mock catalog assets'
Test-InstallFiles $Payload '1.0.3 to 1.0.5 in place'
Assert-InstallResult ([IO.File]::ReadAllText($startup) -eq $expected) 'Silent upgrade keeps previous startup command'
Assert-InstallResult ([IO.File]::ReadAllText("$app\unmanaged.txt") -eq 'unchanged') 'Unmanaged marker preserved'
Assert-InstallResult (Test-Path -LiteralPath "$app\验收快捷方式\开始菜单\几格.lnk") 'Installed start menu shortcut in isolated folder'
Invoke-SetupFixture '03-disable' $new @('/MERGETASKS=!startup')
Assert-InstallResult (!(Test-Path -LiteralPath $startup)) 'Explicit disable removed owned startup entry'
[IO.File]::WriteAllText("$app\startup-disabled.fixture",'1')
Invoke-SetupFixture '04-enable' $new @('/MERGETASKS=startup')
Assert-InstallResult ([IO.File]::ReadAllText($startup) -eq $expected) 'Explicit enable registered quoted command'
Assert-InstallResult ((Test-Path "$app\startup-disabled.fixture") -and (Select-String -LiteralPath "$work\04-enable.log" -SimpleMatch 'Windows startup approval is disabled' -Quiet)) 'Windows startup disable respected and reported'
[IO.File]::WriteAllText($startup,'"X:\different\app.exe"')
Invoke-SetupFixture '05-other' $new @('/MERGETASKS=startup')
Assert-InstallResult ([IO.File]::ReadAllText($startup) -eq '"X:\different\app.exe"') 'Other startup target not overwritten'
[IO.File]::WriteAllText($startup,$expected)
Invoke-SetupFixture '06-remove' "$app\unins000.exe"
Assert-InstallResult (!(Test-Path -LiteralPath $startup)) 'Uninstall removed owned startup entry'
Assert-InstallResult (!(Test-Path "$app\几格桌面组件.exe") -and !(Test-Path "$app\theme-center-assets") -and !(Test-Path "$app\sample-feed")) 'New program and theme assets removed'
Assert-InstallResult ([IO.File]::ReadAllText("$app\unmanaged.txt") -eq 'unchanged') 'Uninstall retained unmanaged marker'
Invoke-SetupFixture '07-rollback' $old
Test-InstallFiles $PreviousPayload '1.0.3 rollback after uninstall'
Assert-InstallResult (((Read-InstallFixtureRegistry) -join '|') -eq $before) 'Observed production startup and uninstall entries unchanged'
Write-Output "Evidence: $report"
