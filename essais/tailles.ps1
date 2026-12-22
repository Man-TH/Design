# Change la taille d'une fenêtre de toutes les façons possibles (double-clic, bouton, Win+flèches, glisser
# contre le bord, plein écran) et vérifie que la barre et le dock restent visibles. Design doit tourner.
# Usage : powershell -ExecutionPolicy Bypass -File essais\tailles.ps1 [-Journal <journal de Design>]
# Prend la souris et le clavier une minute.
param([string]$Journal = (Join-Path $PSScriptRoot '..\sortie\donnees\journal.txt'))
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'fenetre_etrangere.ps1')
ExigerEcran
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class T {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, H, D, B; }
  [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy, data; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] struct IN { public int type; public MI mi; }
  [StructLayout(LayoutKind.Explicit, Size = 40)] struct INK { [FieldOffset(0)] public int type; [FieldOffset(8)] public ushort vk; [FieldOffset(12)] public uint flags; }
  [DllImport("user32.dll")] static extern uint SendInput(uint n, IN[] e, int t);
  [DllImport("user32.dll", EntryPoint = "SendInput")] static extern uint SendTouches(uint n, INK[] e, int t);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
  public static R Rect(IntPtr h) { R r; GetWindowRect(h, out r); return r; }
  [DllImport("user32.dll")] public static extern bool SystemParametersInfo(int a, int p, ref R r, int w);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out R r, int t);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool lier);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  static void Souris(uint f) { var e = new IN[1]; e[0].type = 0; e[0].mi.flags = f; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  static void Vers(int x, int y, int l, int h) { var e = new IN[1]; e[0].type = 0; e[0].mi.dx = x * 65535 / (l - 1); e[0].mi.dy = y * 65535 / (h - 1); e[0].mi.flags = 0x8001; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  public static void Clic(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(80); Souris(2); Souris(4); }
  public static void DoubleClic(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(80); Souris(2); Souris(4); System.Threading.Thread.Sleep(60); Souris(2); Souris(4); }
  public static void Glisser(int x0, int y0, int x1, int y1, int l, int h) {
    SetCursorPos(x0, y0); System.Threading.Thread.Sleep(80); Vers(x0, y0, l, h); Souris(2); System.Threading.Thread.Sleep(150);
    for (int i = 1; i <= 30; i++) { Vers(x0 + (x1 - x0) * i / 30, y0 + (y1 - y0) * i / 30, l, h); System.Threading.Thread.Sleep(20); }
    Vers(x1, y1, l, h); System.Threading.Thread.Sleep(500); Souris(4); System.Threading.Thread.Sleep(300);
  }
  public static void Combinaison(ushort a, ushort b) { var e = new INK[4]; for (int i = 0; i < 4; i++) e[i].type = 1; e[0].vk = a; e[1].vk = b; e[2].vk = b; e[2].flags = 2; e[3].vk = a; e[3].flags = 2; SendTouches(4, e, 40); System.Threading.Thread.Sleep(300); }
  public static void Touche(ushort vk) { var e = new INK[2]; e[0].type = 1; e[0].vk = vk; e[1].type = 1; e[1].vk = vk; e[1].flags = 2; SendTouches(2, e, 40); System.Threading.Thread.Sleep(150); }
  public static R Visible(IntPtr h) { R r; DwmGetWindowAttribute(h, 9, out r, 16); return r; }
  public static R Zone() { var r = new R(); SystemParametersInfo(0x30, 0, ref r, 0); return r; }
  public static IntPtr RacineSous(int x, int y) { return GetAncestor(WindowFromPoint(new System.Drawing.Point(x, y)), 2); }
  public static string Titre(IntPtr h) { var s = new StringBuilder(256); GetWindowText(h, s, 256); return s.ToString(); }
  public static void PremierPlan(IntPtr h) {
    int p; uint autre = GetWindowThreadProcessId(GetForegroundWindow(), out p), moi = GetCurrentThreadId();
    bool lie = autre != moi && AttachThreadInput(moi, autre, true);
    try { BringWindowToTop(h); SetForegroundWindow(h); } finally { if (lie) AttachThreadInput(moi, autre, false); }
  }
}
'@
[void][T]::SetProcessDPIAware()

$echecs = 0; $reussis = 0
function Verifier($c, [string]$quoi) { if ($c -is [array]) { throw "Verifier : condition à plusieurs valeurs : $quoi" }; $c = [bool]$c; if ($c) { $script:reussis++ } else { ExigerEcran; $script:echecs++; "ÉCHEC : $quoi" } }
function Pomper([int]$ms) { $fin = (Get-Date).AddMilliseconds($ms); do { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 } while ((Get-Date) -lt $fin) }
function Attendre([scriptblock]$c, [int]$ms = 2500) { $fin = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $fin) { if (& $c) { return $true }; Pomper 40 }; return [bool](& $c) }
function Texte($r) { "$($r.L),$($r.H),$($r.D),$($r.B)" }
function Proche($a, $b, [int]$tol = 2) { [math]::Abs($a.L - $b.L) -le $tol -and [math]::Abs($a.H - $b.H) -le $tol -and [math]::Abs($a.D - $b.D) -le $tol -and [math]::Abs($a.B - $b.B) -le $tol }
function FauxPleinEcran { if (-not (Test-Path $Journal)) { return 0 }; @(Get-Content $Journal -Encoding UTF8 | Select-String 'Plein .cran : oui').Count }

