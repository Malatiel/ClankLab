param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$stream = [IO.MemoryStream]::new()
$bitmap = [Drawing.Bitmap]::new(256,256)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$pen = [Drawing.Pen]::new([Drawing.Color]::FromArgb(119,237,198),19)
try {
    $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([Drawing.Color]::FromArgb(16,20,25))
    $pen.StartCap = $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
    $heights = @(26,59,90,48,72,30)
    for ($i=0; $i -lt 6; $i++) {
        $x = 48+32*$i
        $graphics.DrawLine($pen,$x,(128-$heights[$i]),$x,(128+$heights[$i]))
    }
    $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $writer = [IO.BinaryWriter]::new([IO.File]::Create($Destination))
    try {
        $writer.Write([byte[]](0,0,1,0,1,0,0,0,0,0,1,0,32,0))
        $writer.Write([int]$stream.Length)
        $writer.Write([int]22)
        $writer.Write($stream.ToArray())
    } finally { $writer.Dispose() }
} finally {
    $graphics.Dispose()
    $pen.Dispose()
    $bitmap.Dispose()
    $stream.Dispose()
}
