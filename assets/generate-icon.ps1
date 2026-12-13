param(
    [string]$OutputPath = "$PSScriptRoot\CatPawLock.ico"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath {
    param([float]$x, [float]$y, [float]$w, [float]$h, [float]$r)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-PawBitmap {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        $s = [float]$Size
        $margin = $s * 0.04
        $bgSize = $s - ($margin * 2)
        $radius = $bgSize * 0.28

        # Warm oatmeal cream rounded squircle background
        $bgPath = New-RoundedRectPath $margin $margin $bgSize $bgSize $radius
        $ptTop = New-Object System.Drawing.PointF -ArgumentList @([float]$margin, [float]$margin)
        $ptBottom = New-Object System.Drawing.PointF -ArgumentList @([float]$margin, [float]($margin + $bgSize))
        $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $ptTop,
            $ptBottom,
            [System.Drawing.Color]::FromArgb(255, 253, 248, 242),
            [System.Drawing.Color]::FromArgb(255, 247, 236, 224)
        )
        $g.FillPath($bgBrush, $bgPath)

        $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 234, 220, 206), [Math]::Max(1.0, $s * 0.025))
        $g.DrawPath($borderPen, $bgPath)
        $borderPen.Dispose()
        $bgBrush.Dispose()
        $bgPath.Dispose()

        # Terracotta cat paw pad
        $pawBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 217, 119, 87))

        $toes = @(
            @{ cx = 0.265; cy = 0.44; rx = 0.082; ry = 0.105; angle = -24.0 },
            @{ cx = 0.415; cy = 0.30; rx = 0.084; ry = 0.112; angle = -8.0  },
            @{ cx = 0.585; cy = 0.30; rx = 0.084; ry = 0.112; angle = 8.0   },
            @{ cx = 0.735; cy = 0.44; rx = 0.082; ry = 0.105; angle = 24.0  }
        )

        foreach ($t in $toes) {
            $state = $g.Save()
            $g.TranslateTransform($s * $t.cx, $s * $t.cy)
            $g.RotateTransform([float]$t.angle)
            $rx = $s * $t.rx
            $ry = $s * $t.ry
            $g.FillEllipse($pawBrush, -$rx, -$ry, $rx * 2, $ry * 2)
            $g.Restore($state)
        }

        $g.FillEllipse($pawBrush, $s * 0.30, $s * 0.48, $s * 0.40, $s * 0.28)
        $g.FillEllipse($pawBrush, $s * 0.25, $s * 0.55, $s * 0.27, $s * 0.23)
        $g.FillEllipse($pawBrush, $s * 0.48, $s * 0.55, $s * 0.27, $s * 0.23)

        if ($Size -ge 32) {
            $hiBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(75, 255, 248, 242))
            $g.FillEllipse($hiBrush, $s * 0.41, $s * 0.53, $s * 0.14, $s * 0.07)
            $hiBrush.Dispose()
        }

        $pawBrush.Dispose()
        return $bmp
    }
    finally {
        $g.Dispose()
    }
}

function Convert-BitmapToDibIconBytes {
    param([System.Drawing.Bitmap]$Bitmap)

    $w = $Bitmap.Width
    $h = $Bitmap.Height
    $andRowBytes = [int]([Math]::Ceiling($w / 32.0) * 4)
    $xorBytesLen = $w * $h * 4
    $andBytesLen = $andRowBytes * $h

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    try {
        # BITMAPINFOHEADER (40 bytes)
        $bw.Write([UInt32]40)                 # biSize
        $bw.Write([Int32]$w)                  # biWidth
        $bw.Write([Int32]($h * 2))            # biHeight (XOR + AND)
        $bw.Write([UInt16]1)                  # biPlanes
        $bw.Write([UInt16]32)                 # biBitCount (32bpp BGRA)
        $bw.Write([UInt32]0)                  # biCompression (BI_RGB)
        $bw.Write([UInt32]($xorBytesLen + $andBytesLen)) # biSizeImage
        $bw.Write([Int32]0)                   # biXPelsPerMeter
        $bw.Write([Int32]0)                   # biYPelsPerMeter
        $bw.Write([UInt32]0)                  # biClrUsed
        $bw.Write([UInt32]0)                  # biClrImportant

        # Bottom-up BGRA XOR bitmap
        $rect = New-Object System.Drawing.Rectangle(0, 0, $w, $h)
        $bmpData = $Bitmap.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $stride = $bmpData.Stride
            $rowBuf = New-Object byte[] ($w * 4)
            for ($y = $h - 1; $y -ge 0; $y--) {
                $rowPtr = [IntPtr]($bmpData.Scan0.ToInt64() + ($y * $stride))
                [System.Runtime.InteropServices.Marshal]::Copy($rowPtr, $rowBuf, 0, $rowBuf.Length)
                $bw.Write($rowBuf)
            }
        }
        finally {
            $Bitmap.UnlockBits($bmpData)
        }

        # AND mask (all zeroes because 32-bit alpha channel controls transparency)
        $andMask = New-Object byte[] $andBytesLen
        $bw.Write($andMask)
        $bw.Flush()
        return ,$ms.ToArray()
    }
    finally {
        $bw.Dispose()
        $ms.Dispose()
    }
}

function Convert-BitmapToPngBytes {
    param([System.Drawing.Bitmap]$Bitmap)
    $ms = New-Object System.IO.MemoryStream
    try {
        $Bitmap.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        return ,$ms.ToArray()
    }
    finally {
        $ms.Dispose()
    }
}

$sizes = @(16, 24, 32, 48, 64, 256)
$frames = @()
foreach ($sz in $sizes) {
    $bmp = Render-PawBitmap -Size $sz
    try {
        if ($sz -ge 256) {
            $bytes = Convert-BitmapToPngBytes -Bitmap $bmp
        }
        else {
            $bytes = Convert-BitmapToDibIconBytes -Bitmap $bmp
        }
        $frames += ,@{ Size = $sz; Bytes = $bytes }
    }
    finally {
        $bmp.Dispose()
    }
}

$outDir = Split-Path -Parent $OutputPath
if ($outDir -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}

$fs = [System.IO.File]::Create($OutputPath)
$bw = New-Object System.IO.BinaryWriter($fs)
try {
    # ICONDIR header
    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$frames.Count)

    $offset = 6 + (16 * $frames.Count)
    foreach ($frame in $frames) {
        $dimByte = if ($frame.Size -ge 256) { [byte]0 } else { [byte]$frame.Size }
        $bw.Write($dimByte)
        $bw.Write($dimByte)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([UInt16]1)
        $bw.Write([UInt16]32)
        $bw.Write([UInt32]$frame.Bytes.Length)
        $bw.Write([UInt32]$offset)
        $offset += $frame.Bytes.Length
    }

    foreach ($frame in $frames) {
        $bw.Write([byte[]]$frame.Bytes)
    }
}
finally {
    $bw.Dispose()
    $fs.Dispose()
}

Write-Host "Generated icon: $OutputPath ($($sizes -join ', ') px)"