$ecran = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$curseur = [System.Windows.Forms.Cursor]::Position
[T]::SetCursorPos($ecran.Width / 2, $ecran.Height / 2) | Out-Null; Start-Sleep -Seconds 1   # dock au repos, rien survolé
$xb = [int]($ecran.Width / 4)   # la barre, hors de l'île qui occupe le milieu
$barre = [T]::RacineSous($xb, 12); $dockPoint = @([int]($ecran.Width / 2), ($ecran.Bottom - 30))
if ([T]::Titre($barre) -ne 'Design.Barre') { "Non jugé : la barre de Design n'est pas sous le haut de l'écran (« $([T]::Titre($barre)) »)"; exit 3 }
# La zone de travail s'arrête sous la barre et au-dessus du dock. Design tout juste lancé met quelques secondes à la
# réserver.
$rb = [T]::Visible($barre); $fond = [T]::FindWindow([NullString]::Value, 'Design.DockFond')
$fin = (Get-Date).AddSeconds(10)
do { $zone = [T]::Zone(); if ($zone.B -le [T]::Rect($fond).H) { break }; Start-Sleep -Milliseconds 200 } while ((Get-Date) -lt $fin)
Verifier ($zone.H -ge $rb.B -and $rb.B -gt 0) "zone de travail sous la barre (zone $(Texte $zone), barre $(Texte $rb))"
Verifier ($fond -ne [IntPtr]::Zero -and $zone.B -le [T]::Rect($fond).H) "zone de travail au-dessus du fond du dock (zone $(Texte $zone), fond $(Texte ([T]::Rect($fond))))"

$f = New-Object System.Windows.Forms.Form
$f.Text = 'Essai des tailles'; $f.StartPosition = 'Manual'; $f.Bounds = New-Object System.Drawing.Rectangle 420, 260, 900, 560
$f.FormBorderStyle = 'Sizable'; $f.BackColor = [System.Drawing.Color]::FromArgb(40, 44, 52)
$f.Show(); Pomper 400
$h = $f.Handle
$depart = [T]::Visible($h)

