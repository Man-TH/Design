# Essaie la galerie des widgets à la vraie souris : ajouter, retirer, glisser sur le bureau, lâcher dans la
# galerie, fermer par Échap. Design doit tourner.
# Usage : powershell -ExecutionPolicy Bypass -File essais\galerie.ps1
# Rend à la fin les réglages et le curseur. Code : 0 réussi, 1 échec, 3 non jugé (Design absent ou galerie
# introuvable).
param()
$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
$reglages = Join-Path $racine 'sortie\donnees\reglages.txt'; $journal = Join-Path $racine 'sortie\donnees\journal.txt'
. (Join-Path $PSScriptRoot 'lignes_journal.ps1')
. (Join-Path $PSScriptRoot 'fenetre_etrangere.ps1')
ExigerEcran
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class G {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy, data; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] struct IN { public int type; public MI mi; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  delegate bool P(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(P p, IntPtr l);
  [DllImport("user32.dll")] static extern uint SendInput(uint n, IN[] e, int t);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);
  static void Bouton(uint f) { var e = new IN[1]; e[0].type = 0; e[0].mi.flags = f; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  static string Titre(IntPtr h) { var s = new StringBuilder(256); GetWindowText(h, s, 256); return s.ToString(); }
  public static string TitreSous(int x, int y) { var p = new POINT { X = x, Y = y }; return Titre(GetAncestor(WindowFromPoint(p), 2)); }
  // Cartes de widgets visibles : clé et place (« cle L,T ») ; le verre posé sous chaque carte (« .Verre ») n'en est pas une.
  public static List<string> Cartes() {
    var l = new List<string>();
    EnumWindows(delegate(IntPtr h, IntPtr x) {
      string t = Titre(h);
      if (t.StartsWith("Design.Widget.") && t.Length > 14 && t.IndexOf('.', 14) < 0 && IsWindowVisible(h)) { RECT r; GetWindowRect(h, out r); l.Add(t.Substring(14) + " " + r.L + "," + r.T); }
      return true; }, IntPtr.Zero);
    l.Sort(); return l;
  }
  // Trajet en pas de 6 px toutes les 12 ms, comme une main.
  public static void Aller(int x0, int y0, int x1, int y1) {
    int n = Math.Max(1, (int)(Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) / 6));
    for (int k = 1; k <= n; k++) { SetCursorPos(x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n); System.Threading.Thread.Sleep(12); }
  }
  public static void Clic() { Bouton(2); System.Threading.Thread.Sleep(60); Bouton(4); }
  public static void Glisser(int x0, int y0, int x1, int y1) {
    SetCursorPos(x0, y0); System.Threading.Thread.Sleep(150); Bouton(2); System.Threading.Thread.Sleep(80);
    Aller(x0, y0, x1, y1); System.Threading.Thread.Sleep(200); Bouton(4);
  }
  public static void Touche(byte vk) { keybd_event(vk, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(40); keybd_event(vk, 0, 2, IntPtr.Zero); }
}
'@
[void][G]::SetProcessDPIAware()
$echecs = 0; $reussis = 0
function Verifier($c, [string]$quoi) { if ($c -is [array]) { throw "Verifier : condition à plusieurs valeurs : $quoi" }; $c = [bool]$c; if ($c) { $script:reussis++ } else { ExigerEcran; $script:echecs++; "ÉCHEC : $quoi" } }
function Attendre([scriptblock]$c, [int]$ms = 3000) { $fin = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $fin) { if (& $c) { return $true }; Start-Sleep -Milliseconds 100 }; return [bool](& $c) }
function Cles { @([G]::Cartes() | ForEach-Object { ($_ -split ' ')[0] }) }
function Place([string]$cle) { $l = @([G]::Cartes() | Where-Object { ($_ -split ' ')[0] -eq $cle }); if ($l.Count) { @(($l[0] -split ' ')[1].Split(',') | ForEach-Object { [int]$_ }) } else { $null } }
function Galerie { [G]::FindWindow([NullString]::Value, 'Design.GalerieWidgets') }
function Ouverte { $h = Galerie; $h -ne [IntPtr]::Zero -and [G]::IsWindowVisible($h) }
function RectGalerie { $r = New-Object G+RECT; [void][G]::GetWindowRect((Galerie), [ref]$r); $r }
# Design écrit ce fichier pendant qu'on le lit : une lecture refusée se retente.
function LignesDe([string]$f) { for ($i = 0; ; $i++) { try { return @(Get-Content $f -Encoding UTF8 -ErrorAction Stop) } catch { if ($i -ge 40) { throw }; Start-Sleep -Milliseconds 25 } } }
function Lignes { @(LignesDe $journal) }
# Différence entre deux listes de clés : « +cle » et « -cle ».
function Ecart($avant, $apres) { @(@($apres | Where-Object { $avant -notcontains $_ } | ForEach-Object { "+$_" }) + @($avant | Where-Object { $apres -notcontains $_ } | ForEach-Object { "-$_" })) }

