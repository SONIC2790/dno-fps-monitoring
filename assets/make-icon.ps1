Add-Type -AssemblyName System.Drawing
$shapes = @(
    @{ Color = '#2D8CEB'; Points = @(1,4,4,1,12,1,15,4,15,12,12,15,4,15,1,12) },
    @{ Color = '#14171B'; Points = @(3,5,5,3,11,3,13,5,13,11,11,13,5,13,3,11) },
    @{ Color = '#E6E9ED'; Points = @(4,9,6,9,8,5,9,9,10,7,12,7,12,9,11,9,9,12,8,9,7,11,4,11) }
)
$items = foreach ($size in 16,20,24,32,48,64,256) {
    $bmp = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($size / 16.0,$size / 16.0)
    foreach ($shape in $shapes) {
        $brush = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($shape.Color))
        $points = for($j=0; $j -lt $shape.Points.Count; $j+=2) {
            [Drawing.PointF]::new($shape.Points[$j],$shape.Points[$j+1])
        }
        $g.FillPolygon($brush,[Drawing.PointF[]]$points)
        $brush.Dispose()
    }
    $g.Dispose()
    $stream = [IO.MemoryStream]::new()
    $bmp.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    if($size -eq 256){[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'DNO.FPS.png'),$stream.ToArray())}
    [pscustomobject]@{ Size = $size; Bytes = $stream.ToArray() }
    $stream.Dispose()
    $bmp.Dispose()
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'DNO.FPS.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$items.Count)
    $offset = 6 + 16 * $items.Count
    foreach($item in $items) {
        $dimension = [byte]($item.Size % 256)
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$item.Bytes.Length)
        $writer.Write([uint32]$offset)
        $offset += $item.Bytes.Length
    }
    foreach($item in $items){$writer.Write([byte[]]$item.Bytes)}
} finally { $writer.Dispose() }
