# Glisse les cartes de widgets à la vraie souris : annulation par Échap ou clic droit, dépôt libre, dépôt sur
# une autre carte, aucun chevauchement. Design doit tourner.
# Usage : powershell -ExecutionPolicy Bypass -File essais\cartes.ps1
# Rend à la fin les réglages, le bureau et le curseur. Code : 0 réussi, 1 échec, 3 non jugé (cartes absentes
# ou cachées).
param()
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'fenetre_etrangere.ps1')
ExigerEcran
$racine = Split-Path -Parent $PSScriptRoot
$reglages = Join-Path $racine 'sortie\donnees\reglages.txt'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class K {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy, data; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] struct IN { public int type; public MI mi; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] static extern uint SendInput(uint n, IN[] e, int t);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);
  static void Bouton(uint f) { var e = new IN[1]; e[0].type = 0; e[0].mi.flags = f; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  public static string TitreSous(int x, int y) { var p = new POINT { X = x, Y = y }; var s = new StringBuilder(256); GetWindowText(GetAncestor(WindowFromPoint(p), 2), s, 256); return s.ToString(); }
  public static void WinD() { keybd_event(0x5B, 0, 0, IntPtr.Zero); keybd_event(0x44, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(30); keybd_event(0x44, 0, 2, IntPtr.Zero); keybd_event(0x5B, 0, 2, IntPtr.Zero); }
  // Appui, pas de 6 px toutes les 12 ms, puis, avant le lâcher : rien, Échap ou un clic droit.
  public static void Glisser(int x, int y, int dx, int dy, string fin) {
    SetCursorPos(x, y); System.Threading.Thread.Sleep(150); Bouton(2); System.Threading.Thread.Sleep(80);
    int n = Math.Max(1, (int)(Math.Sqrt(dx * dx + dy * dy) / 6));
    for (int k = 1; k <= n; k++) { SetCursorPos(x + dx * k / n, y + dy * k / n); System.Threading.Thread.Sleep(12); }
    System.Threading.Thread.Sleep(150);
    if (fin == "echap") { keybd_event(0x1B, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(40); keybd_event(0x1B, 0, 2, IntPtr.Zero); System.Threading.Thread.Sleep(200); }
    if (fin == "droit") { Bouton(8); System.Threading.Thread.Sleep(40); Bouton(16); System.Threading.Thread.Sleep(200); }
    Bouton(4);
  }
}
'@
[void][K]::SetProcessDPIAware()
$echecs = 0; $reussis = 0
function Verifier($c, [string]$quoi) { if ($c -is [array]) { throw "Verifier : condition à plusieurs valeurs : $quoi" }; $c = [bool]$c; if ($c) { $script:reussis++ } else { ExigerEcran; $script:echecs++; "ÉCHEC : $quoi" } }
# Design écrit ce fichier pendant qu'on le lit : une lecture refusée se retente.
function LignesDe([string]$f) { for ($i = 0; ; $i++) { try { return @(Get-Content $f -Encoding UTF8 -ErrorAction Stop) } catch { if ($i -ge 40) { throw }; Start-Sleep -Milliseconds 25 } } }
function Reglage([string]$cle) { $l = @(LignesDe $reglages | Where-Object { $_.StartsWith("$cle=") }); if ($l.Count) { $l[0].Substring($cle.Length + 1) } else { '' } }
function Rect([string]$cle) { $h = [K]::FindWindow([NullString]::Value, "Design.Widget.$cle"); $r = New-Object K+RECT; [void][K]::GetWindowRect($h, [ref]$r); $r }
function Txt($r) { "$($r.L),$($r.T)-$($r.R),$($r.B)" }
function Chevauchements {
  $rs = @($cles | ForEach-Object { Rect $_ }); $n = 0
  for ($i = 0; $i -lt $rs.Count; $i++) { for ($j = $i + 1; $j -lt $rs.Count; $j++) { $a = $rs[$i]; $b = $rs[$j]
    if ($a.L -lt $b.R -and $b.L -lt $a.R -and $a.T -lt $b.B -and $b.T -lt $a.B) { $n++ } } }
  $n
}
# Glisse une carte, si c'est bien une carte qui est sous la souris.
function Glisser($x, $y, $dx, $dy, $fin) {
  $t = [K]::TitreSous($x, $y)
  if ($t -notlike 'Design.Widget.*') { throw "pas de carte sous la souris en $x,$y (« $t »)" }
  [K]::Glisser($x, $y, $dx, $dy, $fin); Start-Sleep -Milliseconds 600
}

if (-not (Test-Path $reglages)) { 'Non jugé : réglages de Design absents'; exit 3 }
$cles = @((Reglage 'widgets.liste') -split ',' | Where-Object { $_ })
if ((Reglage 'widgets.affiches') -eq '0' -or $cles.Count -lt 2) { "Non jugé : moins de deux cartes affichées ($($cles -join ','))"; exit 3 }
. (Join-Path $PSScriptRoot 'reglages_gardes.ps1'); GarderReglages (Join-Path $racine 'sortie\donnees')
$origine = [IO.File]::ReadAllBytes($reglages)
$curseur = [System.Windows.Forms.Cursor]::Position
$ecran = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
[K]::WinD(); Start-Sleep -Milliseconds 1200
try {
  foreach ($c in $cles) {
    $h = [K]::FindWindow([NullString]::Value, "Design.Widget.$c"); $r = Rect $c
    if ($h -eq [IntPtr]::Zero -or -not [K]::IsWindowVisible($h) -or $r.R -le $r.L) { throw "carte $c introuvable ou cachée : instrument hors d'usage" }
  }
  $a = $cles[0]; $b = $cles[$cles.Count - 1]
  "avant : " + (($cles | ForEach-Object { "$_ " + (Txt (Rect $_)) }) -join ' | ')
  Verifier ((Chevauchements) -eq 0) 'disposition de départ sans chevauchement'
  $r0 = Rect $a; $cx = [int](($r0.L + $r0.R) / 2); $cy = $r0.T + 20
  # Vers le centre de l'écran, quelle que soit sa taille.
  $dx = [int]($ecran.Width / 2 - $cx); $dy = [int]($ecran.Height / 2 - $cy)

  Glisser $cx $cy $dx $dy 'echap'
  $r = Rect $a; Verifier ($r.L -eq $r0.L -and $r.T -eq $r0.T) "Échap en plein geste : la carte revient ($(Txt $r))"

  Glisser $cx $cy $dx $dy 'droit'
  $r = Rect $a; $menu = [K]::IsWindowVisible([K]::FindWindow([NullString]::Value, 'Design.Menu'))
  Verifier ($r.L -eq $r0.L -and $r.T -eq $r0.T -and -not $menu) "clic droit en plein geste : la carte revient, aucun menu ($(Txt $r), menu $menu)"

  Glisser $cx $cy $dx $dy 'rien'
  $r = Rect $a; $ex = [math]::Abs($r.L - ($r0.L + $dx)); $ey = [math]::Abs($r.T - ($r0.T + $dy))
  Verifier ($ex -le 12 -and $ey -le 12) "glisser libre : posée au point de chute, à l'aimant près ($(Txt $r), écart $ex,$ey)"
  Verifier ((Chevauchements) -eq 0) 'glisser libre : aucun chevauchement'

  $p0 = Rect $b; $r1 = Rect $a
  Glisser ([int](($r1.L + $r1.R) / 2)) ($r1.T + 20) (($p0.L + 30) - $r1.L) (($p0.T + 30) - $r1.T) 'rien'
  $r = Rect $a; $p = Rect $b
  Verifier ((Chevauchements) -eq 0 -and $p.L -eq $p0.L -and $p.T -eq $p0.T) "lâchée sur « $b » : posée à côté ($(Txt $r)), « $b » immobile ($(Txt $p))"
  "après : " + (($cles | ForEach-Object { "$_ " + (Txt (Rect $_)) }) -join ' | ')
} finally {
  [K]::WinD()
  if (-not [Linq.Enumerable]::SequenceEqual([byte[]][IO.File]::ReadAllBytes($reglages), [byte[]]$origine)) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $racine 'outils\relancer.ps1') -SansRelance | Out-Null
    [IO.File]::WriteAllBytes($reglages, $origine)
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $racine 'outils\relancer.ps1') | Out-Null
    'réglages d''origine remis, Design relancé'
  }
  [void][K]::SetCursorPos($curseur.X, $curseur.Y)
  OublierReglages (Join-Path $racine 'sortie\donnees')
}
"$reussis assertion(s) réussie(s), $echecs échec(s)"
if ($echecs -gt 0) { exit 1 } else { exit 0 }
