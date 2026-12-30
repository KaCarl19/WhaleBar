param([switch]$Test,[switch]$Package,[switch]$Inspect)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$sdk = dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw 'A local .NET SDK with Roslyn is required to build.' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$opts = @('/nologo','/noconfig','/nostdlib+','/optimize+','/warnaserror+','/langversion:latest','/utf8output','/deterministic+','/platform:x64')
foreach ($lib in 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.Xml') { $opts += "/reference:$fx\$lib.dll" }
$src = (Get-ChildItem src\*.cs).FullName
$languages = @('zh-TW','en','ja','ko' | ForEach-Object {
    Get-Item -LiteralPath "locales\$_.json"
} | ForEach-Object {
    "/resource:$($_.FullName),WhaleBar.lang.$($_.Name)"
})
New-Item -ItemType Directory -Path out -Force | Out-Null
# Keep the EXE, GitHub check and MSI on the same version as the application manifest.
$version = [version]([xml](Get-Content -LiteralPath src\app.manifest -Raw)).assembly.assemblyIdentity.version
if ($version.Revision -ne 0) { throw 'WhaleBar uses three-part release versions.' }
Set-Content -LiteralPath out\Version.cs -Encoding ASCII -Value ('[assembly:System.Reflection.AssemblyVersion("' + $version + '")]')
$src = @($src) + 'out\Version.cs'
if ($Inspect) {
    & dotnet $csc $opts $languages /target:exe /out:out\Inspect.exe /main:Inspect $src tests\Inspect.cs
    if ($LASTEXITCODE) { throw 'Inspection build failed' }
    & .\out\Inspect.exe
    if ($LASTEXITCODE) { throw 'Inspection failed' }
    return
}
& dotnet $csc $opts /target:exe /out:out\IconBuilder.exe src\Ocean.cs tools\Icon.cs
if ($LASTEXITCODE) { throw 'Icon builder failed' }
& .\out\IconBuilder.exe
if ($LASTEXITCODE) { throw 'Icon generation failed' }
$opts += '/resource:out\portraits.png,portraits.png','/resource:out\pixels.png,pixels.png','/resource:out\heads.png,heads.png'
$opts += $languages
& dotnet $csc $opts /target:winexe /out:out\WhaleBar.exe /win32manifest:src\app.manifest /win32icon:out\WhaleBar.ico $src
if ($LASTEXITCODE) { throw 'WhaleBar build failed' }
if ($Test) {
    & dotnet $csc $opts /target:exe /out:out\Tests.exe /main:WhaleBar.Tests $src tests\Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & python -B tests\harness_fixtures.py
    if ($LASTEXITCODE) { throw 'Test failures' }
    & python -B -m unittest discover -s tests -p 'test_*.py'
    if ($LASTEXITCODE) { throw 'Adapter test failures' }
}
if ($Package) {
    $folder = 'release\WhaleBar'
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    Copy-Item out\WhaleBar.exe -Destination $folder -Force
    # Keep the offline manual at the path used by the app. GitHub Pages stays out of the packages.
    Copy-Item GUIDE.md -Destination "$folder\README.md" -Force
    New-Item -ItemType Directory -Path "$folder\docs" -Force | Out-Null
    Copy-Item docs\characters.md,docs\protocol.md,docs\rates.md -Destination "$folder\docs" -Force
    Copy-Item design -Destination $folder -Recurse -Force
    New-Item -ItemType Directory -Path "$folder\bridge" -Force | Out-Null
    Copy-Item bridge\whalebar.py -Destination "$folder\bridge" -Force
    Compress-Archive -Path $folder -DestinationPath release\WhaleBar-Windows-x64.zip -Force
    & dotnet $csc $opts /target:exe /out:out\Installer.exe tools\Installer.cs
    if ($LASTEXITCODE) { throw 'Installer compiler failed' }
    & .\out\Installer.exe
    if ($LASTEXITCODE) { throw 'Installer generation failed' }
    $sums = foreach ($name in 'WhaleBar-Setup-x64.msi','WhaleBar-Windows-x64.zip') {
        (Get-FileHash -Algorithm SHA256 -LiteralPath "release\$name").Hash.ToLowerInvariant() + '  ' + $name
    }
    Set-Content -Encoding ASCII -LiteralPath release\SHA256SUMS.txt -Value $sums
    if ($Test) { & .\tests\Installer.ps1 }
}
