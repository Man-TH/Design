# Peint tous les widgets, dans toutes leurs tailles, sur une image PNG (« Design.exe /planche »). N'agit pas
# sur le bureau.
# Usage : powershell -ExecutionPolicy Bypass -File outils\planche.ps1 -Sortie <fichier.png>
param([Parameter(Mandatory = $true)][string]$Sortie)
$ErrorActionPreference = 'Stop'
$exe = Join-Path (Split-Path $PSScriptRoot) 'sortie\Design.exe'
if (-not (Test-Path $exe)) { throw "absent : $exe" }
$bmp = [IO.Path]::ChangeExtension([IO.Path]::GetFullPath($Sortie), '.bmp')
$p = Start-Process -FilePath $exe -ArgumentList '/planche', ('"' + $bmp + '"') -PassThru -Wait -WindowStyle Hidden
if ($p.ExitCode -ne 0 -or -not (Test-Path $bmp)) { throw "planche non écrite (code $($p.ExitCode))" }
Add-Type -AssemblyName System.Drawing
$img = [System.Drawing.Image]::FromFile($bmp)
try {
  $opaque = New-Object System.Drawing.Bitmap $img.Width, $img.Height
  $g = [System.Drawing.Graphics]::FromImage($opaque); $g.DrawImage($img, 0, 0, $img.Width, $img.Height); $g.Dispose()
  $opaque.Save([IO.Path]::GetFullPath($Sortie), [System.Drawing.Imaging.ImageFormat]::Png); $opaque.Dispose()
} finally { $img.Dispose() }
Remove-Item $bmp
$liste = $bmp + '.erreurs.txt'
if (Test-Path $liste) { Get-Content $liste | ForEach-Object { "erreur : $_" }; Remove-Item $liste }
[IO.Path]::GetFullPath($Sortie)