# Avant chaque geste, la fenêtre d'essai doit être au premier plan et sous le point visé.
function Preparer([int]$x, [int]$y) {
  [T]::PremierPlan($h); Pomper 200
  $sous = [T]::RacineSous($x, $y)
  # Affiché et non rendu : mêlé à la valeur de la fonction, le message la rendrait vraie.
  if ($sous -ne $h) { Write-Host "Non jugé : sous ($x,$y) se trouve « $([T]::Titre($sous)) » au lieu de la fenêtre d'essai"; $script:nonJuge = $true; return $false }
  return $true
}
function TitreDe { $v = [T]::Visible($h); @(([int](($v.L + $v.D) / 2) - 120), ($v.H + 14)) }
# La barre et le dock sont devant, sans faux plein écran au journal.
function Surfaces([string]$cas, [int]$avant) {
  Verifier ([T]::RacineSous($xb, 12) -eq $barre) "$cas : la barre du haut reste au-dessus"
  Verifier ([T]::Titre([T]::RacineSous($dockPoint[0], $dockPoint[1])) -like 'Design.Dock*') "$cas : le dock reste au-dessus (sous le point : « $([T]::Titre([T]::RacineSous($dockPoint[0], $dockPoint[1]))) »)"
  Verifier ((FauxPleinEcran) -eq $avant) "$cas : aucun plein écran jugé par Design"
}
function Agrandie([string]$cas) {
  $ok = Attendre { [T]::IsZoomed($h) -and (Proche ([T]::Visible($h)) $zone) }
  Verifier $ok "$cas : agrandie à la zone de travail $(Texte $zone) (vue $(Texte ([T]::Visible($h))), agrandie $([T]::IsZoomed($h)))"
}
function Restauree([string]$cas) {
  $ok = Attendre { -not [T]::IsZoomed($h) -and -not [T]::IsIconic($h) -and (Proche ([T]::Visible($h)) $depart) }
  Verifier $ok "$cas : rendue à sa place d'avant $(Texte $depart) (vue $(Texte ([T]::Visible($h))))"
}

