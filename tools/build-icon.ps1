<#
.SYNOPSIS
    Renders the app icon (src/MediaRenamer.App/Assets/AppIcon.xaml) into AppIcon.ico and the tracker's web icons.

.DESCRIPTION
    Uses WPF to draw the same vector image the app shows in its title bar, at every size
    Windows asks for (16-256 px, including the 125 % and 150 % DPI sizes).
    Sizes below 256 are stored as 32-bit bitmaps and 256 as PNG, which every Windows tool reads.

    It also writes the tracker's web icons (src/MediaRenamer.Tracker/wwwroot/icons): 192 and 512 px for the home screen,
    a 512 px "maskable" one on the dark background with the drawing inside the safe zone (Android crops it to a circle
    or squircle), a 180 px one for iOS (no transparency there), and a 32 px favicon.

    Run it after changing AppIcon.xaml:  powershell -File tools/build-icon.ps1 (and commit what it wrote)
    Add -PreviewFolder <path> to also save each size as a PNG to look at.
#>
param(
    [string]$PreviewFolder
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase

$assets = Join-Path $PSScriptRoot '..\src\MediaRenamer.App\Assets'
$xamlPath = Join-Path $assets 'AppIcon.xaml'
$icoPath = Join-Path $assets 'AppIcon.ico'
$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256

$stream = [System.IO.File]::OpenRead($xamlPath)
try { $dictionary = [System.Windows.Markup.XamlReader]::Load($stream) } finally { $stream.Dispose() }
$image = $dictionary['AppIconImage']

# $scale shrinks the drawing around the centre; $background (a colour) fills the square behind it.
function New-IconBitmap([int]$size, [double]$scale = 1, $background = $null) {
    $visual = New-Object System.Windows.Media.DrawingVisual
    $context = $visual.RenderOpen()
    if ($null -ne $background) {
        $brush = New-Object System.Windows.Media.SolidColorBrush $background
        $context.DrawRectangle($brush, $null, (New-Object System.Windows.Rect 0, 0, $size, $size))
    }
    $drawn = $size * $scale
    $margin = ($size - $drawn) / 2
    $context.DrawImage($image, (New-Object System.Windows.Rect $margin, $margin, $drawn, $drawn))
    $context.Close()

    $target = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
    $target.Render($visual)

    # Icons store straight (not premultiplied) alpha.
    return New-Object System.Windows.Media.Imaging.FormatConvertedBitmap $target, ([System.Windows.Media.PixelFormats]::Bgra32), $null, 0
}

function Get-PngBytes($bitmap) {
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $memory = New-Object System.IO.MemoryStream
    $encoder.Save($memory)
    return ,$memory.ToArray()   # the comma stops PowerShell unrolling the byte array
}

function Get-DibBytes($bitmap, [int]$size) {
    $stride = $size * 4
    $pixels = [byte[]]::new($stride * $size)
    $bitmap.CopyPixels($pixels, $stride, 0)

    $maskStride = [int]([math]::Ceiling($size / 32.0) * 4)
    $memory = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter $memory

    # BITMAPINFOHEADER: height is doubled because the AND mask follows the colour data.
    $writer.Write([int]40); $writer.Write([int]$size); $writer.Write([int]($size * 2))
    $writer.Write([int16]1); $writer.Write([int16]32); $writer.Write([int]0)
    $writer.Write([int]($pixels.Length + $maskStride * $size))
    $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0)

    # Rows go bottom-up.
    for ($row = $size - 1; $row -ge 0; $row--) { $writer.Write($pixels, $row * $stride, $stride) }

    # AND mask all zero: transparency comes from the alpha channel.
    $writer.Write([byte[]]::new($maskStride * $size))
    $writer.Flush()
    return ,$memory.ToArray()   # the comma stops PowerShell unrolling the byte array
}

if ($PreviewFolder) { New-Item -ItemType Directory -Force $PreviewFolder | Out-Null }

$entries = foreach ($size in $sizes) {
    $bitmap = New-IconBitmap $size
    if ($PreviewFolder) {
        [System.IO.File]::WriteAllBytes((Join-Path $PreviewFolder "AppIcon-$size.png"), (Get-PngBytes $bitmap))
    }
    [byte[]]$data = if ($size -ge 256) { Get-PngBytes $bitmap } else { Get-DibBytes $bitmap $size }
    [pscustomobject]@{ Size = $size; Data = $data }
}

# ICONDIR header, one ICONDIRENTRY per size, then the image data.
$output = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $output
$writer.Write([int16]0); $writer.Write([int16]1); $writer.Write([int16]$entries.Count)

$offset = 6 + 16 * $entries.Count
foreach ($entry in $entries) {
    $dimension = if ($entry.Size -ge 256) { 0 } else { $entry.Size }   # 0 means 256
    $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
    $writer.Write([byte]0); $writer.Write([byte]0)                     # no palette, reserved
    $writer.Write([int16]1); $writer.Write([int16]32)                  # planes, bits per pixel
    $writer.Write([int]$entry.Data.Length); $writer.Write([int]$offset)
    $offset += $entry.Data.Length
}
foreach ($entry in $entries) { $writer.Write($entry.Data) }
$writer.Flush()

[System.IO.File]::WriteAllBytes($icoPath, $output.ToArray())
Write-Host "Wrote $icoPath ($($sizes -join ', ') px, $($output.Length) bytes)"

# The tracker's web icons. The dark background is the pages' theme colour (#1c1c1c).
$webFolder = Join-Path $PSScriptRoot '..\src\MediaRenamer.Tracker\wwwroot\icons'
New-Item -ItemType Directory -Force $webFolder | Out-Null
$dark = [System.Windows.Media.Color]::FromRgb(0x1C, 0x1C, 0x1C)
$webIcons = @(
    @{ Name = 'icon-192.png'; Size = 192; Scale = 1.0; Background = $null },
    @{ Name = 'icon-512.png'; Size = 512; Scale = 1.0; Background = $null },
    @{ Name = 'maskable-512.png'; Size = 512; Scale = 0.72; Background = $dark },
    @{ Name = 'apple-touch-icon.png'; Size = 180; Scale = 0.86; Background = $dark },
    @{ Name = 'favicon-32.png'; Size = 32; Scale = 1.0; Background = $null }
)
foreach ($icon in $webIcons) {
    $bitmap = New-IconBitmap $icon.Size $icon.Scale $icon.Background
    [System.IO.File]::WriteAllBytes((Join-Path $webFolder $icon.Name), (Get-PngBytes $bitmap))
}
Write-Host "Wrote $webFolder ($(($webIcons | ForEach-Object { $_.Name }) -join ', '))"
