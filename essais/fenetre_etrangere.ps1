# Cherche si la fenêtre d'une autre application couvre le point visé par un essai. Le cas est alors « non
# jugé ». Si la cible a disparu, ou si c'est Design ou l'essai qui la couvre, l'échec reste un échec : le défaut
# peut venir du programme.
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class FenetreEtrangere {
  [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PT p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  public static IntPtr Racine(int x, int y) { var p = new PT(); p.X = x; p.Y = y; return GetAncestor(WindowFromPoint(p), 2); }
  public static int Processus(IntPtr h) { int p; GetWindowThreadProcessId(h, out p); return p; }
  public static string Classe(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
  public static string Titre(IntPtr h) { var s = new StringBuilder(128); GetWindowText(h, s, 128); return s.ToString(); }
}
'@

# Décrit la fenêtre étrangère au point (x, y), ou rend $null. Ne sont pas étrangers : l'essai, Design, la
# cible, $Siens et tout ce qu'ils ont lancé.
function FenetreEtrangere([int]$X, [int]$Y, [IntPtr]$Cible, [int[]]$Siens = @()) {
  if ($Cible -eq [IntPtr]::Zero -or -not [FenetreEtrangere]::IsWindow($Cible) -or -not [FenetreEtrangere]::IsWindowVisible($Cible)) { return $null }
  $h = [FenetreEtrangere]::Racine($X, $Y)
  if ($h -eq $Cible -or $h -eq [IntPtr]::Zero) { return $null }
  $p = [FenetreEtrangere]::Processus($h)
  $nos = @($PID, [FenetreEtrangere]::Processus($Cible)) + @(Get-Process Design -ErrorAction SilentlyContinue | ForEach-Object { $_.Id }) + $Siens
  if ($nos -contains $p) { return $null }
  $proc = Get-CimInstance Win32_Process -Filter "ProcessId = $p" -ErrorAction SilentlyContinue
  if ($proc -and $nos -contains [int]$proc.ParentProcessId) { return $null }
  $nom = if ($proc) { $proc.Name } else { "processus $p" }
  "$nom/$([FenetreEtrangere]::Classe($h)) « $([FenetreEtrangere]::Titre($h)) »"
}
