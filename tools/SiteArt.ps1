# Export the same icons the desktop program renders. Run build.ps1 first.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
$bin = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath 'out\WhaleBar.exe').Path)
$platforms = $bin.GetType('WhaleBar.Platforms')
$flags = [Reflection.BindingFlags]'NonPublic,Public,Static'
$draw = $platforms.GetMethod('DrawId',$flags)
$keys = $platforms.GetField('Keys',$flags).GetValue($null)
$media = New-Item -ItemType Directory -Force -Path 'docs\media'
$size = 88
$bitmap = [Drawing.Bitmap]::new(($size*$keys.Length),($size*4))
$g = [Drawing.Graphics]::FromImage($bitmap)
try {
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    foreach($style in 0..3) {
        for($i=0;$i -lt $keys.Length;$i++) {
            [void]$draw.Invoke($null,@($g,$keys[$i],[single]($i*$size+2),[single]($style*$size+2),[single]($size-4),$style,$false))
        }
    }
    $bitmap.Save((Join-Path $media.FullName 'icons.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally { $g.Dispose(); $bitmap.Dispose() }
$bitmap = [Drawing.Bitmap]::new(128,128)
$g = [Drawing.Graphics]::FromImage($bitmap)
try {
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    [void]$bin.GetType('WhaleBar.Ocean').GetMethod('Mark',$flags).Invoke($null,@($g,128))
    $bitmap.Save((Join-Path $media.FullName 'brand.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally { $g.Dispose(); $bitmap.Dispose() }
