$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$src=[Drawing.Bitmap]::FromFile("$PSScriptRoot\Shidao.png")
$sizes=16,20,24,28,32,40,48,56,64,96,128,256
$frames=[Collections.Generic.List[byte[]]]::new()
try {
 foreach($size in $sizes) {
  $bitmap=[Drawing.Bitmap]::new($size,$size,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g=[Drawing.Graphics]::FromImage($bitmap)
  $buffer=[IO.MemoryStream]::new()
  try {
   $g.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
   $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
   $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
   # Exclude only the wide transparent margins of the website artwork.
   $g.DrawImage($src,[Drawing.Rectangle]::new(0,0,$size,$size),174,183,904,904,[Drawing.GraphicsUnit]::Pixel)
   $bitmap.Save($buffer,[Drawing.Imaging.ImageFormat]::Png)
   $frames.Add($buffer.ToArray())
  } finally {$buffer.Dispose();$g.Dispose();$bitmap.Dispose()}
 }
}finally{$src.Dispose()}
$w=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\Shidao.ico"))
try {
 $w.Write([uint16]0); $w.Write([uint16]1);$w.Write([uint16]$sizes.Count)
 $offset=6+16*$sizes.Count
 for($i=0;$i -lt $sizes.Count;$i++){
  $n=[byte]($sizes[$i]%256)
  $w.Write($n);$w.Write($n);$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]32)
  $w.Write([int]$frames[$i].Length);$w.Write([int]$offset);$offset+=$frames[$i].Length
 }
 foreach($frame in $frames){$w.Write($frame)}
}finally{$w.Dispose()}
