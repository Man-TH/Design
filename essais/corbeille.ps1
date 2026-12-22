# Glisse un fichier, un dossier puis une épingle sur la Corbeille du dock, à la vraie souris. Le résultat se
# lit dans la corbeille de Windows et dans dock.txt. Design doit tourner.
# Usage : powershell -ExecutionPolicy Bypass -File essais\corbeille.ps1 [-Epingle <id d'une épingle sans
# fenêtre>]
# Rend à la fin la corbeille, les épingles et le curseur, et ferme ce qu'il a ouvert.
param([string]$Epingle = '')
$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
$sortie = Join-Path $racine 'sortie'; $journal = Join-Path $sortie 'donnees\journal.txt'; $epingles = Join-Path $sortie 'donnees\dock.txt'
. (Join-Path $PSScriptRoot 'lignes_journal.ps1')
. (Join-Path $PSScriptRoot 'fenetre_etrangere.ps1')
ExigerEcran
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class C {
  [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy, data; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] struct IN { public int type; public MI mi; }
  [DllImport("user32.dll")] static extern uint SendInput(uint n, IN[] e, int t);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool lier);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  static void Souris(uint f) { var e = new IN[1]; e[0].type = 0; e[0].mi.flags = f; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  static void Vers(int x, int y, int l, int h) { var e = new IN[1]; e[0].type = 0; e[0].mi.dx = x * 65535 / (l - 1); e[0].mi.dy = y * 65535 / (h - 1); e[0].mi.flags = 0x8001; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  // Glisser d'une main : appui, quelques pixels pour franchir le seuil, trajet en petits pas, arrêt au but, lâcher.
  public static void Glisser(int x0, int y0, int x1, int y1, int l, int h) { Prendre(x0, y0, x1, y1, l, h); Lacher(); }
  public static void Prendre(int x0, int y0, int x1, int y1, int l, int h) {
    SetCursorPos(x0, y0); System.Threading.Thread.Sleep(100); Vers(x0, y0, l, h); Souris(2); System.Threading.Thread.Sleep(200);
    for (int i = 1; i <= 6; i++) { Vers(x0 + i * 2, y0 + i, l, h); System.Threading.Thread.Sleep(30); }
    Aller(x0, y0, x1, y1, l, h);
    Vers(x1 + 2, y1, l, h); System.Threading.Thread.Sleep(300); Vers(x1, y1, l, h); System.Threading.Thread.Sleep(600);
  }
  public static void Aller(int x0, int y0, int x1, int y1, int l, int h) { for (int i = 1; i <= 40; i++) { Vers(x0 + (x1 - x0) * i / 40, y0 + (y1 - y0) * i / 40, l, h); System.Threading.Thread.Sleep(25); } }
  public static void Lacher() { Souris(4); System.Threading.Thread.Sleep(500); }
  [StructLayout(LayoutKind.Sequential)] struct R { public int L, T, Ri, B; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
  // Rectangle dessiné : pendant un mouvement, une fenêtre de Design est plus grande que ce qu'elle montre.
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
  static readonly int cadre = RegisterWindowMessage("Design.Diagnostic.Cadre");
  static bool Dessine(IntPtr h, out R r) {
    var c = new System.Text.StringBuilder(64); GetClassName(h, c, 64); IntPtr p, t;
    if (c.ToString() != "Design.Surface" || SendMessageTimeout(h, cadre, IntPtr.Zero, IntPtr.Zero, 2, 1000, out p) == IntPtr.Zero
        || SendMessageTimeout(h, cadre, new IntPtr(1), IntPtr.Zero, 2, 1000, out t) == IntPtr.Zero || (long)t == 0) return GetWindowRect(h, out r);
    int o = (int)(long)p, d = (int)(long)t; r = new R(); r.L = (short)(o & 0xFFFF); r.T = (short)(o >> 16); r.Ri = r.L + (d & 0xFFFF); r.B = r.T + (d >> 16); return true;
  }
  // Largeur du fond du dock à l'écran, 0 s'il manque.
  public static int LargeurFond() { IntPtr f = FindWindow(null, "Design.DockFond"); R r; return f != IntPtr.Zero && Dessine(f, out r) ? r.Ri - r.L : 0; }
  public static IntPtr RacineSous(int x, int y) { return GetAncestor(WindowFromPoint(new System.Drawing.Point(x, y)), 2); }
  public static string Titre(IntPtr h) { var s = new StringBuilder(256); GetWindowText(h, s, 256); return s.ToString(); }
  public static void PremierPlan(IntPtr h) {
    int p; uint autre = GetWindowThreadProcessId(GetForegroundWindow(), out p), moi = GetCurrentThreadId();
    bool lie = autre != moi && AttachThreadInput(moi, autre, true);
    try { BringWindowToTop(h); SetForegroundWindow(h); } finally { if (lie) AttachThreadInput(moi, autre, false); }
  }
}
'@
[void][C]::SetProcessDPIAware()
$echecs = 0; $reussis = 0; $nonJuge = $false
function Verifier($c, [string]$quoi) { if ($c -is [array]) { throw "Verifier : condition à plusieurs valeurs : $quoi" }; $c = [bool]$c; if ($c) { $script:reussis++ } else { ExigerEcran; $script:echecs++; "ÉCHEC : $quoi" } }
function Attendre([scriptblock]$c, [int]$ms = 4000) { $fin = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $fin) { if (& $c) { return $true }; Start-Sleep -Milliseconds 100 }; return [bool](& $c) }
# Design écrit ce fichier pendant qu'on le lit : une lecture refusée se retente.
function LignesDe([string]$f) { for ($i = 0; ; $i++) { try { return @(Get-Content $f -Encoding UTF8 -ErrorAction Stop) } catch { if ($i -ge 40) { throw }; Start-Sleep -Milliseconds 25 } } }
function Lignes { @(LignesDe $journal) }
# Place au repos d'un élément, d'après la dernière disposition notée au journal.
function CaseDe([string]$id) {
  $l = (Lignes | Select-String 'Dock : disposition' | Select-Object -Last 1).Line
  foreach ($p in ($l -split ' \| ')) { if ($p -match '^(.+?) (\d+)-(\d+)( \d+)?$' -and $Matches[1] -eq $id) { return [int](([int]$Matches[2] + [int]$Matches[3]) / 2) } }
  return -1
}
# Lâche un document sur la Corbeille. Si une application s'ouvre ou se ferme pendant le geste, le dock se
# recentre et la cible n'est plus au bon endroit : le document revient à sa place et on recommence une fois.
# Rend faux si la fenêtre d'une autre application couvre la Corbeille : le cas n'est alors pas jugé.
function DeposerSurCorbeille([int]$x0, [int]$y0) {
  for ($k = 1; $k -le 2; $k++) {
    [C]::SetCursorPos($ecran.Width / 2, $ecran.Height / 2) | Out-Null; Start-Sleep -Seconds 1   # dock au repos
    $x1 = CaseDe 'corbeille'; $w0 = [C]::LargeurFond()
    [C]::Prendre($x0, $y0, $x1, $yd, $ecran.Width, $ecran.Height)
    $fin = (Get-Date).AddMilliseconds(1500)
    do { $a = [C]::LargeurFond(); Start-Sleep -Milliseconds 150; $b = [C]::LargeurFond() } while ($a -ne $b -and (Get-Date) -lt $fin)
    $gene = FenetreEtrangere $x1 $yd $dock @(Get-Process explorer -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
    if ($gene) {
      [C]::Aller($x1, $yd, $x0, $y0, $ecran.Width, $ecran.Height); [C]::Lacher()
      Write-Host "Non jugé : lâcher sur la Corbeille du dock : $gene la couvre, hors de l'essai ; la fermer, puis rejouer."
      $script:nonJuge = $true; return $false
    }
    if ($b -eq $w0) { [C]::Lacher(); return $true }
    [C]::Aller($x1, $yd, $x0, $y0, $ecran.Width, $ecran.Height); [C]::Lacher()
    Write-Host "Geste refait : le dock a changé pendant le glisser (fond de $w0 px au repos, $b px tenu)"
  }
  $script:echecs++; Write-Host "ÉCHEC : lâcher sur la Corbeille du dock : le dock a changé pendant deux gestes de suite"
  $true
}
# Éléments de la corbeille qui portaient ce nom ($I décrit l'original, $R est son contenu).
function DansCorbeille([string]$nom) {
  $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
  $d = Join-Path ([IO.Path]::GetPathRoot($sortie)) ('$Recycle.Bin\' + $sid)
  @(Get-ChildItem -LiteralPath $d -Force -Filter '$I*' | Where-Object { (LireDescription $_.FullName).Contains($nom) })
}
# L'Explorateur verrouille un $I pendant qu'il l'écrit : on réessaie pendant 2 s, puis l'essai échoue en le
# nommant.
function LireDescription([string]$chemin) {
  for ($k = 0; $k -lt 20; $k++) {
    try {
      $f = New-Object IO.FileStream($chemin, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]'ReadWrite, Delete')
      try { $o = New-Object byte[] $f.Length; [void]$f.Read($o, 0, $o.Length); return [Text.Encoding]::Unicode.GetString($o) } finally { $f.Dispose() }
    } catch { $erreur = $_.Exception.Message; Start-Sleep -Milliseconds 100 }
  }
  # Affiché ici, car la fonction rend le texte.
  $script:echecs++; Write-Host "ÉCHEC : description de la corbeille illisible après 2 s : $chemin ($erreur)"
  ''
}

$ecran = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$curseur = [System.Windows.Forms.Cursor]::Position
[C]::SetCursorPos($ecran.Width / 2, $ecran.Height / 2) | Out-Null; Start-Sleep -Seconds 1   # dock au repos
$xc = CaseDe 'corbeille'; $yd = $ecran.Bottom - 38
if ($xc -lt 0 -or [C]::Titre([C]::RacineSous($xc, $yd)) -ne 'Design.Dock') { "Non jugé : Corbeille du dock introuvable (x = $xc, sous le point : « $([C]::Titre([C]::RacineSous($xc, $yd))) »)"; exit 3 }
$dock = [C]::RacineSous($xc, $yd)
. (Join-Path $PSScriptRoot 'reglages_gardes.ps1'); GarderReglages (Join-Path $racine 'sortie\donnees')
$origine = [IO.File]::ReadAllBytes($epingles)
$jeton = [guid]::NewGuid().ToString('N').Substring(0, 6)
$dossier = Join-Path $sortie "essai_corbeille_$jeton"
$fichier = "Document d'essai $jeton.txt"; $sousDossier = "Dossier d'essai $jeton"
New-Item -ItemType Directory -Path (Join-Path $dossier $sousDossier) | Out-Null
Set-Content -LiteralPath (Join-Path $dossier $fichier) -Value 'essai' -Encoding ASCII
Set-Content -LiteralPath (Join-Path (Join-Path $dossier $sousDossier) 'note.txt') -Value 'essai' -Encoding ASCII
$shell = New-Object -ComObject Shell.Application
$fenetre = $null
try {
  Start-Process explorer.exe -ArgumentList "`"$dossier`""
  Verifier (Attendre { $script:fenetre = @($shell.Windows() | Where-Object { try { $_.Document.Folder.Self.Path -eq $dossier } catch { $false } }) | Select-Object -First 1; $null -ne $script:fenetre } 8000) "l'Explorateur s'ouvre sur le dossier d'essai"
  $h = [IntPtr]$fenetre.HWND
  [C]::SetWindowPos($h, [IntPtr]::Zero, 200, 160, 760, 460, 0x40) | Out-Null; [C]::PremierPlan($h); Start-Sleep -Milliseconds 800
  $racineUia = [Windows.Automation.AutomationElement]::FromHandle($h)
  function Element([string]$nom) {
    $c = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), $nom
    $e = $null; $fin = (Get-Date).AddSeconds(6)
    # L'Explorateur peut masquer l'extension : on cherche avec, puis sans.
    $c2 = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), ([IO.Path]::GetFileNameWithoutExtension($nom))
    while ($null -eq $e -and (Get-Date) -lt $fin) {
      $e = $racineUia.FindFirst([Windows.Automation.TreeScope]::Descendants, $c)
      if ($null -eq $e) { $e = $racineUia.FindFirst([Windows.Automation.TreeScope]::Descendants, $c2) }
      if ($null -eq $e) { Start-Sleep -Milliseconds 200 }
    }
    if ($null -eq $e) { return $null }
    $r = $e.Current.BoundingRectangle; return @([int]($r.X + [math]::Min(60, $r.Width / 2)), [int]($r.Y + $r.Height / 2))
  }
  foreach ($cas in @(@($fichier, 'un fichier'), @($sousDossier, 'un dossier'))) {
    $nom = $cas[0]; $chemin = Join-Path $dossier $nom
    $p = Element $nom
    if ($null -eq $p) { "Non jugé : « $nom » introuvable dans l'Explorateur"; $nonJuge = $true; continue }
    [C]::PremierPlan($h); Start-Sleep -Milliseconds 300
    if ([C]::RacineSous($p[0], $p[1]) -ne $h) { "Non jugé : sous « $nom » se trouve « $([C]::Titre([C]::RacineSous($p[0], $p[1]))) »"; $nonJuge = $true; continue }
    $avant = (Lignes).Count
    if (-not (DeposerSurCorbeille $p[0] $p[1])) { continue }
    Verifier (Attendre { -not (Test-Path -LiteralPath $chemin) }) "$($cas[1]) lâché sur la Corbeille du dock quitte son dossier"
    Verifier ((DansCorbeille $nom).Count -ge 1) "$($cas[1]) lâché sur la Corbeille du dock est dans la corbeille (restaurable)"
    # Windows vide le dossier avant de rendre la main à Design, qui note ensuite.
    Verifier (Attendre { @(LignesDepuis $journal $avant | Select-String 'mis . la corbeille').Count -ge 1 }) "$($cas[1]) : le dock note l'envoi au journal"
  }
  # Une épingle glissée sur la Corbeille quitte le dock ; l'application reste installée.
  if (-not $Epingle) { $Epingle = @(Get-Content $epingles -Encoding UTF8 | Where-Object { $_ -ne '|' -and $_ -ne '' -and (CaseDe $_) -ge 0 -and (Lignes | Select-String 'Dock : disposition' | Select-Object -Last 1).Line -match ([regex]::Escape($_) + ' \d+-\d+ 0( |$)') }) | Select-Object -Last 1 }
  $xe = if ($Epingle) { CaseDe $Epingle } else { -1 }
  if ($xe -lt 0) { 'Non jugé : aucune épingle sans fenêtre à glisser'; $nonJuge = $true }
  else {
    # On écarte d'abord la souris. Si elle sautait de la Corbeille à l'épingle, l'agrandissement glisserait
    # encore et le clic prendrait l'icône voisine.
    [C]::SetCursorPos($ecran.Width / 2, $ecran.Height / 2) | Out-Null; Start-Sleep -Milliseconds 1500
    $autres = @(Get-Content $epingles -Encoding UTF8 | Where-Object { $_ -ne $Epingle })
    $avant = (Lignes).Count
    $sousEpingle = [C]::Titre([C]::RacineSous($xe, $yd))
    $gene = FenetreEtrangere $xe $yd $dock
    if ($gene) { "Non jugé : épingle « $Epingle » à saisir : $gene couvre le dock, hors de l'essai ; la fermer, puis rejouer."; $nonJuge = $true }
    else {
      if ($sousEpingle -ne 'Design.Dock') { $script:echecs++; "ÉCHEC : épingle « $Epingle » à saisir : le dock est sous la souris (« $sousEpingle »)" }
      else { [C]::Glisser($xe, $yd, (CaseDe 'corbeille'), $yd, $ecran.Width, $ecran.Height) }
      Verifier (Attendre { -not (@(Get-Content $epingles -Encoding UTF8) -contains $Epingle) }) "épingle « $Epingle » glissée sur la Corbeille : retirée du dock"
      Verifier ((@(Get-Content $epingles -Encoding UTF8) -join '|') -eq ($autres -join '|')) "épingle glissée sur la Corbeille : les autres épingles restent, dans leur ordre ($((Get-Content $epingles -Encoding UTF8) -join ', '))"
      Verifier (@(LignesDepuis $journal $avant | Select-String 'par la corbeille').Count -ge 1) 'épingle retirée par la corbeille : notée au journal'
    }
  }
} finally {
  if ($fenetre) { try { $fenetre.Quit() } catch {} }
  foreach ($nom in @($fichier, $sousDossier)) {
    foreach ($i in (DansCorbeille $nom)) {
      $r = Join-Path $i.DirectoryName ('$R' + $i.Name.Substring(2))
      if (Test-Path -LiteralPath $r) { Remove-Item -LiteralPath $r -Recurse -Force }
      Remove-Item -LiteralPath $i.FullName -Force
    }
  }
  if (Test-Path -LiteralPath $dossier) { Remove-Item -LiteralPath $dossier -Recurse -Force }
  if (-not [Linq.Enumerable]::SequenceEqual([byte[]][IO.File]::ReadAllBytes($epingles), [byte[]]$origine)) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $racine 'outils\relancer.ps1') -SansRelance | Out-Null
    [IO.File]::WriteAllBytes($epingles, $origine)
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $racine 'outils\relancer.ps1') | Out-Null
    'épingles d''origine remises, Design relancé'
  }
  [C]::SetCursorPos($curseur.X, $curseur.Y) | Out-Null
  OublierReglages (Join-Path $racine 'sortie\donnees')
}
"$reussis assertion(s) réussie(s), $echecs échec(s)" + $(if ($nonJuge) { ' ; des cas non jugés' } else { '' })
if ($echecs -gt 0) { exit 1 } elseif ($nonJuge) { exit 3 } else { exit 0 }
