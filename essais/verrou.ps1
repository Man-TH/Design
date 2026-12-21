# Verrou du premier plan. Après une entrée dans un autre processus, Windows annonce au premier plan une
# fenêtre qui ne l'a pas : la barre doit rester. Si la fenêtre l'obtient ensuite en se rattachant, sans
# événement, la barre doit s'effacer.
# Usage : powershell -ExecutionPolicy Bypass -File essais\verrou.ps1 [-Exe <Design.exe>]
# À lancer depuis un terminal, et non depuis un autre essai : le verrou ne vaut que pour un processus étranger
# à la fenêtre cliquée.
# Code : 0 réussi, 1 échec, 3 si Windows n'a pas posé le verrou.
param([string]$Exe)
$ErrorActionPreference = 'Stop'
if (-not $Exe) { $Exe = Join-Path (Split-Path -Parent $PSScriptRoot) 'sortie\Design.exe' }
if (-not (Test-Path $Exe)) { throw "Programme introuvable : $Exe" }
if (Get-Process Design -ErrorAction SilentlyContinue) { throw 'Design tourne déjà : arrêtez-le avant l''essai.' }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class V {
  [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy, data, flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] struct IN { public int type; public MI mi; }
  public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] static extern uint SendInput(uint n, IN[] e, int t);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int f);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool l);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  // Événements de premier plan reçus pour une fenêtre (écoute hors processus, délivrée par la boucle de messages).
  delegate void Rappel(IntPtr hk, uint evt, IntPtr h, int obj, int enf, uint fil, uint t);
  [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, Rappel r, uint pid, uint tid, uint f);
  [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
  static Rappel rappel; static IntPtr crochet; static IntPtr suivie; public static int Annonces;
  public static void Ecouter(IntPtr h) {
    suivie = h; Annonces = 0;
    if (rappel == null) rappel = delegate(IntPtr hk, uint evt, IntPtr w, int obj, int enf, uint fil, uint t) { if (w == suivie) Annonces++; };
    if (crochet == IntPtr.Zero) crochet = SetWinEventHook(3, 3, IntPtr.Zero, rappel, 0, 0, 0);
  }
  public static void Arreter() { if (crochet != IntPtr.Zero) { UnhookWinEvent(crochet); crochet = IntPtr.Zero; } }
  public static IntPtr Sous(int x, int y) { var p = new POINT { X = x, Y = y }; return GetAncestor(WindowFromPoint(p), 2); }
  public static void Clic(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(60); var e = new IN[2]; e[0].mi.flags = 2; e[1].mi.flags = 4; SendInput(2, e, Marshal.SizeOf(typeof(IN))); }
  // Premier plan pris en se rattachant à la file d'entrée de la fenêtre au premier plan.
  public static void Rattacher(IntPtr h) {
    int p; uint autre = GetWindowThreadProcessId(GetForegroundWindow(), out p), moi = GetCurrentThreadId();
    bool lie = autre != moi && AttachThreadInput(moi, autre, true);
    try { BringWindowToTop(h); SetForegroundWindow(h); } finally { if (lie) AttachThreadInput(moi, autre, false); }
  }
}
'@
[V]::SetProcessDPIAware() | Out-Null
$script:echecs = 0; $script:reussis = 0
function Verifier($condition, [string]$quoi) { if ($condition -is [array]) { throw "Verifier : condition à plusieurs valeurs : $quoi" }; $condition = [bool]$condition; if ($condition) { $script:reussis++ } else { $script:echecs++; Write-Host "ÉCHEC : $quoi" } }   # affiché et non rendu
function Pause([int]$ms) { $fin = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $fin) { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 } }
function Attendre([scriptblock]$condition, [int]$ms) { $fin = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $fin) { if (& $condition) { return $true }; Pause 50 }; return [bool](& $condition) }
function ParWmi([string]$ligne) { [void](Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $ligne }) }
function Noir { $g = New-Object System.Windows.Forms.Form; $g.FormBorderStyle = 'None'; $g.StartPosition = 'Manual'; $g.Bounds = [System.Drawing.Rectangle]::new(0, 0, 1920, 1080); $g.BackColor = 'Black'; $g }

