# Capture l'écran principal en PNG.
# Usage : powershell -ExecutionPolicy Bypass -File outils\capturer.ps1 -Fichier <chemin.png>
param([Parameter(Mandatory)][string]$Fichier)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public static class Dpi { [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); }'
[Dpi]::SetProcessDPIAware() | Out-Null
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$img = New-Object System.Drawing.Bitmap $b.Width, $b.Height
$g = [System.Drawing.Graphics]::FromImage($img)
$g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
$img.Save($Fichier, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $img.Dispose()
$Fichier
