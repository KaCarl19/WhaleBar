# Extract and inspect the package without registering or running the application.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$msi = Join-Path $root 'release\WhaleBar-Setup-x64.msi'
$source = Join-Path $root 'release\WhaleBar'
$output = Join-Path $root 'out'
$target = Join-Path $output ('unpack-'+[guid]::NewGuid().ToString('N'))
$log = Join-Path $output 'msi-test.log'
$arguments = '/a "'+$msi+'" /qn TARGETDIR="'+$target+'" /L*v "'+$log+'"'
$process = Start-Process -FilePath "$env:WINDIR\System32\msiexec.exe" -WindowStyle Hidden -ArgumentList $arguments -Wait -PassThru
if($process.ExitCode -ne 0) { throw "MSI extraction failed ($($process.ExitCode)). See $log" }
$actual = Join-Path $target 'Programs\WhaleBar'
$files = @(Get-ChildItem -LiteralPath $source -Recurse -File)
if ($files.Count -ne @(Get-ChildItem -LiteralPath $actual -Recurse -File).Count) { throw 'MSI file count does not match ZIP source' }
foreach($file in $files) {
    $relative = $file.FullName.Substring($source.Length+1)
    if ((Get-FileHash -LiteralPath (Join-Path $actual $relative)).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) {
        throw "MSI contents mismatch on $relative"
    }
}
$engine = New-Object -ComObject WindowsInstaller.Installer
$db = $engine.GetType().InvokeMember('OpenDatabase','InvokeMethod',$null,$engine,@([string]$msi,0))
function Read-InstallerColumn([string]$sql) {
    $view=$db.GetType().InvokeMember('OpenView','InvokeMethod',$null,$db,@($sql))
    [void]$view.GetType().InvokeMember('Execute','InvokeMethod',$null,$view,$null)
    while($row=$view.GetType().InvokeMember('Fetch','InvokeMethod',$null,$view,$null)) {
        $row.GetType().InvokeMember('StringData','GetProperty',$null,$row,@(1))
    }
    [void]$view.GetType().InvokeMember('Close','InvokeMethod',$null,$view,$null)
}
$links = @(Read-InstallerColumn 'SELECT `Directory_` FROM `Shortcut` WHERE `Target` = ''[#Exe]''')
$exeVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $actual 'WhaleBar.exe')).Version
$version = $exeVersion.ToString(3)
if ($version -ne (Read-InstallerColumn 'SELECT `Value` FROM `Property` WHERE `Property` = ''ProductVersion''')) {throw 'MSI product version differs from the app'}
if ($exeVersion.ToString() -ne (Read-InstallerColumn 'SELECT `Version` FROM `File` WHERE `File` = ''Exe''')) {throw 'MSI file version differs from the app'}
if ($version -ne (Read-InstallerColumn 'SELECT `VersionMax` FROM `Upgrade` WHERE `ActionProperty` = ''WH_OLDER''') -or
    $version -ne (Read-InstallerColumn 'SELECT `VersionMin` FROM `Upgrade` WHERE `ActionProperty` = ''WH_NEWER''')) {throw 'Incorrect MSI upgrade boundaries'}
if ('{58DA7DD9-050B-4709-B56D-B55D0BD9081B}' -ne (Read-InstallerColumn 'SELECT `Value` FROM `Property` WHERE `Property` = ''UpgradeCode''')) {throw 'Upgrade family changed'}
$zipTarget = Join-Path $target 'portable'
Expand-Archive -LiteralPath (Join-Path $root 'release\WhaleBar-Windows-x64.zip') -DestinationPath $zipTarget
if (@(Get-ChildItem $zipTarget -File -Recurse).Count -ne $files.Count) {throw 'Unexpected ZIP contents'}
foreach ($file in $files) {
    $entry = Join-Path $zipTarget ('WhaleBar\' + $file.FullName.Substring($source.Length+1))
    if ((Get-FileHash -LiteralPath $entry).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) {throw "ZIP contents mismatch on $entry"}
}
Write-Output "Verified ZIP, MSI and EXE version $version and upgrade boundaries"
if($links.Count -ne 2 -or $links -notcontains 'DesktopFolder' -or $links -notcontains 'ProgramMenuFolder'){throw 'Missing application shortcut'}
if(Read-InstallerColumn 'SELECT `Value` FROM `Property` WHERE `Property` = ''ALLUSERS'''){throw 'Expected per-user installation'}
if((Read-InstallerColumn 'SELECT `Condition` FROM `InstallExecuteSequence` WHERE `Action` = ''RemoveExistingProducts''') -ne 'WH_OLDER'){throw 'Missing upgrade condition'}
if((Read-InstallerColumn 'SELECT `Directory_Parent` FROM `Directory` WHERE `Directory` = ''AppPrograms''') -ne 'LocalAppDataFolder'){throw 'Installation location is not local'}
if((Read-InstallerColumn 'SELECT `Argument` FROM `ControlEvent` WHERE `Control_` = ''Cancel''') -ne 'Exit'){throw 'Missing cancel event'}
Write-Output "MSI verified $($files.Count) payload hashes, per-user location, upgrade, cancellation and both shortcuts"
$full = (Resolve-Path -LiteralPath $target).Path
if([IO.Path]::GetDirectoryName($full) -ne $output -or [IO.Path]::GetFileName($full) -notmatch '^unpack-[0-9a-f]{32}$'){throw 'Unsafe extraction directory'}
Remove-Item -LiteralPath $full -Recurse -Force