$curseur = New-Object V+POINT; [V]::GetCursorPos([ref]$curseur) | Out-Null
$dossier = Join-Path ([IO.Path]::GetTempPath()) 'bureau_essai_verrou_explorateur'
$classe = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty, 'CabinetWClass')
function FenetreEssai { [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $classe) | Where-Object { $_.Current.Name -like 'bureau_essai_verrou_explorateur*' } | Select-Object -First 1 }
$jugement = 'non jugé'
try {
  New-Item -ItemType Directory -Force $dossier | Out-Null
  ParWmi "`"$Exe`""
  ParWmi "explorer.exe `"$dossier`""
  $barre = [IntPtr]::Zero
  Attendre { $script:barre = [V]::FindWindowEx([IntPtr]::Zero, [IntPtr]::Zero, 'Design.Surface', 'Design.Barre'); $script:barre -ne [IntPtr]::Zero -and [V]::IsWindowVisible($script:barre) } 10000 | Out-Null
  Attendre { $null -ne (FenetreEssai) } 10000 | Out-Null
  $e = FenetreEssai
  Verifier ($barre -ne [IntPtr]::Zero) 'la barre est affichée'
  Verifier ($null -ne $e) 'la fenêtre de l''Explorateur d''essai est ouverte'
  if ($barre -ne [IntPtr]::Zero -and $e) {
    $fe = [IntPtr]$e.Current.NativeWindowHandle
    # La fenêtre s'ouvre derrière les autres : on la remonte sans l'activer.
    [V]::SetWindowPos($fe, [IntPtr](-1), 200, 150, 900, 600, 0x40 -bor 0x10) | Out-Null
    [V]::SetWindowPos($fe, [IntPtr](-2), 0, 0, 0, 0, 0x1 -bor 0x2 -bor 0x10) | Out-Null; Pause 1000
    # Clique une place vide de la liste de fichiers, si la fenêtre d'essai est sous la souris.
    function Cliquer { if ([V]::Sous(1000, 650) -ne $fe) { return $false }; [V]::Clic(1000, 650); Pause 400; return [V]::GetForegroundWindow() -eq $fe }
    Verifier (Cliquer) 'vrai clic dans la fenêtre de l''Explorateur d''essai'
    # On observe la barre dès que la fenêtre paraît, pour voir même un effacement bref.
    $g = Noir; $g.CreateControl(); [V]::Ecouter($g.Handle); $g.Show()
    $cachee = 0; $fin = (Get-Date).AddMilliseconds(2800)
    while ((Get-Date) -lt $fin) { if (-not [V]::IsWindowVisible($barre)) { $cachee++ }; Pause 15 }
    $annonceA = [V]::Annonces
    if ([V]::GetForegroundWindow() -ne $g.Handle) {
      # Windows annonce la fenêtre puis reste muet au rattachement, ou l'inverse. On ne juge que le cas qui se
      # présente.
      $jugement = if ($annonceA -gt 0) { 'jugé' } else { 'jugé en partie' }
      if ($annonceA -eq 0) { 'Non jugé : Windows n''a pas annoncé la fenêtre restée derrière (rien à ne pas croire)' }
      Verifier ($cachee -eq 0) "plein écran resté derrière : la barre ne s'efface jamais ($cachee relevés sur 2,8 s où elle manquait)"
      $g.Close(); $g.Dispose(); Pause 500
      Verifier (Cliquer) 'second vrai clic dans la fenêtre de l''Explorateur d''essai'
      $g = Noir; $g.Show(); Pause 200
      [V]::Ecouter($g.Handle)
      [V]::Rattacher($g.Handle); Pause 300
      $annonces = [V]::Annonces
      Verifier ([V]::GetForegroundWindow() -eq $g.Handle) 'le rattachement donne le premier plan'
      if ($annonces -eq 0) {
        Verifier (Attendre { -not [V]::IsWindowVisible($barre) } 2500) 'premier plan pris sans événement : la barre s''efface'
      } else {
        # Windows a prévenu : le cas sans événement ne s'est pas présenté.
        $jugement = 'jugé en partie'
        "Non jugé : Windows a prévenu du premier plan au rattachement ($annonces événement(s))"
      }
      $g.Close(); $g.Dispose()
      Verifier (Attendre { [V]::IsWindowVisible($barre) } 2000) 'plein écran fermé : la barre revient'
    } else {
      'Non jugé : Windows a donné le premier plan sans verrou'
      $g.Close(); $g.Dispose()
    }
  }
} finally {
  Start-Process -FilePath $Exe -ArgumentList '/quitter' -Wait | Out-Null
  if (-not (Attendre { -not (Get-Process Design -ErrorAction SilentlyContinue) } 5000)) {
    Get-Process Design -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Process -FilePath $Exe -ArgumentList '/restaurer' -Wait | Out-Null
  }
  $e = FenetreEssai
  if ($e) { $e.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() }
  Remove-Item $dossier -Recurse -Force -ErrorAction SilentlyContinue
  [V]::SetCursorPos($curseur.X, $curseur.Y) | Out-Null
  [V]::Arreter()
}
"$script:reussis assertion(s) réussie(s), $script:echecs échec(s), $jugement"
if ($script:echecs -gt 0) { exit 1 } elseif ($jugement -ne 'jugé') { exit 3 } else { exit 0 }
