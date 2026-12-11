# Tạo Assets\app.ico (nhiều kích thước, PNG nén) - chạy: powershell -File tools\make-icon.ps1
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$sizes = 16,24,32,48,64,128,256
function New-Png([int]$s) {
    $bmp = New-Object Drawing.Bitmap $s,$s,([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.Clear([Drawing.Color]::Transparent)
    $r = [int]($s * 0.22); $d = $r * 2
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0,0,$d,$d,180,90); $path.AddArc($s-$d-1,0,$d,$d,270,90)
    $path.AddArc($s-$d-1,$s-$d-1,$d,$d,0,90); $path.AddArc(0,$s-$d-1,$d,$d,90,90); $path.CloseFigure()
    $br = New-Object Drawing.Drawing2D.LinearGradientBrush ([Drawing.Point]::new(0,0)),([Drawing.Point]::new($s,$s)),([Drawing.Color]::FromArgb(255,255,214,64)),([Drawing.Color]::FromArgb(255,255,171,0))
    $g.FillPath($br,$path)
    $font = New-Object Drawing.Font 'Segoe UI',([single]($s*0.56)),([Drawing.FontStyle]::Bold),([Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object Drawing.StringFormat; $sf.Alignment='Center'; $sf.LineAlignment='Center'
    $rect = New-Object Drawing.RectangleF 0,([single]($s*0.03)),$s,$s
    $g.DrawString('K',$font,(New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255,31,33,37))),$rect,$sf)
    if ($s -ge 48) {   # chấm "offline" nhỏ ở góc dưới phải
        $dd = [int]($s*0.30); $x = $s-$dd-[int]($s*0.06); $y = $s-$dd-[int]($s*0.06)
        $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255,31,33,37))),$x,$y,$dd,$dd)
        $pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(255,255,214,64)),([single]($s*0.04))
        $cx = $x+$dd/2; $cy=$y+$dd/2; $a=$dd*0.22
        $g.DrawLine($pen,[single]$cx,[single]($cy-$a),[single]$cx,[single]($cy+$a))
        $g.DrawLine($pen,[single]($cx-$a),[single]($cy+$a*0.1),[single]$cx,[single]($cy+$a))
        $g.DrawLine($pen,[single]($cx+$a),[single]($cy+$a*0.1),[single]$cx,[single]($cy+$a))
    }
    $ms = New-Object IO.MemoryStream; $bmp.Save($ms,[Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
    ,$ms.ToArray()
}
$pngs = @{}; foreach ($s in $sizes) { $pngs[$s] = New-Png $s }
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16*$sizes.Count
foreach ($s in $sizes) {
    $b = $s; if ($s -ge 256) { $b = 0 }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$s].Length); $w.Write([uint32]$offset); $offset += $pngs[$s].Length
}
foreach ($s in $sizes) { $w.Write($pngs[$s]) }
New-Item -ItemType Directory -Force "$root\Assets" | Out-Null
[IO.File]::WriteAllBytes("$root\Assets\app.ico",$out.ToArray())
[IO.File]::WriteAllBytes("$root\Assets\app-256.png",$pngs[256])
"OK: $root\Assets\app.ico"
