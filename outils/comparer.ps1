# Compare deux images sur une zone : écart moyen par pixel, part des pixels qui diffèrent de plus de 24, image
# côte à côte et carte des écarts.
# Usage : powershell -ExecutionPolicy Bypass -File outils\comparer.ps1 -Maquette <référence.png> -Capture
# <capture.png> -Zone "x0,y0,x1,y1" [-Sortie <dossier>]
param([Parameter(Mandatory)][string]$Maquette, [Parameter(Mandatory)][string]$Capture,
      [Parameter(Mandatory)][string]$Zone, [string]$Sortie)
# Par défaut, à côté de la capture.
if (-not $Sortie) { $Sortie = Split-Path -Parent (Resolve-Path $Capture).Path }
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Drawing; using System.Drawing.Imaging;
public static class Ecarts {
  public static double[] Mesurer(Bitmap a, Bitmap b, Rectangle z, Bitmap carte) {
    long somme = 0, differents = 0, n = 0;
    for (int y = z.Top; y < z.Bottom; y++)
      for (int x = z.Left; x < z.Right; x++) {
        Color p = a.GetPixel(x, y), q = b.GetPixel(x, y);
        int d = Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B)));
        somme += d; n++; if (d > 24) differents++;
        int v = Math.Min(255, d * 4); carte.SetPixel(x - z.Left, y - z.Top, Color.FromArgb(v, v, v));
      }
    return new double[] { (double)somme / n, 100.0 * differents / n };
  }
}
'@
$c = $Zone.Split(',') | ForEach-Object { [int]$_ }
$z = [System.Drawing.Rectangle]::FromLTRB($c[0], $c[1], $c[2], $c[3])
$a = [System.Drawing.Bitmap]::FromFile((Resolve-Path $Maquette))
$b = [System.Drawing.Bitmap]::FromFile((Resolve-Path $Capture))
$carte = New-Object System.Drawing.Bitmap $z.Width, $z.Height
$r = [Ecarts]::Mesurer($a, $b, $z, $carte)
$nom = [IO.Path]::GetFileNameWithoutExtension($Capture) + '_' + ($Zone -replace ',', '-')
$carte.Save((Join-Path $Sortie "$nom`_ecarts.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$k = 3
$cote = New-Object System.Drawing.Bitmap ($z.Width * $k), ($z.Height * $k * 2 + 4)
$g = [System.Drawing.Graphics]::FromImage($cote)
$g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'; $g.Clear([System.Drawing.Color]::Magenta)
$g.DrawImage($a, [System.Drawing.Rectangle]::new(0, 0, $z.Width * $k, $z.Height * $k), $z, 'Pixel')
$g.DrawImage($b, [System.Drawing.Rectangle]::new(0, $z.Height * $k + 4, $z.Width * $k, $z.Height * $k), $z, 'Pixel')
$cote.Save((Join-Path $Sortie "$nom`_cote.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $cote.Dispose(); $carte.Dispose(); $a.Dispose(); $b.Dispose()
'Zone {0} : écart moyen {1:N1} sur 255, {2:N1} % des pixels diffèrent de plus de 24' -f $Zone, $r[0], $r[1]
