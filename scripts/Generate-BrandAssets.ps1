$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
$root=Split-Path -Parent $PSScriptRoot;$brand=Join-Path $root "assets\brand"
New-Item -ItemType Directory -Force -Path $brand | Out-Null
$bmp=[System.Drawing.Bitmap]::new(256,256,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g=[System.Drawing.Graphics]::FromImage($bmp);$g.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint=[System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$r=[System.Drawing.Rectangle]::new(0,0,256,256)
$b=[System.Drawing.Drawing2D.LinearGradientBrush]::new($r,[System.Drawing.Color]::FromArgb(27,86,65),[System.Drawing.Color]::FromArgb(8,18,24),45)
$g.FillEllipse($b,8,8,240,240);$p=[System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(90,122,184,155),3);$g.DrawEllipse($p,9,9,238,238)
$font=[System.Drawing.Font]::new("Segoe UI",132,[System.Drawing.FontStyle]::Bold,[System.Drawing.GraphicsUnit]::Pixel)
$fmt=[System.Drawing.StringFormat]::new();$fmt.Alignment=[System.Drawing.StringAlignment]::Center;$fmt.LineAlignment=[System.Drawing.StringAlignment]::Center
$white=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(245,244,238))
$g.DrawString("M",$font,$white,[System.Drawing.RectangleF]::new(8,24,240,210),$fmt)
$gold=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(231,184,108));$g.FillEllipse($gold,174,48,42,18)
$ms=[System.IO.MemoryStream]::new();$bmp.Save($ms,[System.Drawing.Imaging.ImageFormat]::Png);$png=$ms.ToArray()
$icoPath=Join-Path $brand "mindmazand.ico";$fs=[System.IO.File]::Create($icoPath);$bw=[System.IO.BinaryWriter]::new($fs)
$bw.Write([UInt16]0);$bw.Write([UInt16]1);$bw.Write([UInt16]1);$bw.Write([Byte]0);$bw.Write([Byte]0);$bw.Write([Byte]0);$bw.Write([Byte]0)
$bw.Write([UInt16]1);$bw.Write([UInt16]32);$bw.Write([UInt32]$png.Length);$bw.Write([UInt32]22);$bw.Write($png);$bw.Dispose();$fs.Dispose()
$wizard=[System.Drawing.Bitmap]::new(164,314,[System.Drawing.Imaging.PixelFormat]::Format24bppRgb);$wg=[System.Drawing.Graphics]::FromImage($wizard)
$wg.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias;$wr=[System.Drawing.Rectangle]::new(0,0,164,314)
$wb=[System.Drawing.Drawing2D.LinearGradientBrush]::new($wr,[System.Drawing.Color]::FromArgb(18,64,49),[System.Drawing.Color]::FromArgb(9,18,24),90);$wg.FillRectangle($wb,$wr)
$wf=[System.Drawing.Font]::new("Segoe UI",58,[System.Drawing.FontStyle]::Bold,[System.Drawing.GraphicsUnit]::Pixel);$wfb=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(244,244,237))
$contour=[System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(50,130,221,202),1)
for ($i=0; $i -lt 9; $i++) {
    $dy=8*$i
    $wg.DrawBezier($contour,-24,(218+$dy),50,(149+$dy),94,(285+$dy),191,(188+$dy))
}
$contour.Dispose()
$wg.DrawImage($bmp,38,27,88,88);$small=[System.Drawing.Font]::new("Segoe UI",15,[System.Drawing.FontStyle]::Bold,[System.Drawing.GraphicsUnit]::Pixel)
$wg.DrawString("MindMazand",$small,$wfb,18,127);$fa=[System.Drawing.Font]::new("Segoe UI",9,[System.Drawing.FontStyle]::Regular,[System.Drawing.GraphicsUnit]::Pixel)
$muted=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(186,208,198));$wg.DrawString("OPERATIONS  /  DESKTOP",$fa,$muted,18,157);$wg.DrawString("Windows   /   x64",$fa,$muted,18,282)
$pen=[System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(231,184,108),3);$wg.DrawLine($pen,18,180,53,180)
$wizard.Save((Join-Path $brand "mindmazand-wizard.bmp"),[System.Drawing.Imaging.ImageFormat]::Bmp)
$wg.Dispose();$wb.Dispose();$wf.Dispose();$wfb.Dispose();$small.Dispose();$fa.Dispose();$muted.Dispose();$pen.Dispose();$wizard.Dispose()
$g.Dispose();$b.Dispose();$p.Dispose();$font.Dispose();$fmt.Dispose();$white.Dispose();$gold.Dispose();$ms.Dispose();$bmp.Dispose()
Write-Host "Generated MindMazand ICO and installer wizard artwork." -ForegroundColor Green