if (-not (Get-Process Design -ErrorAction SilentlyContinue)) { 'Non jugé : Design ne tourne pas'; exit 3 }
. (Join-Path $PSScriptRoot 'reglages_gardes.ps1'); GarderReglages (Join-Path $racine 'sortie\donnees')
$origine = [IO.File]::ReadAllBytes($reglages)
$curseur = [System.Windows.Forms.Cursor]::Position
$ecran = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
try {
  # Design a pu être relancé juste avant : on attend que toutes les cartes soient là et ne bougent plus.
  $voulues = @(@(LignesDe $reglages | Where-Object { $_.StartsWith('widgets.liste=') }) | ForEach-Object { $_.Substring(14) -split ',' } | Where-Object { $_ })
  $affiches = -not (@(LignesDe $reglages) -contains 'widgets.affiches=0')
  if (-not (Attendre { $a = [G]::Cartes(); Start-Sleep -Milliseconds 300; $b = [G]::Cartes(); ($a -join '|') -eq ($b -join '|') -and (-not $affiches -or @(Cles).Count -eq $voulues.Count) } 15000)) { "Non jugé : cartes du bureau pas encore posées ($((Cles) -join ',') pour $($voulues -join ','))"; exit 3 }
  $depart = Cles
  # Menu système, sous-menu « Design » (dernière ligne), troisième commande.
  $n = (Lignes).Count
  if ([G]::TitreSous(25, 15) -ne 'Design.Barre') { "Non jugé : la barre n'est pas sous la souris en 25,15 (« $([G]::TitreSous(25, 15)) »)"; exit 3 }
  [G]::SetCursorPos(25, 15) | Out-Null; Start-Sleep -Milliseconds 150; [G]::Clic()
  if (-not (Attendre { $m = [G]::FindWindow([NullString]::Value, 'Design.Menu'); $m -ne [IntPtr]::Zero -and [G]::IsWindowVisible($m) } 2000)) { Verifier $false 'clic sur le coin de la barre : le menu système s''ouvre' }
  else {
    $m = [G]::FindWindow([NullString]::Value, 'Design.Menu')
    [G]::SetCursorPos(960, 600) | Out-Null; Start-Sleep -Milliseconds 150
    foreach ($vk in 0x26, 0x27, 0x28, 0x28, 0x0D) { [G]::PostMessage($m, 0x100, [IntPtr]$vk, [IntPtr]::Zero) | Out-Null; Start-Sleep -Milliseconds 60 }
  }
  Verifier (Attendre { Ouverte } 3000) 'menu système, Design > « Modifier les widgets… » : la galerie s''ouvre'
  if (-not (Ouverte)) { "Non jugé : galerie introuvable"; exit 3 }
  Verifier (@(LignesDepuis $journal $n | Select-String 'Galerie des widgets ouverte').Count -ge 1) 'galerie ouverte : notée au journal'
  Verifier (@(Ecart $depart (Cles)).Count -eq 0) 'galerie ouverte : aucune carte du bureau ajoutée ni retirée'
  $g = RectGalerie
  # Avant chaque geste, on vérifie que la galerie est sous la souris. La fenêtre d'une autre application rend
  # l'essai « non jugé ».
  function SurGalerie([int]$x, [int]$y, [string]$geste) {
    $t = [G]::TitreSous($x, $y)
    if ($t -eq 'Design.GalerieWidgets') { return $true }
    $gene = FenetreEtrangere $x $y (Galerie)
    if ($gene) {
      Write-Host "Non jugé : $geste : $gene couvre la galerie, hors de l'essai ; la fermer, puis rejouer."
      Write-Host "$reussis assertion(s) réussie(s), $echecs échec(s)"
      if ($script:echecs -gt 0) { exit 1 } else { exit 3 }
    }
    $script:echecs++; Write-Host "ÉCHEC : $geste : la galerie est sous la souris (« $t », galerie ouverte : $(Ouverte))"; $false
  }
  # Premier aperçu : après l'en-tête (78 px) et la rubrique (34 px), à 24 px du bord. Son bouton est à 6 px du
  # coin.
  $tx = $g.L + 24 + 40; $ty = $g.T + 78 + 34 + 40
  $bx = $g.L + 24 + 6 + 12; $by = $g.T + 78 + 34 + 6 + 12
  if ([G]::TitreSous($tx, $ty) -ne 'Design.GalerieWidgets') { "Non jugé : le premier aperçu n'est pas sous la souris (« $([G]::TitreSous($tx, $ty)) »)"; exit 3 }

  # Le bouton ajoute ou retire le widget ; un second clic revient au départ.
  [G]::Aller(960, 600, $tx, $ty); Start-Sleep -Milliseconds 300
  [G]::Aller($tx, $ty, $bx, $by); Start-Sleep -Milliseconds 300
  if (SurGalerie $bx $by 'bouton du premier aperçu') { [G]::Clic() }
  $e1 = @(); Attendre { $script:e1 = @(Ecart $depart (Cles)); $script:e1.Count -gt 0 } 3000 | Out-Null
  Verifier ($e1.Count -eq 1) "bouton du premier aperçu : une seule carte ajoutée ou retirée ($($e1 -join ' '))"
  $cle = if ($e1.Count -eq 1) { $e1[0].Substring(1) } else { '' }
  $etaitLa = $e1.Count -eq 1 -and $e1[0].StartsWith('-')
  Verifier (Ouverte) 'bouton cliqué : la galerie reste ouverte'
  [G]::Aller($bx, $by, $tx, $ty); Start-Sleep -Milliseconds 200; [G]::Aller($tx, $ty, $bx, $by); Start-Sleep -Milliseconds 300
  if (SurGalerie $bx $by 'bouton recliqué') { [G]::Clic() }
  Verifier (Attendre { @(Ecart $depart (Cles)).Count -eq 0 } 3000) "bouton recliqué : le bureau revient à son état de départ ($((Ecart $depart (Cles)) -join ' '))"

  if ($cle) {
    # Le widget doit être absent du bureau pour être glissé.
    if ($etaitLa) { [G]::Aller($bx, $by, $tx, $ty); Start-Sleep -Milliseconds 200; [G]::Aller($tx, $ty, $bx, $by); Start-Sleep -Milliseconds 300; if (SurGalerie $bx $by 'bouton pour retirer le widget avant le glisser') { [G]::Clic() }; Attendre { -not ((Cles) -contains $cle) } 3000 | Out-Null }
    $sansLui = Cles
    # Lâché dans la galerie : rien n'est posé.
    [G]::SetCursorPos($tx, $ty) | Out-Null; Start-Sleep -Milliseconds 150
    if (SurGalerie $tx $ty 'aperçu saisi pour un lâcher dans la galerie') { [G]::Glisser($tx, $ty, $tx + 120, $ty + 60) }; Start-Sleep -Milliseconds 600
    Verifier (@(Ecart $sansLui (Cles)).Count -eq 0 -and (Ouverte)) "aperçu lâché dans la galerie : rien n'est posé, la galerie reste ouverte ($((Ecart $sansLui (Cles)) -join ' '))"
    # Lâché sur le bureau : la carte se pose là, à l'aimant près.
    $zx = $g.L + 60; $zy = [math]::Max(120, $g.T - 260)
    [G]::SetCursorPos($tx, $ty) | Out-Null; Start-Sleep -Milliseconds 150
    if (SurGalerie $tx $ty 'aperçu saisi pour un lâcher sur le bureau') { [G]::Glisser($tx, $ty, $zx, $zy) }; Start-Sleep -Milliseconds 800
    $p = Place $cle
    Verifier ($null -ne $p) "aperçu « $cle » glissé sur le bureau : sa carte paraît ($((Ecart $sansLui (Cles)) -join ' '))"
    if ($p) {
      $vx = $zx - 40; $vy = $zy - 40
      $ex = [math]::Abs($p[0] - $vx); $ey = [math]::Abs($p[1] - $vy)
      Verifier ($ex -le 40 -and $ey -le 40) "carte « $cle » posée au point de chute ($($p[0]),$($p[1]) pour $vx,$vy ; écart $ex,$ey)"
    }
    Verifier (@(Ecart $sansLui (Cles)).Count -eq 1) "glisser sur le bureau : une seule carte ajoutée ($((Ecart $sansLui (Cles)) -join ' '))"
  }

  # Échap ferme la galerie et l'inscrit au journal.
  $n = (Lignes).Count
  [G]::SetCursorPos($tx, $ty) | Out-Null; Start-Sleep -Milliseconds 150
  [G]::Touche(0x1B)
  Verifier (Attendre { -not (Ouverte) } 2000) 'Échap : la galerie se ferme'
  Verifier (Attendre { @(LignesDepuis $journal $n | Select-String 'Galerie des widgets fermée').Count -ge 1 } 2000) 'galerie fermée : notée au journal'
} finally {
  if (Ouverte) { [G]::Touche(0x1B); Start-Sleep -Milliseconds 400 }
  if (-not [Linq.Enumerable]::SequenceEqual([byte[]][IO.File]::ReadAllBytes($reglages), [byte[]]$origine)) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $racine 'outils\relancer.ps1') -SansRelance | Out-Null
    [IO.File]::WriteAllBytes($reglages, $origine)
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $racine 'outils\relancer.ps1') | Out-Null
    'réglages d''origine remis, Design relancé'
  }
  [void][G]::SetCursorPos($curseur.X, $curseur.Y)
  OublierReglages (Join-Path $racine 'sortie\donnees')
}
"$reussis assertion(s) réussie(s), $echecs échec(s)"
if ($echecs -gt 0) { exit 1 } else { exit 0 }
