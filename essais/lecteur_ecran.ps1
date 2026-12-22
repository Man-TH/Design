# Ce qu'un lecteur d'écran obtient de Design, vu d'un autre programme par l'interface native de Windows. La vieille
# bibliothèque UIAutomationClient de .NET ne voit pas ces noms : elle ne peut pas servir ici. Design doit tourner.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'fenetre_etrangere.ps1')
ExigerEcran
if (-not (Get-Process Design -ErrorAction SilentlyContinue)) { 'Non jugé : Design ne tourne pas'; exit 3 }
Add-Type -ReferencedAssemblies Accessibility @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using Accessibility;
[ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IAutomate {
  void a1(); void a2(); void a3(); [PreserveSig] int ElementFromHandle(IntPtr h, out IElement e); void a5(); [PreserveSig] int GetFocusedElement(out IElement e);
  void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18();
  [PreserveSig] int CreateTrueCondition([MarshalAs(UnmanagedType.IUnknown)] out object c); }
[ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IElement {
  void b1(); void b2(); void b3(); [PreserveSig] int FindAll(int portee, [MarshalAs(UnmanagedType.IUnknown)] object c, out IListe l); void b5(); void b6(); void b7();
  [PreserveSig] int GetCurrentPropertyValue(int id, [MarshalAs(UnmanagedType.Struct)] out object v); }
[ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IListe {
  [PreserveSig] int Longueur(out int n); [PreserveSig] int Element(int i, out IElement e); }
public static class L {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern void keybd_event(byte v, byte s, uint f, IntPtr e);
  [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, int objet, ref Guid g, [MarshalAs(UnmanagedType.Interface)] out object o);
  const int NOM = 30005, ENFANTS = 2;
  static readonly IAutomate A = (IAutomate)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e")));
  static string Nom(IElement e) { object n; e.GetCurrentPropertyValue(NOM, out n); return n as string ?? ""; }
  public static bool Visible(string titre) { var h = FindWindow(null, titre); return h != IntPtr.Zero && IsWindowVisible(h); }
  // Nom de la fenêtre, puis de ses boutons.
  public static string[] Lire(string titre) {
    var r = new List<string>(); IElement e; IListe l; object c; int n = 0; var h = FindWindow(null, titre);
    if (h == IntPtr.Zero || A.ElementFromHandle(h, out e) != 0) return r.ToArray();
    r.Add(Nom(e)); A.CreateTrueCondition(out c); e.FindAll(ENFANTS, c, out l); if (l != null) l.Longueur(out n);
    for (int i = 0; i < n; i++) { IElement f; l.Element(i, out f); r.Add(Nom(f)); }
    return r.ToArray(); }
  public static string Annonce() { IElement e; return A.GetFocusedElement(out e) == 0 && e != null ? Nom(e) : ""; }
  public static bool Appuyer(string titre, string bouton) {
    var g = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); object o;
    if (AccessibleObjectFromWindow(FindWindow(null, titre), -4, ref g, out o) != 0) return false;
    var a = (IAccessible)o; for (int i = 1; i <= a.accChildCount; i++) if (a.get_accName(i) == bouton) { a.accDoDefaultAction(i); return true; }
    return false; }
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  public static bool AuClavier(string titre) { var h = FindWindow(null, titre); return h != IntPtr.Zero && h == GetForegroundWindow(); }
  // Frappe pour le lanceur : sans le clavier, elle irait dans l'application de l'utilisateur.
  public static bool Frapper(params byte[] t) { if (!AuClavier("Design.Lanceur")) return false; Touches(t); return true; }
  public static void Touches(params byte[] t) {
    foreach (var v in t) { keybd_event(v, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(30); }
    for (int i = t.Length - 1; i >= 0; i--) { keybd_event(t[i], 0, 2, IntPtr.Zero); System.Threading.Thread.Sleep(30); } }
}
'@
$reussis = 0; $echecs = 0
function Verifier([bool]$condition, [string]$quoi) { if ($condition) { $script:reussis++ } else { ExigerEcran; $script:echecs++; "ÉCHEC : $quoi" } }
function Attendre([scriptblock]$condition, [int]$ms = 3000) {
  $fin = (Get-Date).AddMilliseconds($ms)
  do { if (& $condition) { return $true }; Start-Sleep -Milliseconds 50 } while ((Get-Date) -lt $fin)
  $false
}
$ECHAP = 0x1B; $BAS = 0x28
if ([L]::Visible('Design.Lanceur')) { 'Non jugé : le lanceur est déjà ouvert'; exit 3 }
try {
  $dock = [L]::Lire('Design.Dock'); $barre = [L]::Lire('Design.Barre')
  Verifier ($dock[0] -eq 'Dock' -and $dock -contains 'Corbeille' -and $dock.Count -gt 2) "dock : nommé, avec ses icônes ($($dock -join ' ; '))"
  Verifier ($barre[0] -eq 'Barre du haut' -and $barre -contains 'Menu système' -and @($barre -match '^Volume').Count -eq 1) "barre : nommée, avec ses boutons ($($barre -join ' ; '))"
  Verifier (@(@($dock) + @($barre) | Where-Object { -not $_ -or $_ -match '[\uE000-\uF8FF]' }).Count -eq 0) 'aucun bouton sans nom ni nommé par un code d''icône'

  # Appuyer depuis le lecteur, sans la souris.
  Verifier ([L]::Appuyer('Design.Barre', 'Rechercher')) 'barre : le bouton Rechercher accepte l''appui'
  Verifier (Attendre { [L]::Visible('Design.Lanceur') }) 'appui sur Rechercher : le lanceur s''ouvre'
  Verifier (Attendre { [L]::Lire('Design.Lanceur').Count -gt 5 }) "lanceur : ses tuiles sont nommées ($(([L]::Lire('Design.Lanceur') | Select-Object -First 5) -join ' ; '))"
  Verifier (Attendre { [L]::AuClavier('Design.Lanceur') } 1000) 'appui sur Rechercher : le lanceur reçoit le clavier'
  [void][L]::Frapper($ECHAP)
  Verifier (Attendre { -not [L]::Visible('Design.Lanceur') }) 'Échap : le lanceur se ferme'

  # Au clavier seul : Alt+Espace, 12*3 au pavé numérique, puis la ligne suivante.
  [L]::Touches(0x12, 0x20)
  Verifier (Attendre { [L]::Visible('Design.Lanceur') }) 'Alt+Espace : le lanceur s''ouvre'
  Verifier (Attendre { [L]::AuClavier('Design.Lanceur') } 1000) 'Alt+Espace : le lanceur reçoit le clavier'
  foreach ($t in 0x61, 0x62, 0x6A, 0x63) { [void][L]::Frapper([byte]$t) }
  Verifier (Attendre { [L]::Annonce() -like '36*' }) "calcul : le résultat est annoncé ($([L]::Annonce()))"
  $avant = [L]::Annonce(); [void][L]::Frapper($BAS)
  Verifier (Attendre { $a = [L]::Annonce(); $a -and $a -ne $avant }) "flèche bas : la ligne suivante est annoncée ($([L]::Annonce()))"
} finally {
  # Refermé par son bouton, qui marche même sans le clavier.
  if ([L]::Visible('Design.Lanceur')) { [void][L]::Frapper($ECHAP); Start-Sleep -Milliseconds 400 }
  if ([L]::Visible('Design.Lanceur')) { [void][L]::Appuyer('Design.Barre', 'Rechercher') }
}
"$reussis assertion(s) réussie(s), $echecs échec(s)"
if ($echecs -gt 0) { exit 1 } else { exit 0 }
