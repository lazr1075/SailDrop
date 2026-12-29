Add-Type -AssemblyName System.Drawing
$image=New-Object Drawing.Bitmap 256,256
$g=[Drawing.Graphics]::FromImage($image)
$g.SmoothingMode='AntiAlias'
$path=New-Object Drawing.Drawing2D.GraphicsPath
foreach($a in @(@(0,0,180),@(136,0,270),@(136,136,0),@(0,136,90))){$path.AddArc($a[0],$a[1],120,120,$a[2],90)}
$path.CloseFigure()
$gradient=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(156,256),[Drawing.Color]::FromArgb(67,187,255),[Drawing.Color]::FromArgb(30,83,234))
$g.FillPath($gradient,$path)
$wing=New-Object Drawing.Drawing2D.GraphicsPath
$wing.AddBezier(46,127,37,123,39,115,50,111)
$wing.AddLine(50,111,203,49)
$wing.AddBezier(203,49,212,45,217,50,212,63)
$wing.AddLine(212,63,153,210)
$wing.AddBezier(153,210,148,221,142,221,137,211)
$wing.AddLine(137,211,113,151)
$wing.AddLine(113,151,177,85)
$wing.AddLine(177,85,99,146)
$wing.CloseFigure()
$g.FillPath([Drawing.Brushes]::White,$wing)
$g.Dispose()
$image.Save((Join-Path $PSScriptRoot 'res/drawable/icon.png'),[Drawing.Imaging.ImageFormat]::Png)
$image.Dispose()
python -c "import struct,pathlib; data=pathlib.Path('res/drawable/icon.png').read_bytes();pathlib.Path('app.ico').write_bytes(struct.pack('<HHHBBBBHHII',0,1,1,0,0,0,0,1,32,len(data),22)+data)"
