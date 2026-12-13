# Offline ICO packaging only; the master artwork is never modified.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase
$root=Split-Path $PSScriptRoot -Parent
$directory=Join-Path $root 'src/TyperMan/Assets/Icons'
$source=[Windows.Media.Imaging.BitmapImage]::new([Uri]::new((Join-Path $directory 'Quill.png')))
$sizes=@(16,32,48,64,128,256)
$frames=[Collections.Generic.List[byte[]]]::new()
foreach($size in $sizes){
 $visual=[Windows.Media.DrawingVisual]::new()
 [Windows.Media.RenderOptions]::SetBitmapScalingMode($visual,[Windows.Media.BitmapScalingMode]::HighQuality)
 $draw=$visual.RenderOpen();$draw.DrawImage($source,[Windows.Rect]::new(0,0,$size,$size));$draw.Close()
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($visual);$bitmap.Freeze()
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
 $memory=[IO.MemoryStream]::new();$encoder.Save($memory);$frames.Add($memory.ToArray());$memory.Dispose()
}
$stream=[IO.File]::Create((Join-Path $directory 'Quill.ico'));$writer=[IO.BinaryWriter]::new($stream)
try{
 $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]6)
 $offset=6+16*6
 for($i=0;$i -lt 6;$i++){
  $side=if($sizes[$i] -eq 256){0}else{$sizes[$i]}
  $writer.Write([byte]$side);$writer.Write([byte]$side);$writer.Write([byte]0);$writer.Write([byte]0)
  $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32]$frames[$i].Length);$writer.Write([uint32]$offset)
  $offset+=$frames[$i].Length
 }
 foreach($bytes in $frames){$writer.Write($bytes)}
}finally{$writer.Dispose()}
Write-Host 'Created Quill.ico: 16, 32, 48, 64, 128, 256 pixels with PNG alpha.'
