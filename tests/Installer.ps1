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
if($links.Count -ne 2 -or $links -notcontains 'DesktopFolder' -or $links -notcontains 'ProgramMenuFolder'){throw 'Missing application shortcut'}
if(Read-InstallerColumn 'SELECT `Value` FROM `Property` WHERE `Property` = ''ALLUSERS'''){throw 'Expected per-user installation'}
if((Read-InstallerColumn 'SELECT `Condition` FROM `InstallExecuteSequence` WHERE `Action` = ''RemoveExistingProducts''') -ne 'WH_OLDER'){throw 'Missing upgrade condition'}
if((Read-InstallerColumn 'SELECT `Directory_Parent` FROM `Directory` WHERE `Directory` = ''AppPrograms''') -ne 'LocalAppDataFolder'){throw 'Installation location is not local'}
if((Read-InstallerColumn 'SELECT `Argument` FROM `ControlEvent` WHERE `Control_` = ''Cancel''') -ne 'Exit'){throw 'Missing cancel event'}
Write-Output "MSI verified $($files.Count) payload hashes, per-user location, upgrade, cancellation and both shortcuts"
$full = (Resolve-Path -LiteralPath $target).Path
if([IO.Path]::GetDirectoryName($full) -ne $output -or [IO.Path]::GetFileName($full) -notmatch '^unpack-[0-9a-f]{32}$'){throw 'Unsafe extraction directory'}
Remove-Item -LiteralPath $full -Recurse -Force
