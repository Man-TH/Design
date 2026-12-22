# Passe d'une application à l'autre par le dock et vérifie laquelle est vraiment devant, y compris quand Windows
# refuse la première demande. Design doit tourner.
# Usage : powershell -ExecutionPolicy Bypass -File essais\premier_plan.ps1 [-Fois 5] [-Applications "Nom1,Nom2"]
#   -Applications : deux applications ouvertes de l'utilisateur, prises en plus des fenêtres d'essai (début de leur nom).
#   -InactifS     : attend que personne ne touche au poste depuis ce temps.
# Prend la souris une demi-minute ; s'arrête (code 3) si quelqu'un la reprend.
# -Fenetre : usage interne, tient une fenêtre d'essai dans son propre processus.
param([int]$Fois = 5, [string]$Applications = '', [int]$InactifS = 0, [int]$AttenteMaxS = 1500, [string]$Fenetre = '')
$ErrorActionPreference = 'Stop'
if ($Fenetre) {
  Add-Type -AssemblyName System.Windows.Forms, System.Drawing
  # Une identité d'application par fenêtre : le dock montre deux applications, pas deux fenêtres de PowerShell.
  Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices;
public static class Identite {
  [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct Cle { public Guid F; public uint P; }
  [StructLayout(LayoutKind.Sequential)] public struct Valeur { public ushort Type, a, b, c; public IntPtr Texte, Reste; }
  [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IMagasin { void Nombre(out uint n); void Cle(uint i, out Cle c); void Lire(ref Cle c, out Valeur v); void Ecrire(ref Cle c, ref Valeur v); void Valider(); }
  [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IMagasin m);
  public static void Donner(IntPtr h, string id) {
    var iid = typeof(IMagasin).GUID; IMagasin m; Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(h, ref iid, out m));
    var c = new Cle { F = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), P = 5 }; var v = new Valeur { Type = 31, Texte = Marshal.StringToCoTaskMemUni(id) };
    m.Ecrire(ref c, ref v); m.Valider(); }
}
"@
  $a = $Fenetre -eq 'EssaiA'
  $f = New-Object System.Windows.Forms.Form -Property @{ Text = $Fenetre; StartPosition = 'Manual'; Bounds = (New-Object Drawing.Rectangle $(if ($a) { 420 } else { 640 }), 330, 520, 300); BackColor = $(if ($a) { 'SteelBlue' } else { 'SeaGreen' }) }
  [Identite]::Donner($f.Handle, $Fenetre)
  $fin = New-Object System.Windows.Forms.Timer -Property @{ Interval = 180000 }; $fin.Add_Tick({ $f.Close() }); $fin.Start()
  [System.Windows.Forms.Application]::Run($f)
  exit 0
}
. (Join-Path $PSScriptRoot 'fenetre_etrangere.ps1')
ExigerEcran
$sortie = Join-Path (Split-Path $PSScriptRoot) 'sortie'
$journal = Join-Path $sortie 'donnees\journal.txt'
. (Join-Path $PSScriptRoot 'lignes_journal.ps1')
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices;
public static class PP {
  public struct PT { public int X, Y; }
  [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy, data; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] struct IN { public int type; public MI mi; }
  [StructLayout(LayoutKind.Sequential)] struct LI { public int cb; public uint t; }
  [StructLayout(LayoutKind.Sequential)] struct R { public int L, H, D, B; }
  [DllImport("user32.dll")] static extern uint SendInput(uint n, IN[] e, int t);
  [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LI l);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out PT p);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int l, int t, uint f);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PT p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
  public static int Pid(IntPtr h) { int p; GetWindowThreadProcessId(h, out p); return p; }
  public static int PidSous(int x, int y) { PT p; p.X = x; p.Y = y; return Pid(GetAncestor(WindowFromPoint(p), 2)); }
  public static uint Inactif() { var l = new LI(); l.cb = 8; GetLastInputInfo(ref l); return ((uint)Environment.TickCount - l.t) / 1000; }
  public static int gx, gy;
  public static void Aller(int x, int y) { SetCursorPos(x, y); gx = x; gy = y; }
  public static bool Reprise() { PT p; GetCursorPos(out p); return Math.Abs(p.X - gx) > 2 || Math.Abs(p.Y - gy) > 2; }
  static void Souris(uint f) { var e = new IN[1]; e[0].mi.flags = f; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  public static void ClicVif(int x, int y, int pas) { Souris(2); System.Threading.Thread.Sleep(30); Aller(x + pas, y); System.Threading.Thread.Sleep(30); Souris(4); }
  public static void Appui() { Souris(2); Souris(4); }
  public static void Clic(int x, int y) { Aller(x, y); System.Threading.Thread.Sleep(60); Appui(); }
  // Clic posté au dock sans passer par la souris : Design n'a pas reçu la dernière entrée, Windows lui refuse
  // le premier plan.
  public static string Place(IntPtr h) { R r; GetWindowRect(h, out r); return r.L + "," + r.H + "," + r.D + "," + r.B; }
  public static void ClicPoste(IntPtr h, int x, int y) { R r; GetWindowRect(h, out r); var l = new IntPtr(((y - r.H) << 16) | ((x - r.L) & 0xFFFF)); PostMessage(h, 0x201, new IntPtr(1), l); PostMessage(h, 0x202, IntPtr.Zero, l); }
}
"@
[void][PP]::SetProcessDPIAware()
if ($InactifS -gt 0) {
  $fin = (Get-Date).AddSeconds($AttenteMaxS)
  while ([PP]::Inactif() -lt $InactifS) { if ((Get-Date) -gt $fin) { "Non jugé : poste occupé pendant $AttenteMaxS s"; exit 3 }; Start-Sleep -Seconds 2 }
}

