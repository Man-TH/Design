# Demande à Design l'image de chaque carte de widget et la convertit en PNG.
# Le fond et les jauges, composés par Windows, n'y paraissent pas.
# Usage : powershell -ExecutionPolicy Bypass -File outils\images_widgets.ps1 -Donnees sortie\donnees -Sortie
# <dossier>
param([Parameter(Mandatory = $true)][string]$Donnees, [Parameter(Mandatory = $true)][string]$Sortie)
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class F {
  public delegate bool Rappel(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(Rappel r, IntPtr l);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
  [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  public static List<KeyValuePair<IntPtr, string>> Colonnes() {
    var l = new List<KeyValuePair<IntPtr, string>>();
    EnumWindows(delegate (IntPtr h, IntPtr x) { var s = new StringBuilder(256); GetWindowText(h, s, 256);
      if (s.ToString().StartsWith("Design.Widgets")) l.Add(new KeyValuePair<IntPtr, string>(h, s.ToString())); return true; }, IntPtr.Zero);
    return l; }
}
'@
$m = [F]::RegisterWindowMessage('Design.Diagnostic.Image')
New-Item -ItemType Directory -Force $Sortie | Out-Null
foreach ($c in [F]::Colonnes()) {
  [void][F]::SendMessage($c.Key, $m, [IntPtr]::Zero, [IntPtr]::Zero)
  $bmp = Join-Path $Donnees ($c.Value + '.bmp')
  if (-not (Test-Path $bmp)) { "absent : $bmp"; continue }
  $img = [System.Drawing.Image]::FromFile($bmp)
  # Fond sombre sous l'image transparente, comme sur le bureau.
  $fond = New-Object System.Drawing.Bitmap $img.Width, $img.Height
  $g = [System.Drawing.Graphics]::FromImage($fond); $g.Clear([System.Drawing.Color]::FromArgb(40, 44, 52)); $g.DrawImage($img, 0, 0, $img.Width, $img.Height); $g.Dispose(); $img.Dispose()
  $png = Join-Path $Sortie ($c.Value + '.png'); $fond.Save($png); $fond.Dispose()
  $png
}
