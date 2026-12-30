# Package the original 0.2 pointer at native Windows icon sizes.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore
$source=Join-Path $PSScriptRoot 'Fluxor.App/Fluxor.ico'
$original=[Windows.Media.Imaging.BitmapDecoder]::Create([uri]$source,'None','OnLoad').Frames[0]
$frames=foreach($size in 16,20,24,32,40,48,64,96,128) {
    $scale=$size/$original.PixelWidth
    $bmp=[Windows.Media.Imaging.TransformedBitmap]::new($original,[Windows.Media.ScaleTransform]::new($scale,$scale))
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $stream=[IO.MemoryStream]::new()
    $encoder.Save($stream)
    [pscustomobject]@{Size=$size;Bytes=$stream.ToArray()}
    $stream.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'Fluxor.App/FluxorStudio.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset=6+16*$frames.Count
    foreach($frame in $frames){
        $writer.Write([byte]($frame.Size % 256))
        $writer.Write([byte]($frame.Size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frame.Bytes.Length)
        $writer.Write([uint32]$offset)
        $offset+=$frame.Bytes.Length
    }
    foreach($frame in $frames){$writer.Write([byte[]]$frame.Bytes)}
} finally { $writer.Dispose() }
