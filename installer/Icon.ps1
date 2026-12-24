# App icon built from vector shapes at native Windows icon sizes.
Add-Type -AssemblyName System.Drawing
$images = foreach ($size in 16,24,32,48,64,128,256) {
    $bitmap = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform(($size / 64.0), ($size / 64.0))
    $teal = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(0,96,93))
    $g.FillEllipse($teal, 0, 0, 64, 64)
    $g.FillEllipse([Drawing.Brushes]::White, 16, 12, 29, 29)
    $g.FillEllipse([Drawing.Brushes]::White, 16, 25, 29, 29)
    $g.FillRectangle([Drawing.Brushes]::White, 16, 26, 29, 15)
    $g.FillRectangle($teal, 28, 18, 5, 11)
    $g.FillEllipse($teal, 35, 4, 24, 24)
    $g.FillEllipse([Drawing.Brushes]::Aquamarine, 38, 7, 18, 18)
    $g.FillEllipse($teal, 44, 4, 15, 15)
    $bytes = [IO.MemoryStream]::new()
    $bitmap.Save($bytes,[Drawing.Imaging.ImageFormat]::Png)
    [pscustomobject]@{Size=$size; Data=$bytes.ToArray()}
    $bytes.Dispose()
    $teal.Dispose()
    $g.Dispose()
    $bitmap.Dispose()
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\..\out\MouseDoze.ico"))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$images.Length)
    $offset = 6 + 16*$images.Length
    foreach ($entry in $images) {
        $writer.Write([byte]($entry.Size % 256))
        $writer.Write([byte]($entry.Size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$entry.Data.Length)
        $writer.Write([int]$offset)
        $offset += $entry.Data.Length
    }
    foreach ($entry in $images) { $writer.Write($entry.Data) }
} finally { $writer.Dispose() }