$echecs = 0; $reussis = 0
function Verifier([bool]$c, [string]$quoi) {
  if ($c) { $script:reussis++; return }
  ExigerEcran; $script:echecs++; "ÉCHEC : $quoi (devant : $(Nom ([PP]::GetForegroundWindow())), sous la souris : $([PP]::PidSous([PP]::gx, [PP]::gy)))"
  Get-Content $journal -Encoding UTF8 -Tail 4 | ForEach-Object { "    " + $_.Substring(11, [math]::Min(110, $_.Length - 11)) }
}
function Nom([IntPtr]$h) { try { (Get-Process -Id ([PP]::Pid($h))).ProcessName } catch { 'rien' } }
function Attendre([scriptblock]$c, [int]$ms = 1500) { $fin = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $fin) { if (& $c) { return $true }; Start-Sleep -Milliseconds 15 }; [bool](& $c) }
function Garde { if ([PP]::Reprise()) { throw 'SOURIS' } }
# Aucun clic sans avoir vérifié à qui est la fenêtre visée.
function Cliquer([int]$x, [int]$y, [int]$proprietaire, [switch]$SansAppui) {
  Garde
  if (-not (Attendre { [PP]::PidSous($x, $y) -eq $proprietaire } 600)) { throw "clic retenu en ($x, $y) : une autre fenêtre s'y trouve" }
  # Sur le dock, la souris attend comme une main : pendant 400 ms, l'agrandissement glisse jusqu'à elle et l'icône
  # visée n'est pas encore dessous.
  if ($proprietaire -eq $pidDock) { [PP]::Aller($x, $y); Start-Sleep -Milliseconds 500; Garde; if (-not $SansAppui) { [PP]::Appui() } } else { [PP]::Clic($x, $y) }
}
function Case([string]$motif) {
  $l = (DernierDe $journal 'Dock : disposition').Line
  if ($l -match ('\| (' + $motif + '[^|]*?) (\d+)-(\d+) (\d+) \|')) { [int](([int]$Matches[2] + [int]$Matches[3]) / 2) }
}
function Contraste([int]$x, [int]$y) {
  $b = New-Object System.Drawing.Bitmap 28, 28; $g = [System.Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($x - 14, $y - 14, 0, 0, $b.Size); $g.Dispose()
  $v = foreach ($i in 0..13) { foreach ($k in 0..13) { $p = $b.GetPixel($i * 2, $k * 2); [int]$p.R + $p.G + $p.B } }; $b.Dispose()
  $e = $v | Measure-Object -Minimum -Maximum; $e.Maximum - $e.Minimum
}
function Devant($pidVoulu) { [PP]::Pid([PP]::GetForegroundWindow()) -eq $pidVoulu }

$y = [System.Math]::Max(0, (Get-CimInstance Win32_VideoController | Where-Object CurrentVerticalResolution | Select-Object -First 1).CurrentVerticalResolution - 34)
$depart = [PP]::GetForegroundWindow(); $c0 = New-Object PP+PT; [void][PP]::GetCursorPos([ref]$c0)
$p = @{}
try {
  foreach ($n in 'EssaiA', 'EssaiB') {
    # Lancées par WMI : nées de l'essai, elles hériteraient de son droit au premier plan.
    $r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = "powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Fenetre $n" }
    if ($r.ReturnValue -ne 0) { throw "lancement de la fenêtre $n refusé (code $($r.ReturnValue))" }
    $p[$n] = $r.ProcessId
  }
  if (-not (Attendre { [PP]::FindWindow([NullString]::Value, 'EssaiA') -ne [IntPtr]::Zero -and [PP]::FindWindow([NullString]::Value, 'EssaiB') -ne [IntPtr]::Zero } 15000)) { throw "fenêtres d'essai absentes" }
  $A = [PP]::FindWindow([NullString]::Value, 'EssaiA'); $B = [PP]::FindWindow([NullString]::Value, 'EssaiB')
  $dock = [PP]::FindWindow([NullString]::Value, 'Design.Dock'); $pidDock = [PP]::Pid($dock); $pidA = [PP]::Pid($A)
  # Posée au bord du dock, la souris se trouverait dessus quand il s'élargit : agrandi, il ne note plus sa disposition.
  [PP]::Aller(500, 520)
  if (-not (Attendre { (Case 'EssaiA') -and (Case 'EssaiB') } 4000)) { throw "fenêtres d'essai absentes du dock" }
  $xb = Case 'EssaiB'
  # Windows ne connaît pas ces applications : leur icône vient de leur exécutable. Le verre seul est presque uni.
  Verifier (Attendre { (Contraste $xb ($y - 5)) -gt 150 } 3000) "application inconnue de Windows : son icône est dessinée (contraste $(Contraste $xb ($y - 5)))"
  # A devant tout, puis cliquée pour de vrai : la dernière entrée est à elle.
  function MettreA {
    Garde
    [void][PP]::SetWindowPos($A, [IntPtr](-1), 0, 0, 0, 0, 0x13); [void][PP]::SetWindowPos($A, [IntPtr](-2), 0, 0, 0, 0, 0x13)
    Cliquer 500 520 $pidA
    if (-not (Attendre { [PP]::GetForegroundWindow() -eq $A })) { throw "la fenêtre A n'est pas devant (condition)" }
    Start-Sleep -Milliseconds 150
  }
  [PP]::Aller(500, 520)

  $marque = (Get-Content $journal -Encoding UTF8).Count
  for ($i = 1; $i -le $Fois; $i++) {
    MettreA
    # Le rebond d'une alerte fait grandir la fenêtre du dock : on attend qu'elle se pose, sinon le point visé serait faux.
    $vue = ''; $null = Attendre { $v = [PP]::Place($dock); $calme = $v -eq $script:vue; $script:vue = $v; Start-Sleep -Milliseconds 120; $calme } 5000
    [PP]::ClicPoste($dock, $xb, $y); Verifier (Attendre { [PP]::GetForegroundWindow() -eq $B }) "demande refusée une première fois, passage $i : l'application choisie passe devant"
  }
  Start-Sleep -Milliseconds 700
  $refus = @(LignesDepuis $journal $marque | Where-Object { $_ -match 'Premier plan : .* devant .*après \d refus' }).Count
  Verifier ($refus -eq $Fois) "condition : Windows a bien refusé la première demande à chaque passage ($refus sur $Fois)"

  for ($i = 1; $i -le $Fois; $i++) {
    MettreA; Cliquer $xb $y $pidDock; [PP]::Aller(500, 520)
    Verifier (Attendre { [PP]::GetForegroundWindow() -eq $B }) "clic au dock, passage $i : l'application choisie passe devant"
  }
  for ($i = 1; $i -le 3; $i++) {
    MettreA; Cliquer $xb $y $pidDock; Start-Sleep -Milliseconds 120; [PP]::Appui(); Start-Sleep -Milliseconds 1100
    Verifier ([PP]::GetForegroundWindow() -eq $B -and -not [PP]::IsIconic($B)) "double-clic au dock, passage $i : l'application reste devant, pas réduite"
  }
  # Souris qui passe en cliquant : appui sur B, relâché 25 px plus loin, partie aussitôt.
  for ($i = 1; $i -le 3; $i++) {
    MettreA; Cliquer $xb $y $pidDock -SansAppui; [PP]::ClicVif($xb, $y, -25); [PP]::Aller(500, 520)
    Verifier (Attendre { [PP]::GetForegroundWindow() -eq $B }) "clic vif au dock, passage $i : l'application choisie passe devant"
  }
  Start-Sleep -Milliseconds 900; Cliquer $xb $y $pidDock
  Verifier (Attendre { [PP]::IsIconic($B) }) "un clic sur l'application de devant la réduit toujours"
  Garde; [PP]::Appui()
  Verifier (Attendre { [PP]::GetForegroundWindow() -eq $B -and -not [PP]::IsIconic($B) }) "un clic la ramène"
  MettreA; [void][PP]::SetWindowPos($A, [IntPtr](-1), 0, 0, 0, 0, 0x13)
  Cliquer $xb $y $pidDock; [PP]::Aller(500, 520)
  Verifier (Attendre { [PP]::PidSous(800, 480) -eq $p['EssaiB'] }) "fenêtre « toujours au-dessus » devant : l'application choisie la couvre"

  $noms = @($Applications -split ',' | Where-Object { $_ })
  if ($noms.Count -eq 2) {
    $x1 = Case $noms[0]; $x2 = Case $noms[1]
    if (-not $x1 -or -not $x2) { throw "applications absentes du dock : $Applications" }
    for ($i = 1; $i -le $Fois; $i++) {
      foreach ($k in 0, 1) {
        Cliquer @($x1, $x2)[$k] $y $pidDock
        $ok = Attendre { (Nom ([PP]::GetForegroundWindow())) -like "$($noms[$k])*" }
        Start-Sleep -Milliseconds 900
        $vu = [PP]::PidSous(960, 700); $sous = try { (Get-Process -Id $vu).ProcessName } catch { 'rien' }
        Verifier ($ok -and (Nom ([PP]::GetForegroundWindow())) -like "$($noms[$k])*" -and $sous -like "$($noms[$k])*") "$($noms[$k]) choisi au dock, passage $i : devant et visible (sous le curseur : $sous)"
      }
    }
  }
}
catch { if ("$_" -match 'SOURIS') { "Non jugé : la souris a été reprise ($reussis réussis, $echecs échecs avant)"; $echecs = -1 } else { "ÉCHEC : $_"; $echecs++ } }
finally {
  foreach ($id in $p.Values) { Stop-Process -Id $id -Force -ErrorAction SilentlyContinue }
  if ($echecs -ge 0) { [void][PP]::SetCursorPos($c0.X, $c0.Y) }
  [void][PP]::SetForegroundWindow($depart)
  Start-Sleep -Milliseconds 300
}
if ($echecs -lt 0) { exit 3 }
"$reussis réussis, $echecs échecs"
exit [int]($echecs -gt 0)
