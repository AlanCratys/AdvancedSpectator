param([string]$Target)
Add-Type -AssemblyName System.Drawing
$bitmap=[Drawing.Bitmap]::new(1024,1024)
$g=[Drawing.Graphics]::FromImage($bitmap)
$g.ScaleTransform(4,4)
$g.SmoothingMode='AntiAlias'
$g.TextRenderingHint='AntiAliasGridFit'
function Ink($hex){[Drawing.ColorTranslator]::FromHtml($hex)}
function BrushOf($c){[Drawing.SolidBrush]::new((Ink $c))}
function Stroke($c,$w){[Drawing.Pen]::new((Ink $c),$w)}
function Segment($x,$y,$u,$v,$c,$w){$g.DrawLine((Stroke $c $w),[int]$x,[int]$y,[int]$u,[int]$v)}
function DotAt($x,$y,$r,$c){$g.FillEllipse((BrushOf $c),[int]($x-$r),[int]($y-$r),[int](2*$r),[int](2*$r))}
function PolygonOf($c,$coords){$points=for($i=0;$i -lt $coords.Count;$i+=2){[Drawing.Point]::new($coords[$i],$coords[$i+1])};$g.FillPolygon((BrushOf $c),[Drawing.Point[]]$points)}
function TypeAt($s,$x,$y,$px,$c){$f=[Drawing.Font]::new('Consolas',$px,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel);$g.DrawString($s,$f,(BrushOf $c),[single]$x,[single]$y);$f.Dispose()}
$dark='#0D141B'; $white='#F7F3DF'
switch($Target){
 'AdvancedSpectator' {$accent='#FF833E';$slug='SPECTATOR';$id='01'}
 'LethalChinese' {$accent='#FF5555';$slug='CHINESE';$id='02'}
 'PlanetLootScan' {$accent='#6AE9B8';$slug='LOOT SCAN';$id='03'}
}
$g.Clear((Ink $dark))
for($i=8;$i -lt 255;$i+=16){Segment $i 0 $i 255 '#19232C' 0.7; Segment 0 $i 255 $i '#19232C' 0.7}
PolygonOf $accent @(0,0,256,0,256,9,0,9)
TypeAt 'ALAN / TEAM' 11 13 17 $white
TypeAt "V81.$id" 178 14 16 $accent
foreach($i in 0,1,2,3){$x=if($i%2){237}else{19};$y=if($i -ge 2){194}else{46};$a=if($x -eq 19){20}else{-20};$b=if($y -eq 46){20}else{-20};Segment $x $y ($x+$a) $y $accent 4;Segment $x $y $x ($y+$b) $accent 4}
switch($id){
 '01' {
 $gp=New-Object Drawing.Drawing2D.GraphicsPath
 $gp.AddBezier(31,120,90,40,166,40,225,120); $gp.AddBezier(225,120,166,200,90,200,31,120)
 $g.FillPath((BrushOf $white),$gp)
 DotAt 128 120 51 $dark; DotAt 128 120 43 $accent;DotAt 128 120 23 $dark; DotAt 144 102 9 $white
 Segment 23 120 57 120 $accent 4;Segment 199 120 233 120 $accent 4
 }
 '02' {
 PolygonOf $accent @(51,58,185,58,205,78,205,162,158,162,128,190,128,162,51,162)
 $g.DrawRectangle((Stroke $white 10),86,90,84,40)
 Segment 128 69 128 150 $white 11
 Segment 74 177 106 177 $white 5
 }
 '03' {
 $g.DrawEllipse((Stroke '#325F58' 2),43,58,170,124)
 $g.DrawEllipse((Stroke '#325F58' 2),26,93,204,54)
 PolygonOf $dark @(66,86,128,54,190,86,190,151,128,185,66,151)
 PolygonOf $white @(71,87,128,57,185,87,128,117)
 PolygonOf $accent @(70,94,125,123,125,182,70,152)
 PolygonOf '#359E7C' @(131,123,186,94,186,152,131,182)
 PolygonOf $dark @(92,75,105,68,162,98,162,123,149,130,149,105)
 Segment 33 136 218 105 $dark 9; Segment 33 136 218 105 $white 3
 DotAt 218 105 5 $accent
 }
}
PolygonOf $accent @(0,208,256,208,256,256,0,256)
TypeAt $slug 10 210 35 $dark
for($i=0;$i -lt 3;$i++){ $x=211+14*$i; Segment $x 246 ($x+10) 218 $dark 7 }
$small=[Drawing.Bitmap]::new(256,256);$paint=[Drawing.Graphics]::FromImage($small);$paint.InterpolationMode='HighQualityBicubic';$paint.DrawImage($bitmap,0,0,256,256)
$small.Save((Join-Path (Get-Location) 'thunderstore/icon.png'),[Drawing.Imaging.ImageFormat]::Png)
$paint.Dispose();$g.Dispose();$small.Dispose();$bitmap.Dispose()