$nonJuge = $false
try {
  $avant = FauxPleinEcran
  # 1. Double-clic sur la barre de titre.
  $p = TitreDe
  if (Preparer $p[0] $p[1]) { [T]::DoubleClic($p[0], $p[1]); Agrandie 'double-clic sur la barre de titre'; Surfaces 'agrandie par double-clic' $avant }
  $p = TitreDe
  if (Preparer $p[0] $p[1]) { [T]::DoubleClic($p[0], $p[1]); Restauree 'second double-clic' }

  # 2. Bouton « Agrandir », puis « Restaurer ».
  $v = [T]::Visible($h); $bx = $v.D - 69; $by = $v.H + 14
  if (Preparer $bx $by) { [T]::Clic($bx, $by); Agrandie 'bouton Agrandir'; Surfaces 'agrandie par le bouton' $avant }
  $v = [T]::Visible($h); $bx = $v.D - 69; $by = $v.H + 14
  if (Preparer $bx $by) { [T]::Clic($bx, $by); Restauree 'bouton Restaurer' }

  # 3. Win+↑ puis Win+↓.
  [T]::PremierPlan($h); Pomper 200
  [T]::Combinaison(0x5B, 0x26); Agrandie 'Win+↑'; Surfaces 'agrandie par Win+↑' $avant
  [T]::Combinaison(0x5B, 0x28); Restauree 'Win+↓'

  # 4. Ancrages : moitié gauche, moitié droite, quart haut droit. Échap ferme l'assistant de Windows.
  $milieu = [int](($zone.L + $zone.D) / 2); $mi = [int](($zone.H + $zone.B) / 2)
  [T]::PremierPlan($h); Pomper 200
  [T]::Combinaison(0x5B, 0x25); Pomper 300; [T]::Touche(0x1B)
  $g = New-Object T+R; $g.L = $zone.L; $g.H = $zone.H; $g.D = $milieu; $g.B = $zone.B
  Verifier (Attendre { Proche ([T]::Visible($h)) $g 3 }) "Win+← : moitié gauche de la zone de travail $(Texte $g) (vue $(Texte ([T]::Visible($h))))"
  Surfaces 'ancrée à gauche' $avant
  # Depuis une moitié, Win+↓ donne un quart : on remet la fenêtre en place avant l'ancrage suivant.
  [T]::ShowWindow($h, 9) | Out-Null; $f.Bounds = New-Object System.Drawing.Rectangle 420, 260, 900, 560; Pomper 400
  [T]::PremierPlan($h); Pomper 200; [T]::Combinaison(0x5B, 0x27); Pomper 300; [T]::Touche(0x1B)
  $d = New-Object T+R; $d.L = $milieu; $d.H = $zone.H; $d.D = $zone.D; $d.B = $zone.B
  Verifier (Attendre { Proche ([T]::Visible($h)) $d 3 }) "Win+→ : moitié droite $(Texte $d) (vue $(Texte ([T]::Visible($h))))"
  [T]::PremierPlan($h); Pomper 200; [T]::Combinaison(0x5B, 0x26); Pomper 300; [T]::Touche(0x1B)
  $q = New-Object T+R; $q.L = $milieu; $q.H = $zone.H; $q.D = $zone.D; $q.B = $mi
  Verifier (Attendre { Proche ([T]::Visible($h)) $q 3 }) "Win+→ puis Win+↑ : quart haut droit $(Texte $q) (vue $(Texte ([T]::Visible($h))))"
  Surfaces 'ancrée en quart' $avant
  [T]::ShowWindow($h, 9) | Out-Null; $f.Bounds = New-Object System.Drawing.Rectangle 420, 260, 900, 560; Pomper 400; $depart = [T]::Visible($h)

  # 5. Barre de titre glissée en haut de l'écran, puis vers le bas.
  $p = TitreDe
  if (Preparer $p[0] $p[1]) {
    [T]::Glisser($p[0], $p[1], $p[0], 0, $ecran.Width, $ecran.Height)
    Agrandie 'barre de titre glissée contre le haut'; Surfaces 'agrandie en glissant' $avant
    $p = TitreDe
    if (Preparer $p[0] $p[1]) {
      [T]::Glisser($p[0], $p[1], $p[0], 420, $ecran.Width, $ecran.Height)
      Verifier (Attendre { -not [T]::IsZoomed($h) }) "agrandie puis glissée vers le bas depuis ($($p[0]),$($p[1])) : plus agrandie (vue $(Texte ([T]::Visible($h))), agrandie $([T]::IsZoomed($h)))"
    }
    [T]::ShowWindow($h, 9) | Out-Null; $f.Bounds = New-Object System.Drawing.Rectangle 420, 260, 900, 560; Pomper 400; $depart = [T]::Visible($h)
  }

  # 6. Double-clic sur le bord haut : toute la hauteur, même largeur.
  $v = [T]::Visible($h); $x = [int](($v.L + $v.D) / 2); $y = $v.H + 1
  if (Preparer $x $y) {
    [T]::DoubleClic($x, $y)
    $ok = Attendre { $w = [T]::Visible($h); -not [T]::IsZoomed($h) -and [math]::Abs($w.H - $zone.H) -le 2 -and [math]::Abs($w.B - $zone.B) -le 2 -and [math]::Abs($w.L - $v.L) -le 2 }
    Verifier $ok "double-clic sur le bord haut : hauteur de la zone de travail $($zone.H)-$($zone.B) (vue $(Texte ([T]::Visible($h))))"
    Surfaces 'toute la hauteur' $avant
    [T]::ShowWindow($h, 9) | Out-Null; $f.Bounds = New-Object System.Drawing.Rectangle 420, 260, 900, 560; Pomper 400
  }

  # 7. Réduire.
  [T]::PremierPlan($h); Pomper 200; [T]::Combinaison(0x5B, 0x26); Pomper 300; [T]::Combinaison(0x5B, 0x28); Pomper 300; [T]::Combinaison(0x5B, 0x28)
  Verifier (Attendre { [T]::IsIconic($h) }) 'Win+↓ deux fois : réduite'
  Surfaces 'réduite' $avant
  [T]::ShowWindow($h, 9) | Out-Null; Pomper 400

  # 8. Vrai plein écran : la barre et le dock s'effacent, puis reviennent.
  [T]::PremierPlan($h); Pomper 200
  $f.FormBorderStyle = 'None'; $f.WindowState = 'Normal'; $f.Bounds = $ecran; Pomper 300; [T]::PremierPlan($h)
  Verifier (Attendre { (FauxPleinEcran) -gt $avant -and [T]::RacineSous($xb, 12) -eq $h } 3000) 'plein écran : jugé par Design, la barre s''efface'
  $f.FormBorderStyle = 'Sizable'; $f.Bounds = New-Object System.Drawing.Rectangle 420, 260, 900, 560; Pomper 300
  Verifier (Attendre { [T]::RacineSous($xb, 12) -eq $barre } 3000) 'plein écran quitté : la barre revient'
} finally {
  $f.Close(); $f.Dispose(); [T]::SetCursorPos($curseur.X, $curseur.Y) | Out-Null
}
"$reussis assertion(s) réussie(s), $echecs échec(s)" + $(if ($nonJuge) { ' ; des cas non jugés' } else { '' })
if ($echecs -gt 0) { exit 1 } elseif ($nonJuge) { exit 3 } else { exit 0 }
