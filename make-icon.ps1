param(
    [string]$OutPath = (Join-Path $PSScriptRoot "bern.ico"),
    [switch]$WritePreview
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngData = New-Object System.Collections.Generic.List[byte[]]
$text = "BERN"
$blue = [System.Drawing.Color]::FromArgb(0, 120, 215)
$border = [System.Drawing.Color]::FromArgb(175, 175, 175)

foreach ($size in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [Math]::Max(1, [int]($size * 0.04))
    $radius = [Math]::Max(2, [int]($size * 0.22))
    $path = New-RoundedRectPath $pad $pad ($size - 2 * $pad) ($size - 2 * $pad) $radius

    $bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillPath($bg, $path)
    if ($size -ge 24) {
        $penWidth = [Math]::Max(1, $size / 64)
        $pen = New-Object System.Drawing.Pen($border, $penWidth)
        $g.DrawPath($pen, $path)
        $pen.Dispose()
    }

    # Fit the "BERN" wordmark inside the badge.
    $fontSize = [float]($size * 0.34)
    $font = New-Object System.Drawing.Font("Segoe UI", $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = [System.Drawing.StringAlignment]::Center
    $fmt.LineAlignment = [System.Drawing.StringAlignment]::Center

    $maxWidth = $size * 0.86
    $measured = $g.MeasureString($text, $font)
    while ($measured.Width -gt $maxWidth -and $fontSize -gt 4) {
        $font.Dispose()
        $fontSize -= 0.5
        $font = New-Object System.Drawing.Font("Segoe UI", $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $measured = $g.MeasureString($text, $font)
    }

    $brush = New-Object System.Drawing.SolidBrush($blue)
    $rect = New-Object System.Drawing.RectangleF(0, 0, $size, $size)
    $g.DrawString($text, $font, $brush, $rect, $fmt)

    $brush.Dispose()
    $fmt.Dispose()
    $font.Dispose()
    $bg.Dispose()
    $path.Dispose()
    $g.Dispose()

    if ($WritePreview -and $size -eq 256) {
        $bmp.Save((Join-Path (Split-Path $OutPath) "bern-preview.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    }

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngData.Add($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

# Build a multi-resolution .ico with PNG-compressed frames (Vista+).
$ms = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($ms)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$sizes.Count)

$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $data = $pngData[$i]
    $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$dim)
    $bw.Write([byte]$dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length)
    $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($data in $pngData) { $bw.Write($data) }
$bw.Flush()
[System.IO.File]::WriteAllBytes($OutPath, $ms.ToArray())
$bw.Dispose()
$ms.Dispose()

Write-Host "Created icon: $OutPath"
