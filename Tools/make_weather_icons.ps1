# Draws the four little weather pictures of the clock. Usage: make_weather_icons.ps1 <folder>
param([string]$Out)
Add-Type -AssemblyName System.Drawing
function New-Brush([int]$r, [int]$g, [int]$b) { New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, $r, $g, $b)) }
$dark = New-Brush 70 36 14; $gold = New-Brush 255 205 64; $light = New-Brush 255 232 140; $white = New-Brush 250 246 236; $grey = New-Brush 196 205 214; $blue = New-Brush 92 178 232; $pale = New-Brush 226 234 250
function Add-Cloud($g, $fill, [float]$x, [float]$y, [float]$s, [float]$grow) {
  foreach ($c in @(@(40, 70, 26), @(74, 52, 36), @(106, 72, 25), @(72, 76, 24))) { $r = ($c[2] + $grow) * $s; $g.FillEllipse($fill, [float]($x + $c[0] * $s - $r), [float]($y + $c[1] * $s - $r), 2 * $r, 2 * $r) }
  $g.FillRectangle($fill, [float]($x + (40 - $grow) * $s), [float]($y + 70 * $s), [float]((66 + 2 * $grow) * $s), [float]((26 + $grow) * $s))
}
function Add-Sun($g, [float]$x, [float]$y, [float]$s) {
  foreach ($pass in 0, 1) {
    $fill = if ($pass) { $gold } else { $dark }; $o = if ($pass) { 0 } else { 5 }
    for ($i = 0; $i -lt 8; $i++) {
      $m = $g.Save(); $g.TranslateTransform($x, $y); $g.RotateTransform($i * 45)
      $w = (9 + $o) * $s; $g.FillEllipse($fill, -$w, [float](-(60 + $o) * $s), 2 * $w, [float]((24 + 2 * $o) * $s)); $g.Restore($m)
    }
    $r = (31 + $o) * $s; $g.FillEllipse($fill, $x - $r, $y - $r, 2 * $r, 2 * $r)
  }
  $r = 17 * $s; $g.FillEllipse($light, $x - $r - 5 * $s, $y - $r - 6 * $s, 2 * $r, 2 * $r)
}
foreach ($n in 'sunny', 'cloudy', 'rainy', 'moon') {
  $b = New-Object Drawing.Bitmap 144, 144; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
  if ($n -eq 'sunny') { Add-Sun $g 72 72 1 }
  if ($n -eq 'cloudy') { Add-Sun $g 98 50 .66; Add-Cloud $g $dark 0 26 .95 6; Add-Cloud $g $white 0 26 .95 0 }
  if ($n -eq 'rainy') {
    foreach ($x in 42, 74, 106) { foreach ($q in @($dark, 14), @($blue, 7)) { $p = New-Object Drawing.Pen $q[0], $q[1]; $p.StartCap = $p.EndCap = 'Round'; $g.DrawLine($p, $x, 106, $x - 9, 128); $p.Dispose() } }
    Add-Cloud $g $dark 0 2 .98 6; Add-Cloud $g $grey 0 2 .98 0
  }
  if ($n -eq 'moon') {
    foreach ($q in @($dark, 6), @($pale, 0)) {
      $a = New-Object Drawing.Drawing2D.GraphicsPath; $r = 50 + $q[1]; $a.AddEllipse(68 - $r, 72 - $r, 2 * $r, 2 * $r); $cut = New-Object Drawing.Drawing2D.GraphicsPath; $r = 42 - $q[1]; $cut.AddEllipse(94 - $r, 58 - $r, 2 * $r, 2 * $r)
      $g.SetClip($cut, 'Exclude'); $g.FillPath($q[0], $a); $g.ResetClip()
    }
  }
  $g.Dispose(); $b.Save((Join-Path $Out "weather_$n.png"), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
}
