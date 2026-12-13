# Generates assets/privora.ico (PNG-compressed ICO: 16, 24, 32, 48, 64, 256 px) with System.Drawing.
# Original artwork: a rounded shield with a check mark. No third-party assets.
param([Parameter(Mandatory = $true)][string]$OutFile)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-ShieldPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 64.0
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pts = @(
        (New-Object System.Drawing.PointF (32 * $s), (4 * $s)),
        (New-Object System.Drawing.PointF (56 * $s), (12 * $s)),
        (New-Object System.Drawing.PointF (56 * $s), (30 * $s))
    )
    $path.AddLine($pts[0], $pts[1]); $path.AddLine($pts[1], $pts[2])
    $path.AddBezier((56 * $s), (30 * $s), (56 * $s), (46 * $s), (44 * $s), (55 * $s), (32 * $s), (60 * $s))
    $path.AddBezier((32 * $s), (60 * $s), (20 * $s), (55 * $s), (8 * $s), (46 * $s), (8 * $s), (30 * $s))
    $path.AddLine((8 * $s), (30 * $s), (8 * $s), (12 * $s))
    $path.CloseFigure()
    $brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 15, 107, 99))
    $g.FillPath($brush, $path)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.5, 6 * $s))
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round; $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawLines($pen, [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF (21 * $s), (32 * $s)),
        (New-Object System.Drawing.PointF (29 * $s), (40 * $s)),
        (New-Object System.Drawing.PointF (44 * $s), (24 * $s))))
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

$sizes = 16, 24, 32, 48, 64, 256
$images = foreach ($sz in $sizes) { , (New-ShieldPng $sz) }
New-Item -ItemType Directory -Force (Split-Path $OutFile) | Out-Null
$fs = [System.IO.File]::Create($OutFile)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $len = $images[$i].Length
    $dim = if ($sz -ge 256) { 0 } else { $sz }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$len); $bw.Write([UInt32]$offset)
    $offset += $len
}
foreach ($img in $images) { $bw.Write($img) }
$bw.Close()
Write-Host "Ícone gerado: $OutFile"
