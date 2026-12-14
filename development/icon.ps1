Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$imgs=foreach($size in 16,20,24,32,40,48,64,128,256){
    $v=[Windows.Media.DrawingVisual]::new()
    $c=$v.RenderOpen()
    $c.PushTransform([Windows.Media.ScaleTransform]::new($size/64,$size/64))
    function Draw-Glyph($color,$path) {
        $c.DrawGeometry([Windows.Media.BrushConverter]::new().ConvertFromString($color),$null,[Windows.Media.Geometry]::Parse($path))
    }
    Draw-Glyph '#122747' 'M14,1 H50 Q63,1 63,14 V50 Q63,63 50,63 H14 Q1,63 1,50 V14 Q1,1 14,1Z'
    Draw-Glyph '#5DE3D3' 'M14,26 V12 L24,18 32,6 40,18 50,12 V26 Z'
    Draw-Glyph '#F1F9FF' 'M8,38 Q10,26 21,26 H43 Q54,26 56,38 L59,50 Q59,61 49,55 L41,47 H23 L15,55 Q5,61 5,50Z'
    Draw-Glyph '#122747' 'M17,30 H23 V35 H28 V41 H23 V46 H17 V41 H12 V35 H17Z M45,30 A4,4 0 1 0 45.01,30 Z M39,38 A4,4 0 1 0 39.01,38 Z'
    $c.Pop();$c.Close()
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($v)
    $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream=[IO.MemoryStream]::new();$enc.Save($stream)
    [pscustomobject]@{Size=$size;Data=$stream.ToArray()}
}
$w=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\pad.ico"))
try{
    $w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]$imgs.Count)
    $offset=6+16*$imgs.Count
    foreach($im in $imgs){
        $w.Write([byte]($im.Size%256));$w.Write([byte]($im.Size%256));$w.Write([uint16]0)
        $w.Write([uint16]1);$w.Write([uint16]32);$w.Write([int]$im.Data.Length);$w.Write([int]$offset);$offset+=$im.Data.Length
    }
    foreach($im in $imgs){$w.Write($im.Data)}
}finally{$w.Dispose()}
