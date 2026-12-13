using namespace System.Drawing
using namespace System.Drawing.Drawing2D

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$OutputPath = Join-Path $PSScriptRoot '../src/MiniRedmiWakeup/Assets/Wakeup.ico'

function New-IconFrame([int]$size) {
  $bitmap = [Bitmap]::new($size, $size)
  $graphics = [Graphics]::FromImage($bitmap)
  $stream = [System.IO.MemoryStream]::new()
  $body = [GraphicsPath]::new()
  $screen = [LinearGradientBrush]::new([Rectangle]::new(0, 16, 256, 180),
    [Color]::FromArgb(255, 136, 41), [Color]::FromArgb(225, 47, 26), 65.0)
  $pen = [Pen]::new([Color]::White, 19)
  try {
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.ScaleTransform($size / 256.0, $size / 256.0)
    $pen.StartCap = $pen.EndCap = [LineCap]::Round
    $body.AddArc(4, 20, 48, 48, 180, 90)
    $body.AddArc(204, 20, 48, 48, 270, 90)
    $body.AddArc(204, 146, 48, 48, 0, 90)
    $body.AddArc(4, 146, 48, 48, 90, 90)
    $body.CloseFigure()
    $graphics.FillPath($screen, $body)
    $graphics.DrawArc($pen, 78, 60, 100, 100, -45, 270)
    $graphics.DrawLine($pen, 128, 48, 128, 100)
    $pen.Color = [Color]::FromArgb(255, 111, 35)
    $pen.Width = 24
    $graphics.DrawLine($pen, 72, 224, 184, 224)
    $bitmap.Save($stream, [Imaging.ImageFormat]::Png)
    return ,$stream.ToArray()
  }
  finally {
    $pen.Dispose()
    $screen.Dispose()
    $body.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
    $stream.Dispose()
  }
}

$frames = foreach ($size in 16, 20, 24, 32, 40, 48, 64, 96, 128, 256) {
  [pscustomobject]@{ Size = $size; Bytes = New-IconFrame $size }
}
$buffer = [System.IO.MemoryStream]::new()
$writer = [System.IO.BinaryWriter]::new($buffer)
try {
  $writer.Write([uint16]0)
  $writer.Write([uint16]1)
  $writer.Write([uint16]$frames.Count)

  # ICO directory entries are 16 bytes each. A zero dimension encodes 256 pixels.
  $offset = 6 + 16 * $frames.Count
  foreach ($frame in $frames) {
    $dimension = [byte]($frame.Size % 256)
    $writer.Write($dimension)
    $writer.Write($dimension)
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$frame.Bytes.Length)
    $writer.Write([uint32]$offset)
    $offset += $frame.Bytes.Length
  }
  foreach ($frame in $frames) { $writer.Write($frame.Bytes) }
  [System.IO.File]::WriteAllBytes($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath), $buffer.ToArray())
}
finally { $writer.Dispose() }
