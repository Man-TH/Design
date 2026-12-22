# Essai d'intégration : lance Design, vérifie dans Windows ce qu'il fait, puis que tout est rendu à la fin.
# Usage : powershell -ExecutionPolicy Bypass -File essais\integration.ps1 [-Exe <Design.exe>] [-Sections
# « 7,11 ter »] [-ArretAuPremierEchec] [-RelancerExplorateur]
# -Sections : ne joue que ces sections, avec la 1 (lancement) et celles dont elles dépendent.
# -RelancerExplorateur : essaie aussi le redémarrage de l'Explorateur, qui ferme les fenêtres de dossiers.
# Attention : l'essai prend la souris, le clavier et l'écran pendant plusieurs minutes. Il masque la barre des
# tâches, change le volume d'un pas, ouvre et ferme des fenêtres de l'Explorateur, Photos, Paint et les volets
# de Windows. Réglages, épingles, volume et souris sont rendus à la fin, même après une erreur.
param([string]$Exe, [switch]$RelancerExplorateur, [switch]$ArretAuPremierEchec, [string[]]$Sections)
$ErrorActionPreference = 'Stop'
if (-not $Exe) { $Exe = Join-Path (Split-Path -Parent $PSScriptRoot) 'sortie\Design.exe' }
if (-not (Test-Path $Exe)) { throw "Programme introuvable : $Exe" }
# Les essais des règles envoient une vraie notification et prennent le micro : s'ils tournent en même temps,
# ils occupent l'île et faussent ses sections.
$enMarche = @(Get-Process -Name 'Essais' -ErrorAction SilentlyContinue)
if ($enMarche.Count -gt 0) { throw "Essais.exe en marche ($(@($enMarche | ForEach-Object { $_.Id }) -join ', ')) : banc des règles en cours ? L'intégration attend sa fin." }
$journal = Join-Path (Split-Path -Parent $Exe) 'donnees\journal.txt'
. (Join-Path $PSScriptRoot 'lignes_journal.ps1')
. (Join-Path $PSScriptRoot 'fenetre_etrangere.ps1')
ExigerEcran

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing, System.Windows.Forms -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class W {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Ri, B; }
  [StructLayout(LayoutKind.Sequential)] public struct A { public int cb; public IntPtr h; public int m; public int e; public R rc; public IntPtr l; }
  [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(int m, ref A d);
  [DllImport("user32.dll")] public static extern bool SystemParametersInfo(int a, int p, ref R r, int w);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll", EntryPoint = "IsWindowVisible")] static extern bool Montree(IntPtr h);
  // Une surface de Design peut dormir, montrée à Windows mais sans un pixel : c'est elle qui dit si elle se voit.
  public static bool IsWindowVisible(IntPtr h) {
    var c = new System.Text.StringBuilder(64); IntPtr v;
    if (!Montree(h)) return false; GetClassName(h, c, 64);
    return c.ToString() != "Design.Surface" || SendMessageTimeout(h, cadre, new IntPtr(2), IntPtr.Zero, 2, 1000, out v) == IntPtr.Zero || (long)v != 0;
  }
  [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
  public static int Etat() { var a = new A(); a.cb = Marshal.SizeOf(typeof(A)); return (int)SHAppBarMessage(4, ref a); }
  // Barre d'un autre programme posée sur le bord bas, épaisse de « ep » ; retirée par VoisineRetiree.
  public static void Voisine(IntPtr h, int ep) {
    var a = new A(); a.cb = Marshal.SizeOf(typeof(A)); a.h = h; a.e = 3; SHAppBarMessage(0, ref a);
    a.rc.L = 0; a.rc.Ri = 1920; a.rc.T = 1080 - ep; a.rc.B = 1080; SHAppBarMessage(2, ref a);
    a.rc.T = a.rc.B - ep; SHAppBarMessage(3, ref a);
  }
  public static void VoisineRetiree(IntPtr h) { var a = new A(); a.cb = Marshal.SizeOf(typeof(A)); a.h = h; SHAppBarMessage(1, ref a); }
  public static string Zone() { var r = new R(); SystemParametersInfo(0x30, 0, ref r, 0); return r.L + "," + r.T + "," + r.Ri + "," + r.B; }
  public static int Pid(IntPtr h) { int p; GetWindowThreadProcessId(h, out p); return p; }
  public static string Proprietaire(IntPtr h) { int p; GetWindowThreadProcessId(h, out p); return System.Diagnostics.Process.GetProcessById(p).ProcessName; }
  public static IntPtr Explorateur() { IntPtr h = IntPtr.Zero; while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) if (Proprietaire(h) == "explorer") return h; return IntPtr.Zero; }
  // Rectangle dessiné : pendant un mouvement, une fenêtre de Design est plus grande que ce qu'elle montre.
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
  [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
  static readonly int cadre = RegisterWindowMessage("Design.Diagnostic.Cadre");
  static bool Dessine(IntPtr h, out R r) {
    var c = new System.Text.StringBuilder(64); GetClassName(h, c, 64); IntPtr p, t;
    if (c.ToString() != "Design.Surface" || SendMessageTimeout(h, cadre, IntPtr.Zero, IntPtr.Zero, 2, 1000, out p) == IntPtr.Zero
        || SendMessageTimeout(h, cadre, new IntPtr(1), IntPtr.Zero, 2, 1000, out t) == IntPtr.Zero || (long)t == 0) return GetWindowRect(h, out r);
    int o = (int)(long)p, d = (int)(long)t; r = new R(); r.L = (short)(o & 0xFFFF); r.T = (short)(o >> 16); r.Ri = r.L + (d & 0xFFFF); r.B = r.T + (d >> 16); return true;
  }
  public static string Rect(IntPtr h) { R r; Dessine(h, out r); return r.L + "," + r.T + "," + r.Ri + "," + r.B; }
  [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
  [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr StyleDe(IntPtr h, int i);
  public static long Style(IntPtr h) { return (long)StyleDe(h, -16); }
  public static void Cliquer(IntPtr h, int x, int y) { IntPtr l = (IntPtr)((y << 16) | x); PostMessage(h, 0x200, IntPtr.Zero, l); PostMessage(h, 0x201, (IntPtr)1, l); PostMessage(h, 0x202, IntPtr.Zero, l); }
  // Vraie souris : le curseur se déplace, les boutons et la molette passent par la file d'entrée de Windows.
  [StructLayout(LayoutKind.Sequential)] public struct MI { public int dx, dy, data; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] public struct IN { public int type; public MI mi; }
  [DllImport("user32.dll")] public static extern uint SendInput(uint n, IN[] e, int t);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out System.Drawing.Point p);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  static void Souris(uint drapeau, int donnee) { var e = new IN[1]; e[0].type = 0; e[0].mi.flags = drapeau; e[0].mi.data = donnee; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  // Où l'essai a mis la souris : trouvée ailleurs, c'est que quelqu'un d'autre s'en sert et que l'essai ne juge plus rien.
  static int poseX, poseY; static bool pose;
  public static int Etrangers; public static string DernierEtranger;
  static void Poser(int x, int y) { var e = System.Windows.Forms.Screen.PrimaryScreen.Bounds; poseX = Math.Max(0, Math.Min(e.Width - 1, x)); poseY = Math.Max(0, Math.Min(e.Height - 1, y)); pose = true; }
  public static void Surveiller() {
    System.Drawing.Point p; if (!pose || !GetCursorPos(out p) || (Math.Abs(p.X - poseX) <= 4 && Math.Abs(p.Y - poseY) <= 4)) return;
    Etrangers++; DernierEtranger = p.X + "," + p.Y + " au lieu de " + poseX + "," + poseY; pose = false;
  }
  public static void Aller(int x, int y) { Surveiller(); SetCursorPos(x, y); Poser(x, y); System.Threading.Thread.Sleep(60); }
  public static void Clic(int x, int y) { Aller(x, y); Souris(0x2, 0); Souris(0x4, 0); }
  public static void Appuyer() { Souris(0x2, 0); }
  public static void Relacher() { Souris(0x4, 0); }
  public static void Survoler(int x0, int y0, int x1, int y1) { Deplacer(x0, y0, x1, y1); }
  public static IntPtr RacineSous(int x, int y) { return GetAncestor(WindowFromPoint(new System.Drawing.Point(x, y)), 2); }
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  // Touche réelle (appui puis relâche), par la même voie que le clavier.
  [StructLayout(LayoutKind.Explicit, Size = 40)] struct INK { [FieldOffset(0)] public int type; [FieldOffset(8)] public ushort vk; [FieldOffset(12)] public uint flags; }
  [DllImport("user32.dll")] static extern uint SendInput(uint n, INK[] e, int t);
  static void Frapper(ushort vk, uint relache, int ms) { var e = new INK[1]; e[0].type = 1; e[0].vk = vk; e[0].flags = relache; SendInput(1, e, 40); System.Threading.Thread.Sleep(ms); }
  // Tenue comme par une main : la première touche encore enfoncée quand la seconde agit.
  public static void Combinaison(ushort a, ushort b) { Frapper(a, 0, 50); Frapper(b, 0, 70); Frapper(b, 2, 40); Frapper(a, 2, 300); }
  public static void Touche(ushort vk) { var e = new INK[2]; e[0].type = 1; e[0].vk = vk; e[1].type = 1; e[1].vk = vk; e[1].flags = 2; SendInput(2, e, 40); System.Threading.Thread.Sleep(150); }
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  // Glisser tenu : appui à la source, déplacement jusqu'au but, sans lâcher ; Lacher finit le geste.
  public static void Prendre(int x0, int y0, int x1, int y1) {
    Aller(x0, y0); Vers(x0, y0); Souris(0x2, 0); System.Threading.Thread.Sleep(150);
    for (int i = 1; i <= 30; i++) { Vers(x0 + (x1 - x0) * i / 30, y0 + (y1 - y0) * i / 30); System.Threading.Thread.Sleep(30); }
    Vers(x1 + 2, y1); System.Threading.Thread.Sleep(250); Vers(x1, y1); System.Threading.Thread.Sleep(100);
  }
  // Déplacement continu, comme une main : une suite de petits pas (un saut direct ne passe pas par les fenêtres entre deux).
  public static void Deplacer(int x0, int y0, int x1, int y1) { for (int i = 1; i <= 15; i++) { Vers(x0 + (x1 - x0) * i / 15, y0 + (y1 - y0) * i / 15); System.Threading.Thread.Sleep(10); } System.Threading.Thread.Sleep(60); }
  public static void Lacher() { Souris(0x4, 0); System.Threading.Thread.Sleep(400); }
  public static string Titre(IntPtr h) { var sb = new StringBuilder(256); GetWindowText(h, sb, 256); return sb.ToString(); }
  public static void ClicDroit(int x, int y) { Aller(x, y); Souris(0x8, 0); Souris(0x10, 0); }
  public static void ClicMilieu(int x, int y) { Aller(x, y); Souris(0x20, 0); Souris(0x40, 0); }
  public static void Molette(int x, int y, int crans) { Aller(x, y); Souris(0x800, 120 * crans); }
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point p);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  public static string Sous(int x, int y) { IntPtr h = WindowFromPoint(new System.Drawing.Point(x, y)); var sb = new StringBuilder(128); GetWindowText(h, sb, 128); return Proprietaire(h) + " « " + sb + " »"; }
  // Glisser réel : bouton gauche appuyé, déplacements absolus pas à pas, lâcher au but.
  static void Vers(int x, int y) { Poser(x, y); var e = new IN[1]; e[0].type = 0; e[0].mi.dx = x * 65535 / 1919; e[0].mi.dy = y * 65535 / 1079; e[0].mi.flags = 0x8001; SendInput(1, e, Marshal.SizeOf(typeof(IN))); }
  public static void Glisser(int x0, int y0, int x1, int y1) {
    Aller(x0, y0); Vers(x0, y0); Souris(0x2, 0); System.Threading.Thread.Sleep(150);
    for (int i = 1; i <= 30; i++) { Vers(x0 + (x1 - x0) * i / 30, y0 + (y1 - y0) * i / 30); System.Threading.Thread.Sleep(30); }
    Vers(x1 + 2, y1); System.Threading.Thread.Sleep(250); Vers(x1, y1); System.Threading.Thread.Sleep(600);
    Souris(0x4, 0); System.Threading.Thread.Sleep(400);
  }
  // Premier plan pris en se rattachant à la file d'entrée de la fenêtre au premier plan : Windows n'émet alors aucun
  // événement de premier plan.
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool lier);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  public static void PremierPlanSansEvenement(IntPtr h) {
    int p; uint autre = GetWindowThreadProcessId(GetForegroundWindow(), out p), moi = GetCurrentThreadId();
    bool lie = autre != moi && AttachThreadInput(moi, autre, true);
    try { BringWindowToTop(h); SetForegroundWindow(h); } finally { if (lie) AttachThreadInput(moi, autre, false); }
  }
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
  // Pixels proches de la couleur d'accent dans un rectangle de l'écran (barre de progression du dock).
  [StructLayout(LayoutKind.Sequential)] struct FW { public uint cb; public IntPtr h; public uint flags, n, ms; }
  [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FW f);
  public static void Clignoter(IntPtr h, uint fois) { var f = new FW { cb = (uint)Marshal.SizeOf(typeof(FW)), h = h, flags = 3, n = fois, ms = 0 }; FlashWindowEx(ref f); }
  // Clarté moyenne (0 à 255) des points d'un rectangle de l'écran.
  public static double Clarte(int g, int h, int d, int b) {
    using (var img = new System.Drawing.Bitmap(d - g, b - h)) {
      using (var gr = System.Drawing.Graphics.FromImage(img)) gr.CopyFromScreen(g, h, 0, 0, img.Size);
      double s = 0; int n = 0;
      for (int y = 0; y < img.Height; y += 2) for (int x = 0; x < img.Width; x += 2) { var c = img.GetPixel(x, y); s += (c.R + c.G + c.B) / 3.0; n++; }
      return s / n;
    }
  }
  // Pixels proches (40 par canal) de l'accent de Windows, lu par l'essai dans Windows (UISettings), jamais dans Design.
  public static int Accent(int g, int h, int d, int b, int ar, int ag, int ab) {
    using (var img = new System.Drawing.Bitmap(d - g, b - h)) {
      using (var gr = System.Drawing.Graphics.FromImage(img)) gr.CopyFromScreen(g, h, 0, 0, img.Size);
      int n = 0;
      for (int y = 0; y < img.Height; y++) for (int x = 0; x < img.Width; x++) {
        var c = img.GetPixel(x, y);
        if (Math.Abs(c.R - ar) < 40 && Math.Abs(c.G - ag) < 40 && Math.Abs(c.B - ab) < 40) n++;
      }
      return n;
    }
  }
  public static string ProcessusEtClasse(IntPtr h) { var c = new StringBuilder(128); GetClassName(h, c, 128); string p = "?"; try { p = Proprietaire(h); } catch { } return p + "/" + c; }
  // Points d'un rectangle de l'écran, relevés un sur quatre dans chaque sens ; et nombre de points qui diffèrent.
  public static int[] Points(int g, int h, int d, int b) {
    using (var img = new System.Drawing.Bitmap(d - g, b - h)) {
      using (var gr = System.Drawing.Graphics.FromImage(img)) gr.CopyFromScreen(g, h, 0, 0, img.Size);
      var bits = img.LockBits(new System.Drawing.Rectangle(0, 0, img.Width, img.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
      try {
        var tout = new int[bits.Stride / 4 * img.Height]; Marshal.Copy(bits.Scan0, tout, 0, tout.Length);
        var l = new System.Collections.Generic.List<int>();
        for (int y = 0; y < img.Height; y += 4) for (int x = 0; x < img.Width; x += 4) l.Add(tout[y * (bits.Stride / 4) + x]);
        return l.ToArray();
      } finally { img.UnlockBits(bits); }
    }
  }
  public static int Differents(int[] a, int[] b) { int n = 0; for (int i = 0; i < a.Length && i < b.Length; i++) if (a[i] != b[i]) n++; return n; }
  // Rang d'empilement (0 : tout devant) d'une fenêtre parmi les fenêtres visibles, et si elle est « toujours devant » ;
  // avec le rang de la première fenêtre du bureau (Progman ou WorkerW) : diagnostic d'une fenêtre passée derrière.
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string nom);
  [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
  [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
  public static string Empilement(IntPtr cible) {
    int rang = 0, rangCible = -1, rangBureau = -1;
    for (IntPtr h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = GetWindow(h, 2)) {
      if (!IsWindowVisible(h)) continue;
      if (h == cible) rangCible = rang;
      var c = new StringBuilder(64); GetClassName(h, c, 64);
      if (rangBureau < 0 && (c.ToString() == "Progman" || c.ToString() == "WorkerW")) rangBureau = rang;
      rang++;
    }
    long ex = (long)GetWindowLongPtr(cible, -20), st = (long)GetWindowLongPtr(cible, -16);
    return "rang " + rangCible + " sur " + rang + ", bureau au rang " + rangBureau + ((ex & 8) != 0 ? ", toujours devant" : ", plus toujours devant") + ((st & 0x08000000) != 0 ? ", désactivée" : "") + ((ex & 0x20) != 0 ? ", traversable" : "");
  }
  // Largeur de la capsule sur une ligne de l'écran, posée sur un fond clair : du premier au dernier point sombre à moins
  // de 400 px du point (x, y) (son contenu clair, texte ou égaliseur, n'y coupe rien ; son ombre sur fond blanc reste
  // claire) ; 0 s'il n'y en a aucun.
  public static int LargeurSombre(int x, int y) {
    int g = Math.Max(0, x - 400);
    using (var img = new System.Drawing.Bitmap(800, 1)) {
      using (var gr = System.Drawing.Graphics.FromImage(img)) gr.CopyFromScreen(g, y, 0, 0, img.Size);
      int a = -1, b = -1;
      for (int i = 0; i < 800; i++) { var c = img.GetPixel(i, 0); if (Math.Max(c.R, Math.Max(c.G, c.B)) < 70) { if (a < 0) a = i; b = i; } }
      return a < 0 ? 0 : b - a + 1;
    }
  }
  // Nombre de points d'un rectangle de l'écran proches (à 40 près) d'une couleur.
  public static int Couleurs(int g, int h, int d, int b, int r0, int g0, int b0) {
    using (var img = new System.Drawing.Bitmap(d - g, b - h)) {
      using (var gr = System.Drawing.Graphics.FromImage(img)) gr.CopyFromScreen(g, h, 0, 0, img.Size);
      int n = 0;
      for (int y = 0; y < img.Height; y++) for (int x = 0; x < img.Width; x++) { var c = img.GetPixel(x, y); if (Math.Abs(c.R - r0) < 40 && Math.Abs(c.G - g0) < 40 && Math.Abs(c.B - b0) < 40) n++; }
      return n;
    }
  }
  public static string Classe(IntPtr h) { var c = new StringBuilder(64); GetClassName(h, c, 64); return c.ToString(); }
  // Fenêtres de programmes ouvertes et non réduites, sans celles de Design ni le bureau. Une application en sommeil garde
  // une fenêtre « visible » que Windows voile : la rouvrir la montrerait.
  [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int LireVoile(IntPtr h, int a, out int v, int t);
  static bool Voilee(IntPtr h) { int v; return LireVoile(h, 14, out v, 4) == 0 && v != 0; }
  public static IntPtr[] Ouvertes() {
    var r = new System.Collections.Generic.List<IntPtr>();
    EnumWindows((h, l) => { var t = new StringBuilder(64); GetWindowText(h, t, 64); string c = Classe(h);
      if (IsWindowVisible(h) && !IsIconic(h) && !Voilee(h) && t.Length > 0 && c != "Design.Surface" && c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd") r.Add(h);
      return true; }, IntPtr.Zero);
    return r.ToArray();
  }
  // Vrai si un fil de ce processus tient la souris par la fenêtre du glisser-déposer de Windows : un glisser y est resté
  // en cours (vu : chaque passage de la souris sur le dock lui annonçait alors un dépôt).
  [StructLayout(LayoutKind.Sequential)] struct GTI { public int cbSize, flags; public IntPtr active, focus, capture, menu, taille, caret; public R rc; }
  [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint t, ref GTI g);
  delegate bool Rappel(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(Rappel f, IntPtr l);
  public static bool GlisserEnCours(int pid) {
    bool vu = false;
    EnumWindows((h, l) => { int p; uint t = GetWindowThreadProcessId(h, out p); if (p != pid) return true;
      var g = new GTI(); g.cbSize = Marshal.SizeOf(typeof(GTI));
      if (GetGUIThreadInfo(t, ref g) && g.capture != IntPtr.Zero) { var c = new StringBuilder(64); GetClassName(g.capture, c, 64); if (c.ToString() == "CLIPBRDWNDCLASS") vu = true; }
      return !vu; }, IntPtr.Zero);
    return vu;
  }
  // Parmi les fenêtres de ce titre (la barre et le dock ont chacun leur menu), la visible, sinon la première.
  public static IntPtr Visible(string titre) {
    IntPtr h = IntPtr.Zero, premiere = IntPtr.Zero;
    while ((h = FindWindowEx(IntPtr.Zero, h, "Design.Surface", titre)) != IntPtr.Zero) { if (IsWindowVisible(h)) return h; if (premiere == IntPtr.Zero) premiere = h; }
    return premiere;
  }
}
'@
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
// Appelle ITaskbarList3 comme une application ordinaire (progression, état, pastille de son bouton).
public static class TachesEssai {
  [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] class Liste { }
  [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ITaskbarList3 {
    [PreserveSig] int HrInit(); [PreserveSig] int AddTab(IntPtr h); [PreserveSig] int DeleteTab(IntPtr h); [PreserveSig] int ActivateTab(IntPtr h);
    [PreserveSig] int SetActiveAlt(IntPtr h); [PreserveSig] int MarkFullscreenWindow(IntPtr h, [MarshalAs(UnmanagedType.Bool)] bool f);
    [PreserveSig] int SetProgressValue(IntPtr h, ulong fait, ulong total); [PreserveSig] int SetProgressState(IntPtr h, int etat);
    [PreserveSig] int RegisterTab(IntPtr t, IntPtr m); [PreserveSig] int UnregisterTab(IntPtr t); [PreserveSig] int SetTabOrder(IntPtr t, IntPtr a);
    [PreserveSig] int SetTabActive(IntPtr t, IntPtr m, int r); [PreserveSig] int ThumbBarAddButtons(IntPtr h, uint n, IntPtr b);
    [PreserveSig] int ThumbBarUpdateButtons(IntPtr h, uint n, IntPtr b); [PreserveSig] int ThumbBarSetImageList(IntPtr h, IntPtr l);
    [PreserveSig] int SetOverlayIcon(IntPtr h, IntPtr icone, [MarshalAs(UnmanagedType.LPWStr)] string description);
  }
  static ITaskbarList3 l;
  static ITaskbarList3 L() { if (l == null) { l = (ITaskbarList3)new Liste(); l.HrInit(); } return l; }
  public static int Progression(IntPtr h, int pourcent) { return L().SetProgressValue(h, (ulong)pourcent, 100); }
  public static int Etat(IntPtr h, int etat) { return L().SetProgressState(h, etat); }
  public static int Pastille(IntPtr h, IntPtr icone) { return L().SetOverlayIcon(h, icone, "essai"); }
}
'@
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
// Lecture et écriture directes du volume de la sortie par défaut, sans passer par le programme essayé.
public static class SonSysteme {
  [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class E { }
  [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IE { int A(int f, int s, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int f, int r, out ID d); }
  [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ID { [PreserveSig] int Activate(ref Guid i, int c, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
  [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IV { int a(IntPtr x); int b(IntPtr x); int c(out int n); int d(float x, ref Guid g);
    [PreserveSig] int SetMasterVolumeLevelScalar(float n, ref Guid g); int f(out float x); [PreserveSig] int GetMasterVolumeLevelScalar(out float n);
    int h(int c, float x, ref Guid g); int i(int c, float x, ref Guid g); int j(int c, out float x); int k(int c, out float x);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
  public static bool Disponible() { return V() != null; }
  // Flux 0 : sortie par défaut ; 1 : micro par défaut (enregistrement), rôle console.
  static IV V() { return V(0); }
  static IV V(int flux) { ID d; if (((IE)new E()).GetDefaultAudioEndpoint(flux, 0, out d) != 0 || d == null) return null; object o; Guid i = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A"); d.Activate(ref i, 0x17, IntPtr.Zero, out o); return (IV)o; }
  // Micro par défaut, lu sans passer par le programme : -1 aucun, 0 actif, 1 coupé.
  public static int MicroMuet() { var v = V(1); if (v == null) return -1; bool m; v.GetMute(out m); return m ? 1 : 0; }
  public static void RendreMicro(int etat) { if (etat < 0) return; var v = V(1); if (v == null) return; Guid g = Guid.Empty; v.SetMute(etat == 1, ref g); }
  public static float Niveau() { float n; V().GetMasterVolumeLevelScalar(out n); return n; }
  public static bool Muet() { bool m; V().GetMute(out m); return m; }
  public static void Rendre(float n, bool m) { Guid g = Guid.Empty; var v = V(); v.SetMasterVolumeLevelScalar(n, ref g); v.SetMute(m, ref g); }
}
'@

$script:echecs = 0; $script:reussis = 0; $script:nonJuges = 0; $script:enfantsEssai = @()
function Verifier($condition, [string]$quoi) { [W]::Surveiller(); if ($condition -is [array]) { throw "Verifier : condition à plusieurs valeurs : $quoi" }; $condition = [bool]$condition;
  # Affiché et non rendu, pour ne pas se mêler à la valeur de la fonction appelante.
  if ($condition) { $script:reussis++ } else {
    ExigerEcran; $script:echecs++; Write-Host "ÉCHEC : $quoi"
    if (-not $script:sectionEnEchec) { $script:sectionEnEchec = $script:sectionEnCours; Write-Host "Section en échec : $script:sectionEnCours" }
    if ($ArretAuPremierEchec) { throw "Arrêt au premier échec : $quoi" }
  }
}
function Attendre([scriptblock]$condition, [int]$ms = 3000) {
  $fin = (Get-Date).AddMilliseconds($ms)
  while ((Get-Date) -lt $fin) { if (& $condition) { return $true }; Start-Sleep -Milliseconds 50 }
  return [bool](& $condition)
}
function Fenetre([string]$titre) { [W]::Visible($titre) }
# Vérifie que la cible est sous le point visé avant un geste. Couverte par une autre application, le cas est
# « non jugé » (code 3) ; absente pour une autre raison, c'est un échec.
function Viser([int]$x, [int]$y, [IntPtr]$cible, [string]$quoi, [string]$detail = '') {
  if ([W]::RacineSous($x, $y) -eq $cible) { return $true }
  $gene = FenetreEtrangere $x $y $cible $script:enfantsEssai
  if ($gene) { Write-Host "Non jugé : section $script:sectionEnCours, « $quoi » : $gene couvre la cible en ($x,$y), hors de l'essai ; la fermer, puis rejouer."; $script:nonJuges++ }
  else { Verifier $false "$quoi : « $([W]::Titre($cible)) » est sous la souris en ($x,$y) ($([W]::Sous($x, $y))$(if ($detail) { ' ; ' + $detail }))" }
  $false
}
# Au repos, la fenêtre des icônes couvre le fond et descend jusqu'au bord de l'écran.
$basEcran = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Bottom
function DockSurFond([string]$icones, [string]$fond) {
  $i = @($icones.Split(',') | ForEach-Object { [int]$_ }); $f = @($fond.Split(',') | ForEach-Object { [int]$_ })
  $i[0] -eq $f[0] -and $i[1] -eq $f[1] -and $i[2] -eq $f[2] -and $i[3] -eq [math]::Max($f[3], $basEcran)
}
# Applications du dock, d'après la dernière disposition notée au journal.
function ApplicationsDuDock {
  $l = DernierDe $journal 'Dock : disposition'
  if ($l) { $l.Line -split ' \| ' | Where-Object { $_ -match '^(.+) \d+-\d+ \d+$' } | ForEach-Object { $_ -replace ' \d+-\d+ \d+$', '' } }
}
# Applications entrées dans le dock depuis le dernier repos sans que l'essai les ait lancées. La disposition se
# note une fois le dock posé : on lui laisse deux secondes.
$script:dockAuRepos = $null
function IntrusDuDock {
  if ($null -eq $script:dockAuRepos) { return }
  $lancees = 'essai|Microsoft\.Paint|mspaint|Windows\.Photos|powershell|charmap|WindowsTerminal|Windows\.Explorer|\\Design\\'
  $fin = (Get-Date).AddMilliseconds(2000)
  do {
    $neuves = @(ApplicationsDuDock | Where-Object { $script:dockAuRepos -notcontains $_ -and $_ -notmatch $lancees } | ForEach-Object { Split-Path $_ -Leaf })
    if ($neuves.Count) { return $neuves }
    Start-Sleep -Milliseconds 150
  } while ((Get-Date) -lt $fin)
}
# Place du dock au repos. Il glisse pendant 450 ms quand son contenu change : on attend deux lectures
# identiques à 150 ms d'écart.
function FondAuRepos {
  # On écarte d'abord la souris, qui garderait le dock agrandi. En masquage automatique, au contraire, on la
  # pose au bord de l'écran, sinon le dock se cacherait. Au bout de 3 s sans repos, l'essai échoue.
  $d = Fenetre 'Design.Dock'; $f = Fenetre 'Design.DockFond'
  $p = [System.Windows.Forms.Cursor]::Position; $rf = ([W]::Rect($f)).Split(',') | ForEach-Object { [int]$_ }
  $auto = (LignesDe $reglages) -contains 'dock.masquage=1'
  if ($p.Y -ge $rf[1] - 200) {
    if ($auto) { [W]::Aller([int](($rf[0] + $rf[2]) / 2), 1079) } else { [W]::Aller(960, 600) }
  }
  $fin = (Get-Date).AddMilliseconds(3000)
  do {
    $a = [W]::Rect($f); $ia = [W]::Rect($d); Start-Sleep -Milliseconds 150; $b = [W]::Rect($f); $ib = [W]::Rect($d)
    $repos = $a -eq $b -and $ia -eq $ib -and ($auto -or (DockSurFond $ib $b))
  } while (-not $repos -and (Get-Date) -lt $fin)
  if (-not $repos) {
    $intrus = @(IntrusDuDock)
    if ($intrus.Count) { Write-Host "Non jugé : section $script:sectionEnCours, « le dock revient au repos avant la visée » : $($intrus -join ', ') vient d'entrer dans le dock, hors de l'essai ; la fermer, puis rejouer."; $script:nonJuges++ }
    else { Verifier $false "le dock revient au repos avant la visée (fond $b, icônes $ib)" }
  } else { $script:dockAuRepos = @(ApplicationsDuDock) }
  $b.Split(',') | ForEach-Object { [int]$_ }
}
# Case d'un élément (gauche, droite, milieu), d'après la dernière disposition notée au journal.
function CaseDe([string]$id) {
  FondAuRepos | Out-Null   # la disposition n'est notée qu'au repos : la dernière ligne est la bonne
  $l = (DernierDe $journal 'Dock : disposition').Line
  foreach ($p in ($l -split ' \| ')) { if ($p -match '^(.+) (\d+)-(\d+) (\d+)$' -and $Matches[1] -eq $id) { return [pscustomobject]@{ G = [int]$Matches[2]; D = [int]$Matches[3]; M = [int](([int]$Matches[2] + [int]$Matches[3]) / 2) } } }
}
# Glisse un document de l'Explorateur vers le dock. $viser rend le x visé, relu à chaque essai ; $vide : une
# case doit s'ouvrir ; $pendant : contrôle avant le lâcher. Si une application s'ouvre ou se ferme pendant le
# geste, le dock se recentre et la cible bouge : la largeur du fond le révèle, le document revient à sa place
# et on recommence une fois.
function DeposerSurDock([int]$x0, [int]$y0, [scriptblock]$viser, [bool]$vide, [scriptblock]$pendant) {
  for ($k = 1; $k -le 2; $k++) {
    $r0 = FondAuRepos; $ym0 = [int](($r0[1] + $r0[3]) / 2); $x1 = & $viser
    $l = (DernierDe $journal 'Dock : disposition').Line
    if ($null -eq $x1 -or $l -notmatch ' (\d+)-(\d+)') { Verifier $false "lâcher sur le dock : cible lue dans la disposition (x $x1)"; return $false }
    # Case vide, plus le séparateur s'il n'était pas déjà là.
    $lc = [int]$Matches[2] - [int]$Matches[1]
    $attendu = ($r0[2] - $r0[0]) + $(if ($vide) { $lc + $(if ($l -match 'séparateur \d+') { 0 } else { [math]::Round(13 * $lc / 48) }) } else { 0 })
    [W]::Prendre($x0, $y0, $x1, $ym0)
    $fin = (Get-Date).AddMilliseconds(1500)
    do { $a = [W]::Rect($fondDock); Start-Sleep -Milliseconds 150; $b = [W]::Rect($fondDock) } while ($a -ne $b -and (Get-Date) -lt $fin)
    $f = $b.Split(',') | ForEach-Object { [int]$_ }
    if ($f[2] - $f[0] -eq $attendu) { if ($pendant) { & $pendant }; [W]::Lacher(); return $true }
    [W]::Deplacer($x1, $ym0, $x0, $y0); [W]::Lacher()
    Write-Host "Geste refait : le dock a changé pendant le glisser (fond $($r0 -join ',') au repos, $b tenu, largeur attendue $attendu)"
  }
  Verifier $false 'lâcher sur le dock : le dock a changé pendant deux gestes de suite'
  $false
}
# Point où lâcher une icône pour la ranger à côté d'une autre. Le dock se recentre sans l'icône glissée, ce
# qui décale les cases d'une demi-case.
function PointDeDepot($glisse, $cible, [bool]$apres) {
  $c = $cible.D - $cible.G
  $m = $cible.M + $(if ($cible.G -lt $glisse.G) { $c / 2 } else { -$c / 2 })
  [int]($m + $(if ($apres) { $c / 4 } else { -$c / 4 }))
}
# Épingles enregistrées, avec la ligne « | » qui sépare les deux sections.
# Design enregistre en arrière-plan : le fichier peut être tenu, ou absent, le temps du remplacement.
function LignesDe([string]$f) { for ($i = 0; ; $i++) { try { return @(Get-Content $f -Encoding UTF8 -ErrorAction Stop) } catch { if ($i -ge 40) { throw }; Start-Sleep -Milliseconds 25 } } }
function Ordre { LignesDe $epingles }
# Montre la fenêtre d'essai et clique dedans, si elle est bien sous le curseur. Elle doit alors passer au
# premier plan.
function MettreDevant($f, [string]$quoi) {
  $f.Show(); [System.Windows.Forms.Application]::DoEvents()
  [W]::Aller(960, 540); [System.Windows.Forms.Application]::DoEvents()
  if ([W]::RacineSous(960, 540) -eq $f.Handle) { [W]::Clic(960, 540) } else { Write-Host "Fenêtre $quoi pas sous le curseur : aucun clic ($([W]::ProcessusEtClasse([W]::RacineSous(960, 540))) $([W]::Rect([W]::RacineSous(960, 540))))" }
  for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Milliseconds 50; [System.Windows.Forms.Application]::DoEvents() }
  Verifier (Attendre { [W]::GetForegroundWindow() -eq $f.Handle } 2000) "la fenêtre $quoi a le premier plan (sinon : $([W]::Proprietaire([W]::GetForegroundWindow())))"
  $f
}
# Plein écran comme un jeu ou une vidéo : sans bordure, sur tout l'écran.
function OuvrirPleinEcran() {
  $f = New-Object System.Windows.Forms.Form
  $f.FormBorderStyle = 'None'; $f.StartPosition = 'Manual'; $f.Bounds = [System.Drawing.Rectangle]::new(0, 0, 1920, 1080)
  $f.BackColor = 'Black'; $f.TopMost = $true
  MettreDevant $f 'plein écran'
}
# Fenêtre agrandie sans barre de titre, à cadre redimensionnable : Windows l'étend à tout l'écran, mais ce
# n'est pas un plein écran.
function OuvrirAgrandieSansTitre() {
  $f = New-Object System.Windows.Forms.Form
  $f.FormBorderStyle = 'Sizable'; $f.ControlBox = $false; $f.Text = ''; $f.BackColor = 'DimGray'
  $f.WindowState = 'Maximized'; $f.TopMost = $true
  MettreDevant $f 'agrandie sans titre'
}
function Lancer() { Start-Process -FilePath $Exe | Out-Null; Attendre { (Fenetre 'Design.Barre') -ne [IntPtr]::Zero -and [W]::IsWindowVisible((Fenetre 'Design.Barre')) } 8000 | Out-Null }
function Quitter() { Start-Process -FilePath $Exe -ArgumentList '/quitter' -Wait | Out-Null }

if (Get-Process Design -ErrorAction SilentlyContinue) { throw 'Design tourne déjà : arrêtez-le avant l''essai.' }
# Une fenêtre « toujours au-dessus » au centre de l'écran prendrait tous les clics de l'essai : mieux vaut
# s'arrêter tout de suite.
Add-Type -Name Dessus -Namespace Ecran -MemberDefinition '[DllImport("user32.dll")] public static extern long GetWindowLongPtr(IntPtr h, int i);'
$auCentre = [W]::RacineSous(960, 540)
if (([Ecran.Dessus]::GetWindowLongPtr($auCentre, -20) -band 8) -ne 0) { "Non jugé : sous le centre de l'écran, « $([W]::ProcessusEtClasse($auCentre)) » reste au-dessus de tout ; la fermer ou lui retirer « toujours au-dessus », puis rejouer."; exit 3 }
[W]::SetProcessDPIAware() | Out-Null
$curseur = New-Object System.Drawing.Point; [W]::GetCursorPos([ref]$curseur) | Out-Null
# Volume lu directement dans Windows. Sans sortie audio, il n'y a pas de volume : la barre doit le montrer, et
# la molette n'est pas jugée.
$sonDispo = [SonSysteme]::Disponible()
$sonOrigine = if ($sonDispo) { @{ Niveau = [SonSysteme]::Niveau(); Muet = [SonSysteme]::Muet() } } else { $null }
if ($sonDispo) { "Son : $([math]::Round($sonOrigine.Niveau * 100)) %, coupé : $($sonOrigine.Muet)" } else { 'Son : aucune sortie audio dans Windows' }
# Réglages et épingles, gardés avant tout changement.
$reglages = Join-Path (Split-Path -Parent $Exe) 'donnees\reglages.txt'
. (Join-Path $PSScriptRoot 'reglages_gardes.ps1'); GarderReglages (Split-Path -Parent $reglages)
$reglagesOrigine = if (Test-Path $reglages) { [IO.File]::ReadAllText($reglages) } else { $null }
$PHOTOS = 'Microsoft.Windows.Photos_8wekyb3d8bbwe!App'; $TERMINAL = 'Microsoft.WindowsTerminal_8wekyb3d8bbwe!App'; $PAINT = 'Microsoft.Paint_8wekyb3d8bbwe!App'
$epingles = Join-Path (Split-Path -Parent $Exe) 'donnees\dock.txt'
$epinglesOrigine = if (Test-Path $epingles) { [IO.File]::ReadAllText($epingles) } else { $null }
$debutEssai = Get-Date
$photosAvant = @(Get-Process Photos -ErrorAction SilentlyContinue).Count
$paintAvant = @(Get-Process mspaint -ErrorAction SilentlyContinue).Count
# Sections : chacune est datée, et la première en échec est nommée pour que le banc de mutants commence par
# elle. Les fonctions définies dans les sections sont chargées d'avance, pour qu'une section sautée n'en prive
# pas les suivantes.
$arbre = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$null, [ref]$null)
foreach ($f in $arbre.FindAll({ param($a) $a -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $false)) { . ([scriptblock]::Create($f.Extent.Text)) }
# Même chose pour les types C# déclarés dans les sections.
foreach ($c in $arbre.FindAll({ param($a) $a -is [System.Management.Automation.Language.CommandAst] -and $a.GetCommandName() -eq 'Add-Type' }, $false)) {
  if (-not $c.Find({ param($a) $a -is [System.Management.Automation.Language.VariableExpressionAst] }, $true)) { . ([scriptblock]::Create($c.Extent.Text)) }
}
$prealables = @{ '6' = @('4'); '6 bis' = @('4', '6'); '10' = @('9'); '11' = @('9'); '11 bis' = @('9', '11'); '11 ter' = @('4')
  '11 quater' = @('4'); '11 quater bis' = @('4', '11 quater'); '11 quinquies' = @('4', '6', '6 bis') }
$connues = @(Select-String -Path $PSCommandPath -Pattern "^if \(Section '([^']+)'\) \{" | ForEach-Object { $_.Matches[0].Groups[1].Value })
$jouees = $null
if ($Sections) {
  $jouees = @{ '1' = $true }
  foreach ($s in @($Sections | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })) {
    if ($connues -notcontains $s) { Write-Host "Section inconnue : $s (connues : $($connues -join ', '))"; exit 2 }
    $jouees[$s] = $true; foreach ($q in @($prealables[$s])) { if ($q) { $jouees[$q] = $true } }
  }
}
$script:sectionEnCours = $null; $script:sectionEnEchec = $null; $debutSections = Get-Date
function Section([string]$n) {
  if ($jouees -and -not $jouees.ContainsKey($n)) { return $false }
  $script:sectionEnCours = $n
  Write-Host ('Section {0} : {1:N1} s' -f $n, ((Get-Date) - $debutSections).TotalSeconds)
  return $true
}
$script:fenetresOuvertes = @(); $script:dossiersCrees = @()
try {
# L'essai part du dock sans masquage automatique.
$lignes = @(); if ($reglagesOrigine) { $lignes = @($reglagesOrigine -split "`r?`n" | Where-Object { $_ -and $_ -notmatch '^(dock\.masquage|ile\.redemarrage)=' }) }
New-Item -ItemType Directory -Force (Split-Path -Parent $reglages) | Out-Null
[IO.File]::WriteAllLines($reglages, [string[]]($lignes + 'dock.masquage=0' + 'ile.redemarrage=0'))   # une mise à jour en attente occuperait l'île
# Applications empaquetées, épinglées le temps de l'essai. Photos et Paint ouvrent les images, Terminal non.
$gardees = @(); if ($epinglesOrigine) { $gardees = @($epinglesOrigine -split "`r?`n" | Where-Object { $_ -and $_ -ne $PHOTOS -and $_ -ne $TERMINAL -and $_ -ne $PAINT }) }
[IO.File]::WriteAllLines($epingles, [string[]]($gardees + $PAINT + $TERMINAL + $PHOTOS))
# Dernier état du son noté par la barre, éventuellement depuis une marque du journal (lignes_journal.ps1).
function Marque { @(LignesDe $journal).Count }
function DernierEtat([int]$Depuis = 0) { $e = if ($Depuis -gt 0) { @(LignesDepuis $journal $Depuis | Select-String -Pattern 'État : son (\d+) %( coupé)?') | Select-Object -Last 1 } else { DernierDe $journal 'État : son (\d+) %( coupé)?' }; if ($e) { [pscustomobject]@{ Niveau = [int]$e.Matches[0].Groups[1].Value; Coupe = $e.Matches[0].Groups[2].Success } } }
$origine = @{ etat = [W]::Etat(); zone = [W]::Zone() }
"Origine : réglage $($origine.etat), zone de travail $($origine.zone)"
# Fenêtre cachée qui compte les « TaskbarCreated » reçus, comme une application qui a une icône : c'est la
# preuve, hors du journal, que la zone redemande bien les icônes.
Add-Type @'
using System; using System.Runtime.InteropServices; using System.Threading;
public static class EcouteBarre {
  delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CLASSE { public uint style; public Proc proc; public int a, b; public IntPtr inst, icone, curseur, fond; public string menu, nom; }
  [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref CLASSE c);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string c, string t, uint s, int x, int y, int l, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr a);
  [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern int GetMessageW(out MSG m, IntPtr h, uint a, uint b);
  [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG m);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s);
  [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandleW(IntPtr nom);
  static Proc proc; static uint avis; static int recus; static readonly ManualResetEvent prete = new ManualResetEvent(false);
  public static int Recus { get { return Thread.VolatileRead(ref recus); } }
  public static bool Demarrer() {
    if (proc != null) return prete.WaitOne(2000);
    avis = RegisterWindowMessageW("TaskbarCreated");
    proc = delegate(IntPtr h, uint m, IntPtr w, IntPtr l) { if (m == avis) Interlocked.Increment(ref recus); return DefWindowProcW(h, m, w, l); };
    var t = new Thread(delegate() {
      var c = new CLASSE { proc = proc, inst = GetModuleHandleW(IntPtr.Zero), nom = "Essai.EcouteBarre" };
      RegisterClassW(ref c);
      IntPtr f = CreateWindowExW(0x80, "Essai.EcouteBarre", "", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, c.inst, IntPtr.Zero);
      if (f == IntPtr.Zero) return;
      prete.Set();
      MSG msg; while (GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0) DispatchMessageW(ref msg);
    });
    t.IsBackground = true; t.Start();
    return prete.WaitOne(2000);
  }
}
'@
Verifier ([EcouteBarre]::Demarrer()) 'témoin des avis « TaskbarCreated » en place'

if (Section '1') {
# 1. Lancement : place réservée, barre de Windows masquée, zone de notification prise.
$debutJournal = if (Test-Path $journal) { (LignesDe $journal).Count } else { 0 }
# Pendant les premières secondes, on note quelle barre les applications trouvent en premier. Une fois les
# icônes redemandées, ce doit être la nôtre. On attend jusqu'à 1,5 s après cette demande, 8 s au plus.
$avisAvant = [EcouteBarre]::Recus
$t0 = Get-Date; Start-Process -FilePath $Exe | Out-Null
$annonce = -1; $ecartsApres = 0; $tailleJournal = -1; $finObservation = 8000
# Plus longue perte de la première place. Chaque demande de place nous écarte un instant ; un retour tardif,
# 300 ms, voudrait dire que seule la redemande des icônes nous a remis devant.
$enTete = $false; $debutTrou = $null; $plusLongTrou = 0
while (((Get-Date) - $t0).TotalMilliseconds -lt $finObservation) {
  if ($annonce -ge 0) { $finObservation = [math]::Max(3000, $annonce + 1500) }
  $q = [W]::Proprietaire([W]::FindWindow('Shell_TrayWnd', $null))
  if ($q -eq 'Design') { if ($debutTrou) { $plusLongTrou = [math]::Max($plusLongTrou, [int]((Get-Date) - $debutTrou).TotalMilliseconds); $debutTrou = $null }; $enTete = $true }
  elseif ($enTete -and -not $debutTrou) { $debutTrou = Get-Date }
  if ($annonce -lt 0 -and (Test-Path $journal) -and (Get-Item $journal).Length -ne $tailleJournal) {
    $tailleJournal = (Get-Item $journal).Length
    if (LignesDepuis $journal $debutJournal | Select-String 'Zone de notification : icônes redemandées' -Quiet) { $annonce = [int]((Get-Date) - $t0).TotalMilliseconds }
  }
  elseif ($annonce -ge 0 -and $q -ne 'Design') { $ecartsApres++ }
  Start-Sleep -Milliseconds 10
}
Attendre { (Fenetre 'Design.Barre') -ne [IntPtr]::Zero -and [W]::IsWindowVisible((Fenetre 'Design.Barre')) } 8000 | Out-Null
$barre = Fenetre 'Design.Barre'
Verifier ($barre -ne [IntPtr]::Zero) 'la barre existe'
Verifier ([W]::Rect($barre) -eq '0,0,1920,30') "la barre occupe le haut de l'écran ($([W]::Rect($barre)))"
# Dock : hauteur = case + 2 marges ; bande réservée = hauteur + 2 écarts de 6.
$case = 48
if (Test-Path $reglages) { $l = LignesDe $reglages | Select-String -Pattern '^dock\.taille=(\d+)' | Select-Object -First 1; if ($l) { $case = [int]$l.Matches[0].Groups[1].Value } }
$hauteurDock = $case + 2 * [math]::Round(5 * $case / 48); $bas = 1080 - ($hauteurDock + 12)
Verifier (Attendre { [W]::Zone() -eq "0,30,1920,$bas" }) "zone de travail entre la barre et le dock ($([W]::Zone()), attendu 0,30,1920,$bas)"
$dock = Fenetre 'Design.Dock'
Verifier ($dock -ne [IntPtr]::Zero -and [W]::IsWindowVisible($dock)) 'le dock est affiché'
# La fenêtre des icônes couvre exactement le fond au repos.
$fondDock = Fenetre 'Design.DockFond'
# La souris a pu rester sur le dock : on lit au repos.
$r = FondAuRepos
Verifier ($fondDock -ne [IntPtr]::Zero -and (DockSurFond ([W]::Rect($dock)) ([W]::Rect($fondDock)))) "au repos, les icônes couvrent le fond jusqu'au bord de l'écran ($([W]::Rect($dock)) / $([W]::Rect($fondDock)))"
Verifier ($r[3] -eq 1074 -and ($r[3] - $r[1]) -eq $hauteurDock) "le dock est en bas, à 6 px du bord, à sa hauteur ($([W]::Rect($fondDock)))"
Verifier ([math]::Abs(($r[0] + $r[2]) - 1920) -le 1) "le dock est centré ($([W]::Rect($fondDock)))"
$explo = [W]::Explorateur()
Verifier (Attendre { -not [W]::IsWindowVisible($explo) } 2000) 'barre de Windows cachée'
# Une fois les demandes de place calmées, la zone redemande les icônes et reste la première.
Verifier ($annonce -ge 0) "démarrage calmé : la zone redemande les icônes (à $annonce ms)"
Verifier (Attendre { [EcouteBarre]::Recus -gt $avisAvant } 2000) "démarrage calmé : une fenêtre d'application reçoit l'avis « TaskbarCreated » ($([EcouteBarre]::Recus - $avisAvant))"
Verifier ($ecartsApres -eq 0) "après la demande d'icônes, notre zone reste la première ($ecartsApres relevés contraires)"
if ($debutTrou) { $plusLongTrou = [math]::Max($plusLongTrou, [int]((Get-Date) - $debutTrou).TotalMilliseconds) }
Verifier ($enTete -and $plusLongTrou -le 150) "au démarrage, chaque demande de place rend la tête à la zone aussitôt (plus longue absence : $plusLongTrou ms)"
# Une lecture peut tomber pendant les 50 ms où une demande de place nous écarte : on accepte 500 ms.
Verifier (Attendre { [W]::Proprietaire([W]::FindWindow('Shell_TrayWnd', $null)) -eq 'Design' } 500) "les applications trouvent notre zone de notification (première : $([W]::Proprietaire([W]::FindWindow('Shell_TrayWnd', $null))))"
# Un avis « position changée » envoyé au dock ne change pas sa place : la zone doit garder la tête sans
# redemander les icônes.
$avisPlace = [W]::RegisterWindowMessage('Design.BarreReservee')
[W]::PostMessage((Fenetre 'Design.Dock'), $avisPlace, [IntPtr]1, [IntPtr]::Zero) | Out-Null
$tq = Get-Date; $absent = $null; $plusLongue = 0
while (((Get-Date) - $tq).TotalMilliseconds -lt 1500) {
  if ([W]::Proprietaire([W]::FindWindow('Shell_TrayWnd', $null)) -eq 'Design') { if ($absent) { $plusLongue = [math]::Max($plusLongue, [int]((Get-Date) - $absent).TotalMilliseconds); $absent = $null } }
  elseif (-not $absent) { $absent = Get-Date }
  Start-Sleep -Milliseconds 10
}
if ($absent) { $plusLongue = [math]::Max($plusLongue, [int]((Get-Date) - $absent).TotalMilliseconds) }
Verifier ($plusLongue -le 150) "question de place seule : la zone garde la tête (plus longue absence sur 1,5 s : $plusLongue ms)"

}
if (Section '2') {
# 2. La barre de Windows, remontrée de force, est recachée aussitôt. Cela ne doit pas redemander les icônes :
# l'Explorateur la remontrerait, et on tournerait en boucle.
$nAvant = (LignesDe $journal).Count; $avisAvant = [EcouteBarre]::Recus
[W]::ShowWindow($explo, 8) | Out-Null
Verifier (Attendre { -not [W]::IsWindowVisible($explo) } 1000) 'barre de Windows recachée après réapparition'
Start-Sleep -Milliseconds 1500
$annonces = @(LignesDepuis $journal $nAvant | Select-String 'Zone de notification : icônes redemandées').Count
Verifier ($annonces -eq 0 -and [EcouteBarre]::Recus -eq $avisAvant) "barre de Windows recachée : aucune demande d'icônes en retour ($annonces au journal, $([EcouteBarre]::Recus - $avisAvant) avis reçus)"

}
if (Section '3') {
# 3. Menu système : un clic l'ouvre, Échap le ferme.
[W]::Cliquer($barre, 25, 15)
Verifier (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Menu')) }) 'le menu système s''ouvre au clic'
[W]::PostMessage((Fenetre 'Design.Menu'), 0x100, [IntPtr]0x1B, [IntPtr]::Zero) | Out-Null
Verifier (Attendre { -not [W]::IsWindowVisible((Fenetre 'Design.Menu')) }) 'Échap ferme le menu'

}
if (Section '4') {
# 4. Zone de notification : le panneau montre les icônes des applications.
$ligne = DernierDe $journal 'Disposition : .*notification (\d+)-(\d+)'
Verifier ($null -ne $ligne) 'la disposition de la barre est connue'
if ($ligne) {
  $x = ([int]$ligne.Matches[0].Groups[1].Value + [int]$ligne.Matches[0].Groups[2].Value) / 2
  [W]::Cliquer($barre, [int]$x, 15)
  Verifier (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Notifications')) }) 'le panneau des icônes s''ouvre'
  $n = DernierDe $journal 'Notifications : (\d+) icône'
  Verifier ($n -and [int]$n.Matches[0].Groups[1].Value -ge 1) "les applications ont renvoyé leurs icônes ($($n.Matches[0].Groups[1].Value))"
  [W]::PostMessage((Fenetre 'Design.Notifications'), 0x100, [IntPtr]0x1B, [IntPtr]::Zero) | Out-Null
}

}
if (Section '5') {
# 5. Plein écran : la barre s'efface, puis revient.
$f = OuvrirPleinEcran
Verifier (Attendre { -not [W]::IsWindowVisible($barre) } 2000) "la barre s'efface devant un plein écran (premier plan : $([W]::Proprietaire([W]::GetForegroundWindow())) $([W]::Rect([W]::GetForegroundWindow())), fenêtre d'essai $([W]::Rect($f.Handle)))"
Verifier (Attendre { -not [W]::IsWindowVisible($dock) } 2000) 'le dock s''efface devant un plein écran'
$f.Close(); $f.Dispose(); [System.Windows.Forms.Application]::DoEvents()
Verifier (Attendre { [W]::IsWindowVisible($barre) } 2000) 'la barre revient après le plein écran'
Verifier (Attendre { [W]::IsWindowVisible($dock) } 2000) 'le dock revient après le plein écran'
}
if (Section '5 bis') {
# 5 bis. Fenêtre agrandie sans barre de titre : la barre et le dock restent. On vérifie d'abord que la fenêtre
# d'essai est bien dans ce cas.
$lignesAvant = (LignesDe $journal).Count
$f = OuvrirAgrandieSansTitre
$st = [W]::Style($f.Handle); $rf = [W]::Rect($f.Handle)
Verifier ([W]::IsZoomed($f.Handle) -and ($st -band 0x40000) -ne 0 -and ($st -band 0xC00000) -ne 0xC00000) "condition créée : agrandie, cadre redimensionnable, sans barre de titre (style $('{0:X8}' -f $st))"
$rx = $rf -split ','; Verifier ([int]$rx[0] -le 0 -and [int]$rx[1] -le 0 -and [int]$rx[2] -ge 1920 -and [int]$rx[3] -ge 1080) "condition créée : Windows l'étend à tout l'écran ($rf)"
# On ne juge que pendant que la fenêtre d'essai est au premier plan.
$devant = 0; $barreCachee = 0; $dockCache = 0
for ($i = 0; $i -lt 30; $i++) {
  Start-Sleep -Milliseconds 50; [System.Windows.Forms.Application]::DoEvents()
  if ([W]::GetForegroundWindow() -eq $f.Handle) { $devant++; if (-not [W]::IsWindowVisible($barre)) { $barreCachee++ }; if (-not [W]::IsWindowVisible($dock)) { $dockCache++ } }
}
Verifier ($devant -ge 10) "fenêtre agrandie sans titre au premier plan pendant le verdict ($devant échantillons sur 30)"
Verifier ($barreCachee -eq 0) "la barre reste devant une fenêtre agrandie sans barre de titre (cachée $barreCachee fois sur $devant)"
Verifier ($dockCache -eq 0) "le dock reste devant une fenêtre agrandie sans barre de titre (caché $dockCache fois sur $devant)"
$nouvelles = @(LignesDepuis $journal $lignesAvant)
Verifier (-not ($nouvelles -match 'Plein écran : oui')) "aucun plein écran jugé pour la fenêtre agrandie ($(@($nouvelles -match 'Plein écran') -join ' / '))"
$f.Close(); $f.Dispose(); [System.Windows.Forms.Application]::DoEvents()

}
if (Section '6') {
# 6. Outils de la barre : le clic droit ouvre leur menu ; la molette et le clic du milieu agissent sur le
# volume.
$outils = @{}
if ($ligne) { foreach ($m in [regex]::Matches($ligne.Line, ' (\w+) (\d+)-(\d+)')) { $outils[$m.Groups[1].Value] = ([int]$m.Groups[2].Value + [int]$m.Groups[3].Value) / 2 } }
# Liste exacte des outils.
$composition = @($outils.Keys | Sort-Object) -join ' '
Verifier ($composition -eq 'notification rechercher reglages reseau volume') "outils de la barre : notification, réseau, volume, réglages, rechercher, rien d'autre ($composition)"
$menuBarre = [IntPtr]::Zero
foreach ($cle in @($outils.Keys | Where-Object { $_ -ne 'notification' } | Sort-Object)) {
  [W]::ClicDroit([int]$outils[$cle], 15)
  Verifier (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Menu')) } 2000) "clic droit sur « $cle » : son menu s'ouvre"
  $menuBarre = Fenetre 'Design.Menu'
  [W]::PostMessage($menuBarre, 0x100, [IntPtr]0x1B, [IntPtr]::Zero) | Out-Null
  Attendre { -not [W]::IsWindowVisible($menuBarre) } 1000 | Out-Null
}
# Le dernier menu ouvert est celui du volume, dont la première ligne coupe le son. Refermé, il ne doit plus
# réagir au clavier.
$lignesAvant = (LignesDe $journal).Count
[W]::PostMessage($menuBarre, 0x100, [IntPtr]0x28, [IntPtr]::Zero) | Out-Null
[W]::PostMessage($menuBarre, 0x100, [IntPtr]0x0D, [IntPtr]::Zero) | Out-Null
Start-Sleep -Milliseconds 600
Verifier ((-not $sonDispo -or [SonSysteme]::Muet() -eq $sonOrigine.Muet) -and -not (LignesDepuis $journal $lignesAvant | Select-String 'État : son')) 'un menu refermé n''agit plus (son intact)'
# La sortie audio peut changer pendant l'essai : on compare la barre et Windows au même moment.
function SonVuParWindows() { if ([SonSysteme]::Disponible()) { '{0} %{1}' -f [math]::Round([SonSysteme]::Niveau() * 100), $(if ([SonSysteme]::Muet()) { ' coupé' } else { '' }) } else { 'absent' } }
function SonVuParLaBarre() { $l = DernierDe $journal 'État : son (absent|\d+ %( coupé)?)'; if ($l) { $l.Matches[0].Groups[1].Value } }
Verifier (Attendre { (SonVuParLaBarre) -eq (SonVuParWindows) } 3000) "la barre montre le son de Windows (barre : $(SonVuParLaBarre), Windows : $(SonVuParWindows))"
if (-not $sonOrigine -and [SonSysteme]::Disponible()) { $sonDispo = $true; $sonOrigine = @{ Niveau = [SonSysteme]::Niveau(); Muet = [SonSysteme]::Muet() } }
$etat = DernierEtat
if (-not $sonDispo) { 'Non vérifié : molette et clic du milieu sur le volume (aucune sortie audio dans Windows)' }
if ($sonDispo -and $etat -and $outils['volume']) {
  $xv = [int]$outils['volume']
  $sens = if ($etat.Niveau -le 50) { 1 } else { -1 }
  $m = Marque
  [W]::Molette($xv, 15, $sens)
  Verifier (Attendre { $e = DernierEtat $m; $e -and [math]::Abs($e.Niveau - $etat.Niveau) -ge 1 } 3000) "molette sur le volume : la barre suit le volume ($($etat.Niveau) → $((DernierEtat).Niveau))"
  Verifier ([math]::Round([SonSysteme]::Niveau() * 100) -eq (DernierEtat).Niveau -and [math]::Round([SonSysteme]::Niveau() * 100) -ne [math]::Round($sonOrigine.Niveau * 100)) "molette sur le volume : volume de Windows changé ($([math]::Round([SonSysteme]::Niveau() * 100)) %)"
  $m = Marque
  [W]::Molette($xv, 15, -$sens)
  Verifier (Attendre { $e = DernierEtat $m; $e -and $e.Niveau -eq $etat.Niveau } 3000) "molette en sens inverse : volume rendu ($((DernierEtat).Niveau) %, attendu $($etat.Niveau))"
  $m = Marque
  [W]::ClicMilieu($xv, 15)
  Verifier (Attendre { $e = DernierEtat $m; $e -and $e.Coupe -ne $etat.Coupe } 3000) 'clic du milieu sur le volume : la barre montre le silence basculé'
  Verifier ([SonSysteme]::Muet() -ne $sonOrigine.Muet) 'clic du milieu sur le volume : silence de Windows basculé'
  $m = Marque
  [W]::ClicMilieu($xv, 15)
  Verifier (Attendre { $e = DernierEtat $m; $e -and $e.Coupe -eq $etat.Coupe } 3000) 'second clic du milieu : silence rendu'
}
[W]::Aller(960, 500)

}
if (Section '6 bis') {
# 6 bis. Clic gauche sur chaque outil pendant qu'on écrit dans une autre fenêtre : chacun ouvre le bon volet
# de Windows, Échap le ferme. La page du volume se reconnaît au focus, posé sur une sortie audio.
$volets = @{ heure = 'ShellExperienceHost/Windows.UI.Core.CoreWindow'
             reglages = 'ShellHost/ControlCenterWindow'; reseau = 'ShellHost/ControlCenterWindow'; volume = 'ShellHost/ControlCenterWindow' }
$sortiesAudio = @(Get-CimInstance Win32_SoundDevice | ForEach-Object Name | Where-Object { $_ })
function FocusSurSortieAudio { $n = [System.Windows.Automation.AutomationElement]::FocusedElement.Current.Name; [bool](@($sortiesAudio | Where-Object { $n -and $n.Contains($_) }).Count) }
# Réseau Wi-Fi connecté, d'après netsh : la liste des réseaux s'ouvre dessus. Son nom n'apparaît dans aucun
# message.
$ssid = @(netsh wlan show interfaces | Select-String '^\s*SSID\s*:\s*(.+)$' | ForEach-Object { $_.Matches[0].Groups[1].Value.Trim() }) | Select-Object -First 1
function FocusSurReseauConnecte { $n = [System.Windows.Automation.AutomationElement]::FocusedElement.Current.Name; [bool]($ssid -and $n -and $n.Contains($ssid)) }
$clics = @{}; foreach ($k in $outils.Keys) { if ($k -ne 'notification') { $clics[$k] = [int]$outils[$k] } }
# L'heure change de largeur à chaque minute et n'est pas notée au journal : elle occupe la fin de la barre,
# après « rechercher ».
Verifier ($ligne.Line -notmatch ' alertes ') 'barre : plus de cloche (l''heure ouvre les notifications)'
if ($ligne.Line -match ' rechercher \d+-(\d+)$') { $clics['heure'] = [int](([int]$Matches[1] + 1920) / 2) } else { Verifier $false 'barre : « rechercher » est le dernier outil avant l''heure' }
$fo = New-Object System.Windows.Forms.Form; $fo.Text = 'Essai des outils'; $fo.FormBorderStyle = 'None'; $fo.StartPosition = 'Manual'
$fo.Bounds = [System.Drawing.Rectangle]::new(0, 40, 1920, 960); $fo.BackColor = 'White'; $fo.TopMost = $true
$champ = New-Object System.Windows.Forms.TextBox; $champ.Bounds = [System.Drawing.Rectangle]::new(40, 40, 600, 30); $fo.Controls.Add($champ)
$fo.Show(); for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Milliseconds 50; [System.Windows.Forms.Application]::DoEvents() }
function Pomper([int]$ms) { $fin = (Get-Date).AddMilliseconds($ms); do { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 } while ((Get-Date) -lt $fin) }
# Clique dans le champ d'essai s'il est sous la souris. Vrai si la fenêtre passe au premier plan ; trois
# essais, car une autre application peut le reprendre.
function ChampAuPremierPlan {
  $p = $champ.PointToScreen([System.Drawing.Point]::new(60, 12))
  for ($k = 0; $k -lt 3 -and -not ([W]::GetForegroundWindow() -eq $fo.Handle -and $champ.Focused); $k++) {
    [W]::Aller($p.X, $p.Y); if ([W]::RacineSous($p.X, $p.Y) -eq $fo.Handle) { [W]::Clic($p.X, $p.Y) }; Pomper 300
  }
  [W]::GetForegroundWindow() -eq $fo.Handle -and $champ.Focused
}
foreach ($cle in @($clics.Keys | Sort-Object)) {
  if (-not (ChampAuPremierPlan)) { Verifier $false "clic gauche sur « $cle » : la fenêtre d'essai prend le premier plan (premier plan : $([W]::ProcessusEtClasse([W]::GetForegroundWindow())))"; continue }
  $x = $clics[$cle]; [W]::Aller($x, 15)
  if (-not (Viser $x 15 $barre "clic gauche sur « $cle »")) { continue }
  [W]::Clic($x, 15)
  if ($cle -eq 'rechercher') {
    # La recherche de la barre ouvre le lanceur de Design.
    Verifier (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Lanceur')) } 3000) 'clic gauche sur « rechercher » : le lanceur de Design s''ouvre'
    Verifier ([W]::ProcessusEtClasse([W]::GetForegroundWindow()) -ne 'SearchHost/Windows.UI.Core.CoreWindow') 'clic gauche sur « rechercher » : la recherche de Windows reste fermée'
    [W]::Touche(0x1B)
    Verifier (Attendre { -not [W]::IsWindowVisible((Fenetre 'Design.Lanceur')) } 2000) 'lanceur ouvert par la recherche : Échap le ferme'
  } else {
    $voulu = $volets[$cle]
    Verifier (Attendre { [W]::ProcessusEtClasse([W]::GetForegroundWindow()) -eq $voulu } 4000) "clic gauche sur « $cle » : $voulu au premier plan (vu : $([W]::ProcessusEtClasse([W]::GetForegroundWindow())))"
    if ($cle -eq 'volume') {
      if ($sortiesAudio.Count -gt 0) { Verifier (Attendre { FocusSurSortieAudio } 2000) "volume : la page des sorties audio s'ouvre (focus : $([System.Windows.Automation.AutomationElement]::FocusedElement.Current.Name))" }
      else { 'Non vérifié : page du volume (Windows ne déclare aucun périphérique audio)' }
    } elseif ($cle -eq 'reseau') {
      if ($ssid) { Verifier (Attendre { FocusSurReseauConnecte } 2000) 'réseau : la liste des réseaux disponibles s''ouvre, le focus sur le réseau connecté' }
      else { 'Non vérifié : liste des réseaux Wi-Fi (aucun Wi-Fi connecté)' }
    } elseif ($voulu -eq 'ShellHost/ControlCenterWindow') {
      Verifier (-not (FocusSurSortieAudio) -and -not (FocusSurReseauConnecte)) "$cle : les paramètres rapides s'ouvrent sur leur page principale, ni sorties audio ni réseaux"
    }
    [W]::Touche(0x1B)
    Verifier (Attendre { [W]::ProcessusEtClasse([W]::GetForegroundWindow()) -ne $voulu } 3000) "« $cle » : Échap referme le volet de Windows"
  }
  Start-Sleep -Milliseconds 400
}
$fo.Close(); $fo.Dispose(); [System.Windows.Forms.Application]::DoEvents()
[W]::Aller(960, 500)

}
if (Section '7') {
# 7. Masquage automatique, par le menu du dock.
function ChoisirPremier() { $m = Fenetre 'Design.Menu'; [W]::PostMessage($m, 0x100, [IntPtr]0x28, [IntPtr]::Zero) | Out-Null; [W]::PostMessage($m, 0x100, [IntPtr]0x0D, [IntPtr]::Zero) | Out-Null }
# La première flèche haut mène à la dernière ligne du menu.
function ChoisirDernier() { $m = Fenetre 'Design.Menu'; [W]::PostMessage($m, 0x100, [IntPtr]0x26, [IntPtr]::Zero) | Out-Null; [W]::PostMessage($m, 0x100, [IntPtr]0x0D, [IntPtr]::Zero) | Out-Null }
# Clic droit dans la marge gauche du dock, seule place libre s'il n'y a pas de section de gauche. La souris y
# va par petits pas : un saut ferait glisser l'agrandissement, et la Corbeille passerait dessous. Le clic n'a
# lieu que si la souris est bien dans la marge.
function ClicDroitFond([string]$quoi) {
  $r = FondAuRepos
  # Marge = 5/48 de la case, et hauteur du fond = case + 2 marges : 5/58 de la hauteur.
  $y = [int](($r[1] + $r[3]) / 2); $p = [System.Windows.Forms.Cursor]::Position; $m = [math]::Round(($r[3] - $r[1]) * 5 / 58)
  $gauche = { [int](([W]::Rect($fondDock)).Split(',')[0]) }
  if ($p.Y -ge $r[1] -and $p.X -ge $r[0] -and $p.X -lt $r[2]) {
    $x = $p.X; [W]::Aller($x, $y); Start-Sleep -Milliseconds 40
    while ($x -gt (& $gauche) + 2) { $x = [math]::Max((& $gauche) + 2, $x - 8); [W]::Aller($x, $y); Start-Sleep -Milliseconds 25 }
  } else { $x = $r[0] + 2; [W]::Aller($x, $y) }
  $fin = (Get-Date).AddMilliseconds(3000)
  do {
    Start-Sleep -Milliseconds 150; $a = [W]::Rect($fondDock); Start-Sleep -Milliseconds 150; $b = [W]::Rect($fondDock)
    $g = [int]($b.Split(',')[0]); $marge = $x -ge $g -and $x -lt $g + $m
    if (-not $marge) { $x = $g + 2; [W]::Aller($x, $y) }
  } while (-not ($marge -and $a -eq $b) -and (Get-Date) -lt $fin)
  $script:xf = $x; $script:yf = $y
  $sous = [W]::RacineSous($x, $y)
  if ($marge -and ($sous -eq $dock -or $sous -eq $fondDock)) { [W]::ClicDroit($x, $y) }
  else { Verifier $false "$quoi : souris au repos dans la marge du fond, dock sous elle ($([W]::ProcessusEtClasse($sous)) en $x,$y ; fond $([W]::Rect($fondDock)), dock $([W]::Rect($dock)))" }
}
$bord = Fenetre 'Design.DockBord'
ClicDroitFond 'clic droit sur le fond du dock'
Verifier (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Menu')) } 2000) "clic droit sur le fond du dock : menu du dock (sous la souris : $([W]::Sous($xf, $yf)), fond $([W]::Rect($fondDock)) visible $([W]::IsWindowVisible($fondDock)), icônes $([W]::Rect($dock)) visible $([W]::IsWindowVisible($dock)) $([W]::Empilement($dock)), journal : $((LignesDe $journal | Select-Object -Last 3) -join ' / '))"
if (-not [W]::IsWindowVisible((Fenetre 'Design.Menu'))) {
  [W]::PostMessage($dock, [W]::RegisterWindowMessage('Design.Dock.Diagnostic'), [IntPtr]::Zero, [IntPtr](($yf -shl 16) -bor $xf)) | Out-Null; Start-Sleep -Milliseconds 300
  "Diagnostic : " + ((LignesDe $journal | Select-String 'Diagnostic dock' | Select-Object -Last 1).Line)
}
$nMasquage = (LignesDe $journal).Count; $avisMasquage = [EcouteBarre]::Recus
ChoisirPremier
Verifier (Attendre { [W]::Zone() -eq '0,30,1920,1080' } 3000) "masquage activé : les fenêtres agrandies vont jusqu'en bas ($([W]::Zone()))"
# La place rendue nous a écartés un instant : la zone redemande les icônes et reste la première.
Verifier (Attendre { LignesDepuis $journal $nMasquage | Select-String 'Zone de notification : icônes redemandées' -Quiet } 2000) 'place du dock rendue : la zone redemande les icônes'
Verifier (Attendre { [EcouteBarre]::Recus -gt $avisMasquage } 2000) "place du dock rendue : une fenêtre d'application reçoit l'avis ($([EcouteBarre]::Recus - $avisMasquage))"
Verifier ([W]::Proprietaire([W]::FindWindow('Shell_TrayWnd', $null)) -eq 'Design') 'place du dock rendue : notre zone reste la première'
Verifier ((LignesDe $reglages) -contains 'dock.masquage=1') 'masquage activé : réglage gardé'
[W]::Aller(960, 500)
Verifier (Attendre { -not [W]::IsWindowVisible($dock) } 2000) "masquage activé : le dock se cache quand la souris le quitte (sous la souris : $([W]::ProcessusEtClasse([W]::RacineSous(960, 500))), au bas : $([W]::ProcessusEtClasse([W]::RacineSous(960, 1040))))"
Verifier ([W]::IsWindowVisible($bord)) 'masquage activé : bande de réveil au bord de l''écran'
# La souris touche le bord une fois et repart : le dock doit se recacher.
[W]::Aller(960, 1079)
Verifier (Attendre { [W]::IsWindowVisible($dock) } 1500) 'un seul toucher du bord : le dock paraît'
[W]::Aller(960, 500)
Verifier (Attendre { -not [W]::IsWindowVisible($dock) } 2000) 'un seul toucher du bord, la souris s''en va : le dock se recache'
[W]::Aller(960, 1079)
Verifier (Attendre { [W]::IsWindowVisible($dock) } 1500) 'souris au bas de l''écran : le dock paraît'
[W]::Aller(200, 1079)
Verifier (Attendre { [W]::IsWindowVisible($dock) } 300) 'souris au bas de l''écran hors du dock : il reste le temps d''y aller'
[W]::Aller(960, 500)
Verifier (Attendre { -not [W]::IsWindowVisible($dock) } 2000) "souris remontée : le dock se recache (sous la souris : $([W]::ProcessusEtClasse([W]::RacineSous(960, 500))))"
[W]::Aller(960, 1079)
Attendre { [W]::IsWindowVisible($dock) } 1500 | Out-Null
$r = FondAuRepos
[W]::Aller([int](($r[0] + $r[2]) / 2), [int](($r[1] + $r[3]) / 2)); [W]::Aller([int](($r[0] + $r[2]) / 2) + 3, [int](($r[1] + $r[3]) / 2))
Start-Sleep -Milliseconds 900
Verifier ([W]::IsWindowVisible($dock)) 'souris sur le dock : il reste affiché'
[W]::Aller(960, 500)
Verifier (Attendre { -not [W]::IsWindowVisible($dock) } 2000) "souris sortie du dock : il se cache (sous la souris : $([W]::ProcessusEtClasse([W]::RacineSous(960, 500))))"
# Plein écran pendant que le dock est montré : après, il reste caché.
[W]::Aller(960, 1079)
Verifier (Attendre { [W]::IsWindowVisible($dock) } 1500) "souris au bord : le dock masqué paraît (avant un plein écran ; sous la souris : $([W]::ProcessusEtClasse([W]::RacineSous(960, 1079))) $([W]::Rect([W]::RacineSous(960, 1079))))"
$f = OuvrirPleinEcran
Verifier (Attendre { -not [W]::IsWindowVisible($dock) -and -not [W]::IsWindowVisible($bord) } 2000) 'plein écran : dock et bande de réveil s''effacent'
$f.Close(); $f.Dispose(); [System.Windows.Forms.Application]::DoEvents()
[W]::Aller(960, 500)
Verifier (Attendre { [W]::IsWindowVisible($bord) } 2000) 'après le plein écran : la bande de réveil revient'
Start-Sleep -Milliseconds 800
Verifier (-not [W]::IsWindowVisible($dock)) 'après le plein écran : le dock masqué reste caché'
[W]::Aller(960, 500)
# Une autre barre occupe déjà le bas de l'écran : le dock se place au-dessus, puis redescend quand elle part.
$fv = New-Object System.Windows.Forms.Form
$lignesAvant = (LignesDe $journal).Count
[W]::Voisine($fv.Handle, 20)
Verifier (Attendre { [W]::Zone() -eq '0,30,1920,1060' } 2000) "barre voisine posée en bas ($([W]::Zone()))"
# Zone de travail changée par un autre programme : les surfaces relisent l'écran.
Verifier (Attendre { @(LignesDepuis $journal $lignesAvant | Where-Object { $_ -match 'Affichage changé : .*zone de travail 0,30,1920,1060' }).Count -eq 1 } 2000) 'barre voisine : surfaces replacées une fois, sur la nouvelle zone de travail'
[W]::Aller(960, 1079)
Verifier (Attendre { [W]::IsWindowVisible($dock) } 1500) "barre voisine en bas, souris au bord : le dock masqué paraît (sous la souris : $([W]::ProcessusEtClasse([W]::RacineSous(960, 1079))))"
ClicDroitFond 'dock montré par le bord'
Verifier (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Menu')) } 2000) 'dock montré par le bord : son menu s''ouvre'
ChoisirPremier
Verifier (Attendre { [W]::Zone() -eq "0,30,1920,$($bas - 20)" } 3000) "masquage désactivé, barre voisine en bas : le dock prend la bande au-dessus d'elle ($([W]::Zone()), attendu 0,30,1920,$($bas - 20))"
[W]::VoisineRetiree($fv.Handle); $fv.Dispose(); $fv = $null
Verifier (Attendre { [W]::Zone() -eq "0,30,1920,$bas" } 3000) "barre voisine partie : la place du dock redescend au bord ($([W]::Zone()))"
[W]::Aller(960, 500)
Start-Sleep -Milliseconds 800
Verifier ([W]::IsWindowVisible($dock) -and -not [W]::IsWindowVisible($bord)) 'masquage désactivé : dock fixe, plus de bande de réveil'
# La suite a besoin d'un dock fixe.
if ((LignesDe $reglages) -contains 'dock.masquage=1') { throw 'Arrêt : le dock est resté en masquage automatique ; la suite ne jugerait rien.' }

}
if (Section '8') {
# 8. Progression et pastille d'une application, dessinées sur son icône.
$fp = New-Object System.Windows.Forms.Form; $fp.Text = 'Essai de progression'; $fp.ShowInTaskbar = $true
$fp.StartPosition = 'Manual'; $fp.Bounds = [System.Drawing.Rectangle]::new(300, 200, 500, 300)
$fp.Show(); for ($i = 0; $i -lt 20; $i++) { Start-Sleep -Milliseconds 50; [System.Windows.Forms.Application]::DoEvents() }
$r = FondAuRepos
# Accent de Windows du moment.
$ac = [Windows.UI.ViewManagement.UISettings, Windows.UI.ViewManagement, ContentType = WindowsRuntime]::new().GetColorValue([Windows.UI.ViewManagement.UIColorType]::Accent)
$accentAvant = [W]::Accent($r[0], $r[1], $r[2], $r[3], $ac.R, $ac.G, $ac.B)
$hp = [int64]$fp.Handle
[TachesEssai]::Progression($fp.Handle, 50) | Out-Null
Verifier (Attendre { [bool](DernierDe $journal "Bouton $hp : état 2, progression 50 %") } 3000) 'progression d''une application reçue (50 %)'
$r = FondAuRepos
$accentApres = 0
Attendre { $r = FondAuRepos; $script:accentApres = [W]::Accent($r[0], $r[1], $r[2], $r[3], $ac.R, $ac.G, $ac.B); $script:accentApres - $accentAvant -ge 8 } 3000 | Out-Null
Verifier ($accentApres - $accentAvant -ge 8) "barre de progression dessinée sur l'icône ($accentAvant → $accentApres pixels d'accent)"
[TachesEssai]::Pastille($fp.Handle, [System.Drawing.SystemIcons]::Warning.Handle) | Out-Null
Verifier (Attendre { [bool](DernierDe $journal "Bouton $hp : .*pastille oui") } 3000) 'pastille d''une application reçue'
[TachesEssai]::Etat($fp.Handle, 0) | Out-Null; [TachesEssai]::Pastille($fp.Handle, [IntPtr]::Zero) | Out-Null
Verifier (Attendre { [bool](DernierDe $journal "Bouton $hp : rien") } 3000) 'progression et pastille retirées'
$fp.Close(); $fp.Dispose()

}
if (Section '9') {
# 9. Force du Wi-Fi, comparée à celle de netsh.
# Windows annonce un changement de signal avec quelques secondes de retard : la barre doit le rattraper.
$vu = -1; $windows = 100
$suivi = Attendre {
  $script:e = DernierDe $journal 'État : .*réseau (\w+)( (\d+) %)?'
  $script:netsh = (netsh wlan show interfaces) -join "`n"
  if (-not ($script:e -and $script:e.Matches[0].Groups[1].Value -eq 'SansFil' -and $script:netsh -match 'Signal[^:\n]*:\s*(\d+)\s*%')) { return $false }
  $script:windows = [int]$Matches[1]; $script:vu = if ($script:e.Matches[0].Groups[3].Success) { [int]$script:e.Matches[0].Groups[3].Value } else { -1 }
  $script:vu -ge 0 -and [math]::Abs($script:vu - $script:windows) -le 10
} 20000
if ($e -and $e.Matches[0].Groups[1].Value -eq 'SansFil' -and $netsh -match 'Signal[^:\n]*:\s*(\d+)\s*%') {
  Verifier $suivi "force du Wi-Fi montrée par la barre ($vu %) et donnée par Windows ($windows %)"
} else { 'Non vérifié : force du Wi-Fi (pas de connexion Wi-Fi)' }

# Fenêtre de l'Explorateur sur un dossier d'essai, pour les parties 10 et 11.
$dossierEssai = Join-Path ([IO.Path]::GetTempPath()) 'bureau_essai_glisser'
New-Item -ItemType Directory -Force $dossierEssai | Out-Null; $script:dossiersCrees += $dossierEssai
$png = Join-Path $dossierEssai 'essai.png'
$b = New-Object System.Drawing.Bitmap 64, 64; $gb = [System.Drawing.Graphics]::FromImage($b); $gb.Clear([System.Drawing.Color]::IndianRed); $gb.Dispose(); $b.Save($png); $b.Dispose()
# On note les fenêtres de dossiers déjà ouvertes, pour ne fermer que la nôtre.
$classeDossiers = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty, 'CabinetWClass')
function FenetresDossiers { [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $classeDossiers) }
$dejaOuvertes = @(FenetresDossiers | ForEach-Object { $_.Current.NativeWindowHandle })
Start-Process explorer.exe $dossierEssai
$fe = [IntPtr]::Zero
Attendre { $n = FenetresDossiers | Where-Object { $dejaOuvertes -notcontains $_.Current.NativeWindowHandle -and $_.Current.Name -like 'bureau_essai_glisser*' } | Select-Object -First 1
           if ($n) { $script:fe = [IntPtr]$n.Current.NativeWindowHandle }; $script:fe -ne [IntPtr]::Zero } 8000 | Out-Null
if ($fe -ne [IntPtr]::Zero) { $script:fenetresOuvertes += $fe }
Verifier ($fe -ne [IntPtr]::Zero) 'une fenêtre de l''Explorateur s''ouvre sur le dossier d''essai'
if ($fe -ne [IntPtr]::Zero) { [W]::SetWindowPos($fe, [IntPtr]::Zero, 200, 150, 900, 600, 0x40) | Out-Null; Start-Sleep -Milliseconds 800 }

}
if (Section '10') {
# 10. Verrou du premier plan. Après une entrée dans un autre processus, Windows annonce au premier plan une
# fenêtre qui ne l'a pas : la barre doit rester. Si la fenêtre l'obtient ensuite en se rattachant, sans
# événement, la barre doit s'effacer.
function SourceSousLaSouris {
  if ([W]::RacineSous($xi, $yi) -ne $fe) { [W]::SetWindowPos($fe, [IntPtr](-1), 0, 0, 0, 0, 0x13) | Out-Null; [W]::SetWindowPos($fe, [IntPtr](-2), 0, 0, 0, 0, 0x13) | Out-Null; Start-Sleep -Milliseconds 300 }
  [W]::RacineSous($xi, $yi) -eq $fe
}
function VerifierSource { SourceSousLaSouris | Out-Null; Viser $xi $yi $fe 'le document d''essai est sous la souris' | Out-Null }
# États de l'île depuis la ligne n du journal, pour expliquer un résultat inattendu.
function IleDepuis([int]$n) { (LignesDepuis $journal $n | Where-Object { $_ -match ' (Capsule|Île) : ' } | ForEach-Object { $_.Substring(11) }) -join ' / ' }
function JournalDepuis([int]$n) { (LignesDepuis $journal $n | ForEach-Object { $_.Substring(20) }) -join ' / ' }
# La fenêtre du cas précédent peut encore couvrir le point visé : trois essais, puis on nomme ce qui gêne.
function CliquerAutre {
  for ($k = 0; $k -lt 3 -and $fe -ne [IntPtr]::Zero; $k++) {
    if ([W]::RacineSous(1000, 650) -eq $fe) {
      [W]::Clic(1000, 650); Start-Sleep -Milliseconds 400
      if ([W]::GetForegroundWindow() -eq $fe) { return $true }
    }
    Start-Sleep -Milliseconds 600
  }
  $script:geneClic = "sous la souris : $([W]::ProcessusEtClasse([W]::RacineSous(1000, 650))), premier plan : $([W]::ProcessusEtClasse([W]::GetForegroundWindow()))"
  $script:geneEtrangere = FenetreEtrangere 1000 650 $fe $script:enfantsEssai
  return $false
}
function NonClique([string]$quoi) {
  if ($script:geneEtrangere) { Write-Host "Non jugé : section $script:sectionEnCours, « $quoi » : $script:geneEtrangere couvre la fenêtre d'essai, hors de l'essai ; la fermer, puis rejouer."; $script:nonJuges++ }
  else { Verifier $false "$quoi ($script:geneClic)" }
}
function PleinEcranNoir { $f = New-Object System.Windows.Forms.Form; $f.FormBorderStyle = 'None'; $f.StartPosition = 'Manual'; $f.Bounds = [System.Drawing.Rectangle]::new(0, 0, 1920, 1080); $f.BackColor = 'Black'; $f }
# Le plein écran vient d'un autre processus, car l'essai a lancé l'Explorateur et aurait le droit de passer au
# premier plan. Ce processus écrit chaque étape dans un fichier.
$dossierVerrou = Join-Path ([IO.Path]::GetTempPath()) 'bureau_essai_verrou'
New-Item -ItemType Directory -Force $dossierVerrou | Out-Null; $script:dossiersCrees += $dossierVerrou
$enfant = @'
param([string]$Etat, [string]$Mode)
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices;
public static class P {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool l);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int p);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  public static void Rattacher(IntPtr h) {
    int p; uint autre = GetWindowThreadProcessId(GetForegroundWindow(), out p), moi = GetCurrentThreadId();
    bool lie = autre != moi && AttachThreadInput(moi, autre, true);
    try { BringWindowToTop(h); SetForegroundWindow(h); } finally { if (lie) AttachThreadInput(moi, autre, false); }
  }
}
"@
function Pause([int]$ms) { $fin = (Get-Date).AddMilliseconds($ms); while ((Get-Date) -lt $fin) { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 } }
$g = New-Object System.Windows.Forms.Form; $g.FormBorderStyle = 'None'; $g.StartPosition = 'Manual'; $g.Bounds = [System.Drawing.Rectangle]::new(0, 0, 1920, 1080); $g.BackColor = 'Black'
$g.Show(); $g.Hide(); $g.Show(); Pause 300
Add-Content $Etat ("montree " + ([P]::GetForegroundWindow() -eq $g.Handle))
if ($Mode -eq 'rattache') { [P]::Rattacher($g.Handle); Pause 100; Add-Content $Etat ("rattachee " + ([P]::GetForegroundWindow() -eq $g.Handle)) }
Pause 4000
$g.Close(); Add-Content $Etat 'fermee'
'@
$scriptEnfant = Join-Path $dossierVerrou 'plein_ecran.ps1'; [IO.File]::WriteAllText($scriptEnfant, $enfant, (New-Object Text.UTF8Encoding $true))
function LancerEnfant([string]$mode) {
  $etat = Join-Path $dossierVerrou "$mode.txt"; Remove-Item $etat -ErrorAction SilentlyContinue
  # Lancé par WMI pour ne pas hériter de notre droit au premier plan, et par « conhost --headless » pour ne
  # pas ouvrir de console.
  $demarrage = New-CimInstance -ClassName Win32_ProcessStartup -ClientOnly -Property @{ ShowWindow = [uint16]0 }
  $r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = "conhost.exe --headless powershell -NoProfile -ExecutionPolicy Bypass -File `"$scriptEnfant`" `"$etat`" $mode"; ProcessStartupInformation = $demarrage }
  $p = Get-Process -Id $r.ProcessId -ErrorAction SilentlyContinue
  $script:enfantsEssai += [int]$r.ProcessId   # son plein écran (processus fils) reste à l'essai
  Attendre { (Test-Path $etat) -and (Get-Content $etat) -match '^montree' } 15000 | Out-Null
  [pscustomobject]@{ Processus = $p; Etat = $etat }
}
function LigneEnfant($e, [string]$debut) { if (Test-Path $e.Etat) { Get-Content $e.Etat | Where-Object { $_ -like "$debut*" } | Select-Object -First 1 } }
if (CliquerAutre) {
  $e = LancerEnfant 'reste'
  if ((LigneEnfant $e 'montree') -eq 'montree False') {
    Start-Sleep -Milliseconds 2500
    Verifier ([W]::IsWindowVisible($barre)) 'plein écran resté derrière : la barre ne s''efface pas'
    Attendre { $e.Processus.HasExited } 8000 | Out-Null
    if (CliquerAutre) {
      $e = LancerEnfant 'rattache'
      Attendre { LigneEnfant $e 'rattachee' } 3000 | Out-Null
      Verifier ((LigneEnfant $e 'rattachee') -eq 'rattachee True') "le rattachement donne le premier plan ($(LigneEnfant $e 'rattachee'))"
      Verifier (Attendre { -not [W]::IsWindowVisible($barre) } 2500) 'premier plan pris sans événement : la barre s''efface'
      Attendre { $e.Processus.HasExited } 8000 | Out-Null
      Verifier (Attendre { [W]::IsWindowVisible($barre) } 2000) 'plein écran de l''autre processus fermé : la barre revient'
    } else { NonClique "second vrai clic dans la fenêtre de l'Explorateur d'essai" }
  } else {
    # Windows n'a pas posé le verrou : il n'y a rien à juger.
    "Non vérifié : verrou du premier plan non reproduit ($(LigneEnfant $e 'montree')) ; condition non réunie"
    Attendre { $e.Processus.HasExited } 8000 | Out-Null
  }
} else { NonClique "la fenêtre de l'Explorateur d'essai reçoit le vrai clic (condition du verrou)" }
# Cachée puis remontrée sans activation : la fenêtre garde le premier plan sans que Windows le dise.
$g = PleinEcranNoir; $g.Show(); [System.Windows.Forms.Application]::DoEvents()
[W]::PremierPlanSansEvenement($g.Handle); [System.Windows.Forms.Application]::DoEvents()
if (Attendre { -not [W]::IsWindowVisible($barre) } 2000) {
  [W]::SetWindowPos($g.Handle, [IntPtr]::Zero, 0, 0, 0, 0, 0x80 -bor 0x10 -bor 0x7) | Out-Null
  Verifier ([W]::GetForegroundWindow() -eq $g.Handle) 'plein écran caché sans activer : il garde le premier plan'
  Verifier (Attendre { [W]::IsWindowVisible($barre) } 2000) 'plein écran caché : la barre revient'
  [W]::SetWindowPos($g.Handle, [IntPtr]::Zero, 0, 0, 0, 0, 0x40 -bor 0x10 -bor 0x7) | Out-Null
  Verifier (Attendre { -not [W]::IsWindowVisible($barre) } 2000) 'plein écran remontré au premier plan : la barre s''efface'
} else { Verifier $false 'plein écran de l''essai au premier plan : la barre s''efface' }
$g.Close(); $g.Dispose(); [System.Windows.Forms.Application]::DoEvents()
Verifier (Attendre { [W]::IsWindowVisible($barre) } 2000) 'plein écran fermé : la barre revient'

}
if (Section '11') {
# 11. Glisser depuis l'Explorateur : lâché sur Photos, un document s'ouvre ; dans la marge du dock, il
# s'épingle ; sorti du dock, il disparaît.
if ($fe -ne [IntPtr]::Zero) {
  $racine = [System.Windows.Automation.AutomationElement]::FromHandle($fe)
  $element = $null
  Attendre { $script:element = $racine.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
               Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::ListItem -and $_.Current.Name -like 'essai*' } | Select-Object -First 1; $null -ne $script:element } 5000 | Out-Null
  Verifier ($null -ne $element) 'le document d''essai est visible dans l''Explorateur'
  if ($element) {
    $re = $element.Current.BoundingRectangle; $xi = [int]($re.X + $re.Width / 2); $yi = [int]($re.Y + $re.Height / 2)
    $r = FondAuRepos
    $marge = [math]::Round(5 * $case / 48); $ym = [int](($r[1] + $r[3]) / 2)
    if ($photosAvant -eq 0) {
      $n = (LignesDe $journal).Count
      # Photos n'est pas forcément la dernière case : les applications ouvertes non épinglées la suivent.
      $cph = CaseDe $PHOTOS
      VerifierSource
      if ($cph) { DeposerSurDock $xi $yi { $p = CaseDe $PHOTOS; if ($p) { $p.M } } $false $null | Out-Null }
      Verifier ($cph -and (Attendre { LignesDepuis $journal $n | Select-String ([regex]::Escape("Ouvert avec $PHOTOS : 1 document")) -Quiet } 5000)) "document lâché sur Photos : Windows l'active pour ce fichier (case de Photos : $(if ($cph) { $cph.M } else { 'absente' }) ; au point de dépôt : $(if ($cph) { [W]::ProcessusEtClasse([W]::RacineSous($cph.M, $ym)) }))"
      Verifier (Attendre { @(Get-Process Photos -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -match 'essai' }).Count -gt 0 } 20000) 'Photos montre le document'
      Get-Process Photos -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }
      # Photos garde un processus après sa fermeture : on l'arrête, puisque l'essai l'a lancée.
      if (-not (Attendre { @(Get-Process Photos -ErrorAction SilentlyContinue).Count -eq 0 } 5000)) { Get-Process Photos -ErrorAction SilentlyContinue | Stop-Process }
    } else { 'Non vérifié : ouvrir avec Photos (Photos était déjà ouverte)' }
    # Terminal n'ouvre pas les images : le document s'épingle à côté de lui.
    $terminaux = @(Get-Process WindowsTerminal -ErrorAction SilentlyContinue).Count
    $n = (LignesDe $journal).Count
    $r = FondAuRepos
    $ctm = CaseDe $TERMINAL
    VerifierSource
    if ($ctm) { DeposerSurDock $xi $yi { $p = CaseDe $TERMINAL; if ($p) { $p.M } } $true $null | Out-Null }
    Verifier (Attendre { (LignesDe $epingles) -contains $png } 3000) 'image lâchée sur Terminal, qui ne l''ouvre pas : épinglée à côté'
    Start-Sleep -Milliseconds 1500
    Verifier (-not (LignesDepuis $journal $n | Select-String 'Ouvert avec \S*WindowsTerminal|Ouverture avec \S*WindowsTerminal|WindowsTerminal\S* ne déclare' -Quiet)) 'image lâchée sur Terminal : aucune ouverture tentée'
    Verifier (@(Get-Process WindowsTerminal -ErrorAction SilentlyContinue).Count -le $terminaux) 'image lâchée sur Terminal : aucun Terminal lancé'
    # Le document peut être avant ou après Terminal : on lit sa case au journal.
    $ci = CaseDe $png; $r = FondAuRepos
    if ($ci) { [W]::Glisser($ci.M, $ym, 960, 500) }
    Verifier (Attendre { -not ((LignesDe $epingles) -contains $png) } 3000) 'image épinglée à côté de Terminal : retirée en la sortant'
    $r = FondAuRepos
    VerifierSource
    $n = (LignesDe $journal).Count
    DeposerSurDock $xi $yi { (FondAuRepos)[2] - 2 } $true $null | Out-Null
    Verifier (Attendre { (LignesDe $epingles) -contains $png } 3000) "document lâché dans la marge du dock : épinglé (dock $([W]::Rect($fondDock)), lâché à $($r[2] - 2) ; journal : $(JournalDepuis $n))"
    # Les applications ouvertes non épinglées suivent : on lit sa case au journal.
    $r = FondAuRepos
    $ci = CaseDe $png
    if ($ci) { [W]::Glisser($ci.M, $ym, 960, 500) }
    Verifier (Attendre { -not ((LignesDe $epingles) -contains $png) } 3000) "icône sortie du dock : retirée (case : $(if ($ci) { $ci.M } else { 'absente' }))"
  }
}

}
if (Section '11 bis') {
# 11 bis. Gestes du dock sur Paint, à la vraie souris et au clavier.

function RectDe($h) { ([W]::Rect($h)).Split(',') | ForEach-Object { [int]$_ } }
# Bulle au repos : même place lue deux fois à 150 ms d'écart.
function BulleAuRepos {
  $avant = $null; $fin = (Get-Date).AddMilliseconds(2000)
  while ((Get-Date) -lt $fin) {
    $h = [W]::Visible('Design.Bulle'); if ($h -eq [IntPtr]::Zero) { return $null }
    $q = [W]::Rect($h); if ($q -eq $avant) { return RectDe $h }
    $avant = $q; Start-Sleep -Milliseconds 150
  }
  $h = [W]::Visible('Design.Bulle'); if ($h -eq [IntPtr]::Zero) { $null } else { RectDe $h }
}
function FenetresPaint {
  $ids = @(Get-Process mspaint -ErrorAction SilentlyContinue | ForEach-Object Id)
  if ($ids.Count -eq 0) { return @() }
  @([System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $ids -contains $_.Current.ProcessId -and $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Window } | ForEach-Object { [IntPtr]$_.Current.NativeWindowHandle })
}
if ($paintAvant -eq 0) {
  $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
  $c = CaseDe $PAINT
  Verifier ($null -ne $c) 'le dock note la place de Paint'
  if ($c) {
    [W]::Clic($c.M, $ym)
    Verifier (Attendre { (FenetresPaint).Count -ge 1 } 20000) "clic sur Paint fermée : elle se lance (sous la souris : $([W]::ProcessusEtClasse([W]::RacineSous($c.M, $ym))))"
  }
  if ($c -and (FenetresPaint).Count -ge 1) {
    $f1 = (FenetresPaint)[0]
    if (-not (Attendre { [W]::GetForegroundWindow() -eq $f1 } 3000)) { [W]::Clic($c.M, $ym); Attendre { [W]::GetForegroundWindow() -eq $f1 } 3000 | Out-Null }
    Verifier ([W]::GetForegroundWindow() -eq $f1) 'Paint au premier plan'
    # Appui : l'icône s'assombrit ; relâché, la fenêtre se réduit.
    [W]::Aller($c.M, 1078); [W]::Survoler($c.M, 1078, $c.M, $ym); Start-Sleep -Milliseconds 400
    $fz = RectDe $fondDock; $zone = @(($c.M - [int]($case * .6)), ($fz[1] - [int]($case * .7)), ($c.M + [int]($case * .6)), ($fz[3] - 8))
    $avantAppui = [W]::Clarte($zone[0], $zone[1], $zone[2], $zone[3])
    [W]::Appuyer(); Start-Sleep -Milliseconds 200
    $pendantAppui = [W]::Clarte($zone[0], $zone[1], $zone[2], $zone[3])
    [W]::Relacher()
    Verifier ($pendantAppui -le $avantAppui * .8) ("icône de Paint pressée : elle s'assombrit (clarté {0:N0} → {1:N0})" -f $avantAppui, $pendantAppui)
    Verifier (Attendre { [W]::IsIconic($f1) } 3000) 'clic sur Paint au premier plan : sa fenêtre se réduit'
    # Survol : le nom, puis l'aperçu ; un clic sur l'aperçu ramène la fenêtre.
    [W]::Aller($c.M, $r[1] - 120); Start-Sleep -Milliseconds 300; [W]::Deplacer($c.M, $r[1] - 120, $c.M, $ym)
    $bulle = [IntPtr]::Zero
    Verifier (Attendre { $script:bulle = [W]::Visible('Design.Bulle'); $script:bulle -ne [IntPtr]::Zero -and [W]::IsWindowVisible($script:bulle) } 2000) 'survol de Paint : la bulle paraît'
    $hNom = 0; if ($bulle -ne [IntPtr]::Zero) { $b0 = ([W]::Rect($bulle)).Split(',') | ForEach-Object { [int]$_ }; $hNom = $b0[3] - $b0[1] }
    # L'ombre de la bulle ne doit pas prendre la souris : elle couvre le haut du dock.
    if ($bulle -ne [IntPtr]::Zero) { $sousOmbre = [W]::Sous([int](($b0[0] + $b0[2]) / 2), $b0[3] + 3); Verifier ($sousOmbre -notmatch 'Design\.Ombre') "ombre de la bulle : la souris la traverse (sous la souris : $sousOmbre)" }
    Verifier (Attendre { $b = ([W]::Rect([W]::Visible('Design.Bulle'))).Split(',') | ForEach-Object { [int]$_ }; ($b[3] - $b[1]) -gt $hNom + 40 } 3000) "survol prolongé : l'aperçu de la fenêtre paraît (hauteur de la bulle $hNom → $(([W]::Rect([W]::Visible('Design.Bulle')))))"
    $b = ([W]::Rect([W]::Visible('Design.Bulle'))).Split(',') | ForEach-Object { [int]$_ }
    [W]::Deplacer($c.M, $ym, [int](($b[0] + $b[2]) / 2), [int](($b[1] + $b[3]) / 2)); Start-Sleep -Milliseconds 500
    # Souris sur l'aperçu : l'icône reste agrandie.
    $fa = RectDe $fondDock
    Verifier (($fa[2] - $fa[0]) -gt ($r[2] - $r[0]) + 8) "souris sur l'aperçu : le dock reste agrandi (fond $($fa[2] - $fa[0]) px, au repos $($r[2] - $r[0]) px)"
    [W]::Clic([int](($b[0] + $b[2]) / 2), [int](($b[1] + $b[3]) / 2))
    Verifier (Attendre { -not [W]::IsIconic($f1) } 3000) 'clic sur l''aperçu : la fenêtre revient'
    # Clic du milieu : nouvelle fenêtre.
    $n = (FenetresPaint).Count
    [W]::ClicMilieu($c.M, $ym)
    Verifier (Attendre { (FenetresPaint).Count -gt $n } 20000) "clic du milieu sur Paint : nouvelle fenêtre ($n → $((FenetresPaint).Count))"
    # Document tenu au-dessus de Paint : sa fenêtre remonte ; lâché : Paint l'ouvre.
    foreach ($h in FenetresPaint) { [W]::ShowWindow($h, 6) | Out-Null }
    Attendre { @(FenetresPaint | Where-Object { -not [W]::IsIconic($_) }).Count -eq 0 } 3000 | Out-Null
    $re = $element.Current.BoundingRectangle; $xi = [int]($re.X + $re.Width / 2); $yi = [int]($re.Y + $re.Height / 2)
    VerifierSource
    $n = (LignesDe $journal).Count
    DeposerSurDock $xi $yi { $p = CaseDe $PAINT; if ($p) { $p.M } } $false {
      Verifier (Attendre { @(FenetresPaint | Where-Object { -not [W]::IsIconic($_) }).Count -gt 0 } 3000) 'document tenu sur Paint ouverte : sa fenêtre remonte'
    } | Out-Null
    Verifier (Attendre { LignesDepuis $journal $n | Select-String ([regex]::Escape("Ouvert avec $PAINT : 1 document")) -Quiet } 5000) 'document lâché sur Paint : ouvert avec elle'
    Verifier (Attendre { @(FenetresPaint | Where-Object { [W]::Titre($_) -match 'essai' }).Count -gt 0 } 20000) 'Paint montre le document'
    # La souris gagne l'aperçu en passant sur Terminal : il reste ouvert. Arrêtée sur Terminal, elle montre
    # son nom.
    $ct = CaseDe $TERMINAL
    function HauteurBulle { $h = [W]::Visible('Design.Bulle'); if ($h -eq [IntPtr]::Zero -or -not [W]::IsWindowVisible($h)) { 0 } else { (RectDe $h)[3] - (RectDe $h)[1] } }
    function ApercuDePaint { [W]::Aller($c.M, $r[1] - 120); Start-Sleep -Milliseconds 300; [W]::Deplacer($c.M, $r[1] - 120, $c.M, $ym); Attendre { (HauteurBulle) -gt $hNom + 40 } 3000 }
    if (-not $ct) { Verifier $false 'le dock note la place de Terminal' }
    elseif (ApercuDePaint) {
      $b = BulleAuRepos
      $xv = [math]::Min($b[2] - 20, $ct.M + 24); $yv = [int](($b[1] + $b[3]) / 2)
      [W]::Deplacer($c.M, $ym, $xv, $yv)
      $sous = [W]::RacineSous($xv, $yv)
      Verifier ($sous -eq [W]::Visible('Design.Bulle') -and (HauteurBulle) -gt $hNom + 40) "aperçu de Paint gagné en diagonale par-dessus Terminal : il reste ouvert (sous la souris : $([W]::Sous($xv, $yv)), hauteur de la bulle $(HauteurBulle))"
      [W]::Deplacer($xv, $yv, $c.M, $ym)
      # Échec rare, de cause inconnue : on note la bulle, les icônes et le moment.
      $plusBasse = 9999; $vue = ''; $t = Get-Date
      while (((Get-Date) - $t).TotalMilliseconds -lt 450) {
        $hb = HauteurBulle
        if ($hb -lt $plusBasse) { $plusBasse = $hb; $vue = "à $([int]((Get-Date) - $t).TotalMilliseconds) ms, bulle $(if ($hb -gt 0) { [W]::Rect([W]::Visible('Design.Bulle')) } else { 'cachée' }), icônes $([W]::Rect($dock)), sous la souris $([W]::Sous($c.M, $ym))" }
        Start-Sleep -Milliseconds 20
      }
      Verifier ($plusBasse -gt $hNom + 40) "souris revenue de l'aperçu sur Paint : il reste ouvert (hauteur la plus basse $plusBasse $vue ; Paint $($c.M), Terminal $($ct.M))"
      # Après le délai de bascule (260 ms) et avant l'aperçu de Terminal (260 + 500 ms).
      [W]::Deplacer($c.M, $ym, $ct.M, $ym); Start-Sleep -Milliseconds 450
      $hb = [W]::Visible('Design.Bulle'); $milieu = if ((HauteurBulle) -gt 0) { [int](((RectDe $hb)[0] + (RectDe $hb)[2]) / 2) } else { -1 }
      Verifier ((HauteurBulle) -gt 0 -and (HauteurBulle) -le $hNom + 10 -and [math]::Abs($milieu - $ct.M) -lt [math]::Abs($milieu - $c.M)) "souris arrêtée sur Terminal : son nom remplace l'aperçu de Paint (hauteur $(HauteurBulle), milieu $milieu, Terminal $($ct.M), Paint $($c.M))"
    } else { Verifier $false 'survol de Paint : l''aperçu paraît pour la bascule' }
    # La croix de l'aperçu ne ferme que sa fenêtre.
    $n = (FenetresPaint).Count
    [W]::Aller($c.M, $r[1] - 120); Start-Sleep -Milliseconds 300; [W]::Deplacer($c.M, $r[1] - 120, $c.M, $ym)
    if (Attendre { $h = [W]::Visible('Design.Bulle'); $h -ne [IntPtr]::Zero -and ((RectDe $h)[3] - (RectDe $h)[1]) -gt $hNom + 40 } 3000) {
      $b = BulleAuRepos
      $xc = $b[0] + 10 + 236 - 11; $yc = $b[1] + 19
      [W]::Deplacer($c.M, $ym, $xc, $yc); Start-Sleep -Milliseconds 300
      # La bulle bouge quand Paint montre le document : on vise la croix une fois la bulle au repos.
      Attendre {
        $b2 = BulleAuRepos
        if ($b2) { $x2 = $b2[0] + 10 + 236 - 11; $y2 = $b2[1] + 19; if ($x2 -ne $script:xc -or $y2 -ne $script:yc) { [W]::Deplacer($script:xc, $script:yc, $x2, $y2); $script:xc = $x2; $script:yc = $y2 } }
        [W]::RacineSous($script:xc, $script:yc) -eq [W]::Visible('Design.Bulle')
      } 2000 | Out-Null
      if ([W]::RacineSous($xc, $yc) -eq [W]::Visible('Design.Bulle')) { [W]::Clic($xc, $yc) } else { $hb = [W]::Visible('Design.Bulle'); Verifier $false "croix de l'aperçu : la bulle est sous la souris ($([W]::Sous($xc, $yc)) en $xc,$yc ; bulle $(if ($hb -ne [IntPtr]::Zero -and [W]::IsWindowVisible($hb)) { [W]::Rect($hb) } else { 'cachée' }), visée d'abord $($b -join ','), fond $([W]::Rect($fondDock)), premier plan $([W]::ProcessusEtClasse([W]::GetForegroundWindow())))" }
      Verifier (Attendre { (FenetresPaint).Count -eq $n - 1 } 5000) "croix de l'aperçu : une fenêtre de Paint fermée ($n → $((FenetresPaint).Count))"
    } else { Verifier $false 'survol de Paint : l''aperçu reparaît pour la croix' }
    [W]::Aller($c.M, $r[1] - 200); Start-Sleep -Milliseconds 600
    # Dernière ligne du menu : « Fermer les fenêtres ».
    [W]::ClicDroit($c.M, $ym)
    Verifier (Attendre { [W]::Visible('Design.Menu') -ne [IntPtr]::Zero -and [W]::IsWindowVisible([W]::Visible('Design.Menu')) } 2000) 'clic droit sur Paint : son menu s''ouvre'
    [W]::Touche(0x26); [W]::Touche(0x0D)
    Verifier (Attendre { (FenetresPaint).Count -eq 0 } 10000) "menu de Paint, dernière ligne : toutes ses fenêtres fermées (restantes : $((FenetresPaint).Count))"
  }
} else { 'Non vérifié : gestes du dock sur Paint (Paint était déjà ouverte)' }
# Glisser une icône change sa place ; on la remet ensuite.
$cp = CaseDe $PAINT; $ct = CaseDe $TERMINAL
if ($cp -and $ct) {
  $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
  [W]::Glisser($cp.M, $ym, (PointDeDepot $cp $ct $true), $ym)
  Verifier (Attendre { $o = Ordre; [array]::IndexOf($o, $TERMINAL) -lt [array]::IndexOf($o, $PAINT) } 3000) 'icône de Paint glissée après Terminal : l''ordre change'
  Start-Sleep -Milliseconds 500; $cp = CaseDe $PAINT; $ct = CaseDe $TERMINAL
  [W]::Glisser($cp.M, $ym, (PointDeDepot $cp $ct $false), $ym)
  Verifier (Attendre { $o = Ordre; [array]::IndexOf($o, $PAINT) -lt [array]::IndexOf($o, $TERMINAL) } 3000) 'icône de Paint ramenée avant Terminal : l''ordre revient'
} else { Verifier $false 'le dock note les places de Paint et de Terminal' }
# Étirer le bord agrandit le dock et enregistre la taille ; on la remet ensuite.
function TailleDock { $l = LignesDe $reglages | Select-String -Pattern '^dock\.taille=(\d+)' | Select-Object -Last 1; if ($l) { [int]$l.Matches[0].Groups[1].Value } else { 48 } }
$r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2); $t0 = TailleDock
[W]::Glisser($r[2] - 2, $ym, $r[2] + 160, $ym)
Verifier (Attendre { (TailleDock) -gt $t0 } 3000) "bord du dock étiré : les icônes grandissent ($t0 → $(TailleDock))"
$r2 = FondAuRepos
Verifier ($r2[2] - $r2[0] -gt $r[2] - $r[0]) "bord du dock étiré : le dock s'élargit ($($r[2] - $r[0]) → $($r2[2] - $r2[0]))"
$t1 = TailleDock
[W]::Glisser($r2[2] - 2, [int](($r2[1] + $r2[3]) / 2), $r2[2] - 160, [int](($r2[1] + $r2[3]) / 2))
Verifier (Attendre { (TailleDock) -lt $t1 } 3000) "bord du dock ramené : les icônes rapetissent ($t1 → $(TailleDock))"
$r = FondAuRepos   # la disposition n'est notée qu'au repos
$l = (DernierDe $journal 'Dock : disposition').Line
if ($l -match 'séparateur (\d+)') {
  $xs = [int]$Matches[1]; $ym = [int](($r[1] + $r[3]) / 2); $t0 = TailleDock
  [W]::Glisser($xs, $ym, $xs, $ym - 60)
  Verifier (Attendre { (TailleDock) -gt $t0 } 3000) "séparateur tiré vers le haut : les icônes grandissent ($t0 → $(TailleDock))"
  $t1 = TailleDock; $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
  $l = (DernierDe $journal 'Dock : disposition').Line
  if ($l -match 'séparateur (\d+)') { $xs = [int]$Matches[1] }

  [W]::Glisser($xs, $ym, $xs, $ym + 60)
  Verifier (Attendre { (TailleDock) -lt $t1 } 3000) "séparateur tiré vers le bas : les icônes rapetissent ($t1 → $(TailleDock))"
} else { 'Non vérifié : séparateur du dock (aucune application ouverte hors des épingles)' }
# Double-clic sur le bord : la taille d'origine, puis celle d'avant.
$r = FondAuRepos; [W]::Glisser($r[2] - 2, [int](($r[1] + $r[3]) / 2), $r[2] + 90, [int](($r[1] + $r[3]) / 2))
if (-not (Attendre { (TailleDock) -ne 48 } 1500)) { $r = FondAuRepos; [W]::Glisser($r[2] - 2, [int](($r[1] + $r[3]) / 2), $r[2] + 60, [int](($r[1] + $r[3]) / 2)); $null = Attendre { (TailleDock) -ne 48 } 1500 }
$t0 = TailleDock; $r = FondAuRepos; Start-Sleep -Milliseconds 600
[W]::Clic($r[2] - 2, [int](($r[1] + $r[3]) / 2)); [W]::Clic($r[2] - 2, [int](($r[1] + $r[3]) / 2))
Verifier ($t0 -ne 48 -and (Attendre { (TailleDock) -eq 48 } 3000)) "double-clic sur le bord du dock : taille d'origine ($t0 → $(TailleDock))"
$r = FondAuRepos; Start-Sleep -Milliseconds 600
[W]::Clic($r[2] - 2, [int](($r[1] + $r[3]) / 2)); [W]::Clic($r[2] - 2, [int](($r[1] + $r[3]) / 2))
Verifier (Attendre { (TailleDock) -eq $t0 } 3000) "second double-clic : la taille de l'utilisateur revient ($(TailleDock))"
# Au clavier : Win+T entre dans le dock, Tab passe à la barre du haut, Échap rend la main.
$null = FondAuRepos; $avant = [W]::GetForegroundWindow()
[W]::Combinaison(0x5B, 0x54)
Verifier (Attendre { [W]::GetForegroundWindow() -eq $dock } 2000) 'Win+T : le dock prend le clavier'
[W]::Touche(0x27); [W]::Touche(0x09)
Verifier (Attendre { [W]::GetForegroundWindow() -eq (Fenetre 'Design.Barre') } 2000) 'Tab : la barre du haut prend le clavier'
[W]::Touche(0x1B)
Verifier (Attendre { [W]::GetForegroundWindow() -eq $avant } 2000) "Échap : l'application d'avant reprend le clavier"
[W]::Combinaison(0x5B, 0x42)
Verifier (Attendre { [W]::GetForegroundWindow() -eq (Fenetre 'Design.Barre') } 2000) 'Win+B : la barre du haut prend le clavier'
Verifier ([W]::RacineSous(960, 15) -eq (Fenetre 'Design.Capsule')) 'Win+B : l''île reste devant la barre'
[W]::Touche(0x1B)
$null = Attendre { [W]::GetForegroundWindow() -eq $avant } 2000

}
if (Section '11 ter') {
# 11 ter. Animations et rangement du dock. La taille des icônes vient de changer : on la relit.
$case = TailleDock
function MenuDuFond([int]$ligne) {
  $f = FondAuRepos   # au repos : une application fermée juste avant fait glisser le dock
  [W]::ClicDroit($f[0] + 2, [int](($f[1] + $f[3]) / 2))
  if (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Menu')) } 2000) {
    # Aucune ligne n'est choisie à l'ouverture : la première flèche prend la ligne 0.
    $m = Fenetre 'Design.Menu'
    [W]::Aller(960, 600); Start-Sleep -Milliseconds 150
    for ($i = 0; $i -le $ligne; $i++) { [W]::PostMessage($m, 0x100, [IntPtr]0x28, [IntPtr]::Zero) | Out-Null }
    [W]::PostMessage($m, 0x100, [IntPtr]0x0D, [IntPtr]::Zero) | Out-Null
  }
}
[W]::Aller(960, 600); Start-Sleep -Milliseconds 600
$r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2); $largeurRepos = $r[2] - $r[0]
$ct = CaseDe $TERMINAL
if ($ct) {
  # Agrandissement : l'icône dépasse du fond, qui s'élargit sans grandir en hauteur.
  [W]::Aller($ct.M, 1078); [W]::Survoler($ct.M, 1078, $ct.M, $ym); Start-Sleep -Milliseconds 450
  $d = RectDe $dock; $f = RectDe $fondDock
  Verifier ($d[1] -le $f[1] - [int]($case * .8)) "agrandissement : l'icône survolée dépasse au-dessus du dock ($([W]::Rect($dock)) sur $([W]::Rect($fondDock)))"
  Verifier (($f[2] - $f[0]) -gt $largeurRepos + $case) "agrandissement : le dock s'élargit ($largeurRepos → $($f[2] - $f[0]))"
  Verifier ($f[1] -eq $r[1] -and $f[3] -eq $r[3]) "agrandissement : le fond garde sa hauteur ($([W]::Rect($fondDock)))"
  # L'effet tient jusqu'en haut des icônes agrandies : on vise la moitié de ce qui dépasse.
  $yHaut = $f[1] - [int]($case * (1.6 - 1) * 0.84 / 2)

  [W]::Survoler($ct.M, $ym, $ct.M, $yHaut); Start-Sleep -Milliseconds 300
  Verifier ((RectDe $dock)[1] -le $f[1] - [int]($case * .8)) "agrandissement : la souris montée sur l'icône agrandie, au-dessus du fond, la garde agrandie (sous la souris : $([W]::Sous($ct.M, $yHaut)))"
  # La souris s'en va : tout revient au repos.
  [W]::Survoler($ct.M, $yHaut, $ct.M, 600)
  Verifier (Attendre { (DockSurFond ([W]::Rect($dock)) ([W]::Rect($fondDock))) -and ((RectDe $fondDock)[2] - (RectDe $fondDock)[0]) -eq $largeurRepos } 1500) "souris partie : le dock revient au repos ($([W]::Rect($dock)) / $([W]::Rect($fondDock)))"
  # Désactivé par le menu, il n'y a plus d'agrandissement ; puis réactivé.
  MenuDuFond 1
  Verifier (Attendre { (LignesDe $reglages) -contains 'dock.agrandissement=100' } 2000) 'menu du dock, deuxième ligne : agrandissement désactivé et gardé'
  [W]::Aller($ct.M, 1078); [W]::Survoler($ct.M, 1078, $ct.M, $ym); Start-Sleep -Milliseconds 450
  Verifier ((DockSurFond ([W]::Rect($dock)) ([W]::Rect($fondDock)))) "agrandissement désactivé : le survol ne grandit plus rien ($([W]::Rect($dock)))"
  MenuDuFond 1
  Verifier (Attendre { (LignesDe $reglages) -contains 'dock.agrandissement=160' } 2000) 'menu du dock : agrandissement réactivé (160 %)'
  [W]::Aller(960, 600); Start-Sleep -Milliseconds 500
} else { Verifier $false 'le dock note la place de Terminal' }

# Applications ouvertes non épinglées : toujours au bout du dock. Glissées parmi les épingles, elles sont
# épinglées ; reposées à leur place, non.
$fr = New-Object System.Windows.Forms.Form; $fr.Text = 'Essai de rangement'; $fr.ShowInTaskbar = $true
$fr.StartPosition = 'Manual'; $fr.Bounds = [System.Drawing.Rectangle]::new(200, 200, 400, 200)
$fr.Show(); for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Milliseconds 50; [System.Windows.Forms.Application]::DoEvents() }
$carte = Start-Process charmap.exe -PassThru
try {
  function APlace([string]$id) {
    # Côté du séparateur : -1 à gauche, 1 à droite, 0 absent.
    $l = (DernierDe $journal 'Dock : disposition').Line
    $s = if ($l -match 'séparateur (\d+)') { [int]$Matches[1] } else { -1 }
    foreach ($p in ($l -split ' \| ')) { if ($p -match '^(.+) (\d+)-(\d+) (\d+)$' -and $Matches[1] -eq $id) { if ($s -ge 0 -and [int]$Matches[2] -lt $s) { return -1 } else { return 1 } } }
    0
  }
  # Cases au repos, de gauche à droite.
  function Cases {
    FondAuRepos | Out-Null
    $l = (DernierDe $journal 'Dock : disposition').Line
    $e = @(Ordre)
    @(($l -split ' \| ') | Where-Object { $_ -match '^(.+) (\d+)-(\d+) (\d+)$' } | ForEach-Object { $null = $_ -match '^(.+) (\d+)-(\d+) (\d+)$'; [pscustomobject]@{ Id = $Matches[1]; G = [int]$Matches[2]; D = [int]$Matches[3]; M = [int](([int]$Matches[2] + [int]$Matches[3]) / 2); Epingle = $e -contains $Matches[1] } } | Sort-Object G)
  }
  $ouvertes = @()
  Attendre { $script:ouvertes = @(Cases | Where-Object { -not $_.Epingle }); $script:ouvertes.Count -ge 2 } 5000 | Out-Null
  if ($ouvertes.Count -ge 2) {
    $premiere = $ouvertes[0].Id; $seconde = $ouvertes[1].Id
    $c = @(Cases); $finEpingles = ($c | Where-Object { $_.Epingle } | Measure-Object D -Maximum).Maximum
    # Les cases se touchent : « après » veut dire à partir de la fin de l'autre.
    Verifier (@($ouvertes | Where-Object { $_.G -lt $finEpingles -or (APlace $_.Id) -ne 1 }).Count -eq 0) "applications ouvertes non épinglées au bout du dock, après toutes les épingles ($(($c | ForEach-Object { $_.Id + $(if ($_.Epingle) { '*' } else { '' }) }) -join ', '))"
    # Épingle lâchée tout au bout : rangée après les épingles, sans épingler les applications ouvertes.
    $ct = CaseDe $TERMINAL; $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
    [W]::Glisser($ct.M, $ym, (PointDeDepot $ct $ouvertes[-1] $true), $ym)
    Verifier (Attendre { $o = @(Ordre); $o[-1] -eq $TERMINAL -and -not ($o -contains $premiere) -and -not ($o -contains $seconde) } 3000) "Terminal lâché au bout du dock : dernière épingle, « $premiere » et « $seconde » restent non épinglées (épingles : $((Ordre) -join ', '))"
    Verifier (Attendre { $t = CaseDe $TERMINAL; $p = CaseDe $premiere; $t -and $p -and $t.D -le $p.G } 3000) 'le dock montre Terminal avant les applications ouvertes'
    # Application ouverte glissée après Paint : épinglée là.
    $cp = CaseDe $PAINT; $c1 = CaseDe $premiere; $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
    [W]::Glisser($c1.M, $ym, (PointDeDepot $c1 $cp $true), $ym)
    Verifier (Attendre { $o = @(Ordre); $i = [array]::IndexOf($o, $PAINT); $i -ge 0 -and $o[$i + 1] -eq $premiere } 3000) "« $premiere » glissée après Paint : épinglée là (épingles : $((Ordre) -join ', '))"
    # Sortie du dock : elle revient au bout, non épinglée.
    $c1 = CaseDe $premiere; $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
    if ($c1) { [W]::Glisser($c1.M, $ym, $c1.M, $ym - 250) }
    Verifier (Attendre { -not ((Ordre) -contains $premiere) } 3000) "« $premiere » sortie du dock : retirée des épingles ($((Ordre) -join ', '))"
    # Application ouverte reposée à sa place : toujours non épinglée.
    $c2 = CaseDe $seconde; $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
    if ($c2) { [W]::Glisser($c2.M, $ym, $c2.M + 3, $ym) }
    Start-Sleep -Milliseconds 600
    Verifier (-not ((Ordre) -contains $seconde)) "« $seconde » reposée parmi les ouvertes : reste non épinglée ($((Ordre) -join ', '))"
  } else { Verifier $false "deux applications ouvertes non épinglées dans le dock ($($ouvertes.Count))" }
  # Section de gauche : Terminal y entre, puis revient. Non vérifié s'il n'y a pas d'épingle à gauche.
  $o = @(Ordre); $s = [array]::IndexOf($o, '|')
  if ($s -ge 1) {
    $gauche = $o[$s - 1]
    function CoteDe([string]$id) { $o = @(Ordre); $i = [array]::IndexOf($o, $id); $j = [array]::IndexOf($o, '|'); if ($i -lt 0 -or $j -lt 0) { 0 } elseif ($i -lt $j) { -1 } else { 1 } }
    $ct = CaseDe $TERMINAL; $cg = CaseDe $gauche; $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
    if ($ct -and $cg) { [W]::Glisser($ct.M, $ym, (PointDeDepot $ct $cg $false), $ym) }
    Verifier (Attendre { (CoteDe $TERMINAL) -eq -1 } 3000) "Terminal lâché devant « $gauche » : épinglé dans la section de gauche (épingles : $((Ordre) -join ', '))"
    Verifier (Attendre { FondAuRepos | Out-Null; (APlace $TERMINAL) -eq -1 } 3000) 'le dock montre Terminal à gauche du séparateur'
    $ct = CaseDe $TERMINAL; $cp = CaseDe $PAINT; $r = FondAuRepos; $ym = [int](($r[1] + $r[3]) / 2)
    if ($ct -and $cp) { [W]::Glisser($ct.M, $ym, (PointDeDepot $ct $cp $true), $ym) }
    Verifier (Attendre { FondAuRepos | Out-Null; (CoteDe $TERMINAL) -eq 1 -and (APlace $TERMINAL) -eq 1 } 3000) "Terminal lâché après Paint : revenu dans la section principale (épingles : $((Ordre) -join ', '))"
  } else { Write-Host 'Non vérifié : section de gauche du dock sans épingle sur ce poste' }

} finally {
  $fr.Close(); $fr.Dispose()
  if ($carte -and -not $carte.HasExited) { $carte.CloseMainWindow() | Out-Null; if (-not $carte.WaitForExit(3000)) { $carte.Kill() } }
}
[W]::Aller(960, 600)

# Une fenêtre qui clignote fait bondir son icône, sauf si elle est au premier plan. On ne juge que la fenêtre
# de l'essai.
$soi = (Get-Process -Id $PID).Path; $nomSoi = (Get-Item $soi).VersionInfo.FileDescription
# Témoin : une fenêtre à nous reçoit les mêmes avis de Windows que Design. S'il n'a rien reçu, Windows n'a rien envoyé
# et Design n'est pas en cause.
if (-not ('TemoinAlerte' -as [type])) {
Add-Type -ReferencedAssemblies System.Windows.Forms @'
using System; using System.Runtime.InteropServices; using System.Windows.Forms;
public class TemoinAlerte : NativeWindow, IDisposable {
  [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
  readonly int message = RegisterWindowMessage("SHELLHOOK");
  public IntPtr Derniere;
  public TemoinAlerte() { CreateHandle(new CreateParams { Caption = "Temoin d'alerte" }); RegisterShellHookWindow(Handle); }
  protected override void WndProc(ref Message m) { if (m.Msg == message && ((int)(long)m.WParam & 0xFFFF) == 0x8006) Derniere = m.LParam; base.WndProc(ref m); }
  public void Dispose() { DeregisterShellHookWindow(Handle); DestroyHandle(); }
}
'@
}
$temoin = New-Object TemoinAlerte
$fa = New-Object System.Windows.Forms.Form; $fa.Text = 'Essai d''alerte'; $fa.ShowInTaskbar = $true
$fa.StartPosition = 'Manual'; $fa.Bounds = [System.Drawing.Rectangle]::new(300, 300, 400, 200)
$fa.Show(); for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Milliseconds 50; [System.Windows.Forms.Application]::DoEvents() }
$fb = New-Object System.Windows.Forms.Form; $fb.Text = 'Essai au premier plan'; $fb.ShowInTaskbar = $true
$fb.StartPosition = 'Manual'; $fb.Bounds = [System.Drawing.Rectangle]::new(800, 300, 400, 200)
try {
  $fb.Show(); $fb.Activate(); for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Milliseconds 50; [System.Windows.Forms.Application]::DoEvents() }
  Verifier ([W]::GetForegroundWindow() -eq $fb.Handle) 'une autre fenêtre a le premier plan avant l''alerte'
  # Une fenêtre jamais montrée qui clignote ne paraît ni dans le dock ni dans l'île.
  $fc = New-Object System.Windows.Forms.Form; $fc.Text = 'Essai d''alerte cachée'; $fc.ShowInTaskbar = $true
  $n = (LignesDe $journal).Count
  [W]::Clignoter($fc.Handle, 3); Pomper 1000
  Verifier (-not (LignesDepuis $journal $n | Select-String "Dock : alerte de $([regex]::Escape($soi))|« $nomSoi » demande l'attention" -Quiet)) "fenêtre cachée qui clignote : ni le dock ni l'île ne l'annoncent ($(JournalDepuis $n))"
  $fc.Dispose()
  # Windows ne prévient pas toujours : on redemande, trois fois au plus, tant que le témoin n'a rien vu.
  for ($essai = 0; $essai -lt 3 -and $temoin.Derniere -ne $fa.Handle; $essai++) {
  $n = (LignesDe $journal).Count
  $f = RectDe $fondDock; $plusHaut = 9999
  [W]::Clignoter($fa.Handle, 3)
  $t = Get-Date
  while (((Get-Date) - $t).TotalMilliseconds -lt 1200) { $plusHaut = [math]::Min($plusHaut, (RectDe $dock)[1]); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 15 }
  }
  if ($temoin.Derniere -ne $fa.Handle) { Write-Host "Non jugé : section $script:sectionEnCours, « fenêtre qui demande l'attention » : Windows n'a envoyé aucune alerte, le témoin de l'essai n'a rien reçu non plus."; $script:nonJuges++ }
  else {
  Verifier (LignesDepuis $journal $n | Select-String "Dock : alerte de $([regex]::Escape($soi))" -Quiet) "fenêtre qui demande l'attention : le dock la voit (premier plan à l'essai : $([W]::GetForegroundWindow() -eq $fb.Handle) ; $(JournalDepuis $n))"
  Verifier (LignesDepuis $journal $n | Select-String "« $nomSoi » demande l'attention" -Quiet) 'fenêtre qui demande l''attention : l''île l''annonce'
  Verifier ($plusHaut -le $f[1] - [int]($case * .6)) "fenêtre qui demande l'attention : son icône bondit au-dessus du dock (sommet $plusHaut, fond $($f[1]))"
  }
  $temoin.Dispose()
  Verifier (Attendre { (DockSurFond ([W]::Rect($dock)) ([W]::Rect($fondDock))) } 3000) 'après l''alerte : le dock revient au repos'
  # La fenêtre au premier plan clignote : rien ne bondit.
  $n = (LignesDe $journal).Count
  [W]::Clignoter($fb.Handle, 2); Start-Sleep -Milliseconds 800
  Verifier (-not (LignesDepuis $journal $n | Select-String "Dock : alerte de $([regex]::Escape($soi))" -Quiet)) 'fenêtre déjà au premier plan qui clignote : aucune alerte'
} finally { $fa.Close(); $fa.Dispose(); $fb.Close(); $fb.Dispose() }
[W]::Aller(960, 600)

# Masquage automatique : le dock glisse hors de l'écran, puis revient.
MenuDuFond 0
Verifier (Attendre { (LignesDe $reglages) -contains 'dock.masquage=1' } 2000) 'masquage activé par le menu du fond'
[W]::Aller(960, 600)
$hauts = @(); $t = Get-Date
while (((Get-Date) - $t).TotalMilliseconds -lt 1500) { if ([W]::IsWindowVisible($dock)) { $hauts += (RectDe $fondDock)[1] }; Start-Sleep -Milliseconds 8 }
$milieux = @($hauts | Where-Object { $_ -gt $r[1] + 4 -and $_ -lt 1080 - 4 } | Select-Object -Unique)
Verifier ($milieux.Count -ge 2 -and -not [W]::IsWindowVisible($dock)) "masquage : le dock glisse vers le bas avant de disparaître ($($milieux.Count) positions intermédiaires)"
[W]::Aller(960, 1079)
$hauts = @(); $t = Get-Date
while (((Get-Date) - $t).TotalMilliseconds -lt 800) { if ([W]::IsWindowVisible($dock)) { $hauts += (RectDe $fondDock)[1] }; Start-Sleep -Milliseconds 8 }
$milieux = @($hauts | Where-Object { $_ -gt $r[1] + 4 -and $_ -lt 1080 - 4 } | Select-Object -Unique)
Verifier ($milieux.Count -ge 2 -and (RectDe $fondDock)[1] -eq $r[1]) "masquage : le dock remonte en glissant jusqu'à sa place ($($milieux.Count) positions intermédiaires, haut $((RectDe $fondDock)[1]))"
MenuDuFond 0
Verifier (Attendre { (LignesDe $reglages) -contains 'dock.masquage=0' } 2000) 'masquage désactivé par le menu du fond'
[W]::Aller(960, 600)

}
if (Section '11 quater') {
# 11 quater. Île : au repos, masquée puis remontrée, ouverte sur les activités, lecture et pause. Sa forme se
# lit sur l'écran : largeur de la bande sombre devant une fenêtre blanche.
$capsule = Fenetre 'Design.Capsule'
Verifier ($capsule -ne [IntPtr]::Zero -and [W]::IsWindowVisible($capsule)) 'l''île est affichée'
$cx = [int]([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width / 2)
$ySous = 4 + 11; $yOuverte = 4 + 56
$blanc = New-Object System.Windows.Forms.Form; $blanc.Text = 'Fond de la capsule'; $blanc.FormBorderStyle = 'None'; $blanc.StartPosition = 'Manual'
$blanc.Bounds = [System.Drawing.Rectangle]::new(0, 0, [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width, 300); $blanc.BackColor = 'White'
function IleVide { $l = [W]::LargeurSombre($cx, $ySous); $l -ge 129 -and $l -le 135 }
# Attend que l'île soit vide. L'activité d'une autre application peut l'occuper : on lui laisse 10 s, puis le
# contrôle est « non vérifié ».
function AutreSurIle([int]$n) {
  $lignes = @(LignesDe $journal); $depuis = @(LignesDepuis $journal $n)
  $etat = @($depuis | Where-Object { $_ -match ' Capsule : ' }) | Select-Object -Last 1
  # Rien de noté depuis le repère : l'île garde son état d'avant.
  if (-not $etat) { $etat = @($lignes | Where-Object { $_ -match ' Capsule : ' }) | Select-Object -Last 1 }
  if ($etat -match 'alerte \(notification\)$') { $m = @($depuis | Where-Object { $_ -match ' Île : notification de ' }) | Select-Object -Last 1 }
  elseif ($etat -match '\(attention\)$') { $m = @($lignes | Where-Object { $_ -match " Île : « .+ » demande l'attention" }) | Select-Object -Last 1 }
  else { return $null }
  if (($m -match ' Île : notification de (.+?)( gardée.*)?$' -or $m -match " Île : « (.+) » demande l'attention") -and $Matches[1] -notmatch 'PowerShell|Essai') { return $Matches[1] }
  $null
}
function IleRevientVide([int]$n, [int]$ms, [string]$quoi) {
  if (Attendre { IleVide } $ms) { Verifier $true $quoi; return }
  $autre = AutreSurIle $n
  if ($autre -and (Attendre { IleVide } 10000)) { Verifier $true $quoi; return }
  if ($autre) { Write-Host "Non vérifié : $quoi : l'île montre une activité de « $autre », hors de l'essai ($(IleDepuis $n))"; return }
  Verifier $false "$quoi ($([W]::LargeurSombre($cx, $ySous)) px ; $(IleDepuis $n))"
}
function IleMontree { [W]::IsWindowVisible((Fenetre 'Design.Capsule')) -and (IleVide) }
# Si un contrôle échoue pendant l'activité d'une autre application, la section s'arrête en « non jugé » (code
# 3).
function VerifierIle($condition, [string]$quoi) {
  if (-not [bool]$condition) {
    $autre = AutreSurIle $nIle
    if ($autre) { Write-Host "Non jugé : section 11 quater, « $quoi » : l'île montre une activité de « $autre », hors de l'essai ; la régler, puis rejouer."; $script:nonJuges++; break ile }
  }
  Verifier $condition $quoi
}
function Regle([string]$ligne) { (LignesDe $reglages) -contains $ligne }
# « Masquer » est la dernière ligne du menu de l'île.
function MasquerIle {
  [W]::Aller($cx, $ySous); Start-Sleep -Milliseconds 100
  if (-not (Viser $cx $ySous (Fenetre 'Design.Capsule') "clic droit sur l'île")) { return }
  [W]::ClicDroit($cx, $ySous)
  if (-not (Attendre { [W]::IsWindowVisible([W]::Visible('Design.Menu')) } 2000)) { Verifier $false 'clic droit sur l''île : son menu s''ouvre'; return }
  ChoisirDernier
  Verifier (Attendre { -not [W]::IsWindowVisible((Fenetre 'Design.Capsule')) -and [W]::LargeurSombre($cx, $ySous) -eq 0 } 2000) "« Masquer l'île active » : l'île disparaît, sa place est vide ($([W]::LargeurSombre($cx, $ySous)) px)"
  Verifier (Attendre { Regle 'ile.affichee=0' } 2000) 'île masquée : réglage gardé'
  [W]::Aller($cx, 400); Pomper 400
}
$devant = New-Object System.Windows.Forms.Form; $devant.Text = 'Essai de la capsule'; $devant.StartPosition = 'Manual'
$devant.Bounds = [System.Drawing.Rectangle]::new(200, 500, 420, 260)
$lecteur = $null
# Clique la fenêtre si elle est bien sous la souris.
function Devant([System.Windows.Forms.Form]$f, [int]$x, [int]$y) {
  for ($k = 0; $k -lt 3 -and [W]::GetForegroundWindow() -ne $f.Handle; $k++) {
    [W]::Aller($x, $y); if ([W]::RacineSous($x, $y) -eq $f.Handle) { [W]::Clic($x, $y) }; Pomper 300
  }
  [W]::GetForegroundWindow() -eq $f.Handle
}
function CliquerCapsule([int]$x, [int]$y) {
  [W]::Aller($x, $y); Start-Sleep -Milliseconds 100
  if (-not (Viser $x $y (Fenetre 'Design.Capsule') 'clic sur la capsule')) { return }
  [W]::Clic($x, $y); Pomper 150
}
$nIle = Marque
try { :ile do {
  $blanc.Show(); $devant.Show(); Pomper 400
  [void](Devant $devant 400 600)
  VerifierIle (Attendre { IleVide } 3000) "sans lecture : île vide de 132 px dans la barre ($([W]::LargeurSombre($cx, $ySous)) px)"
  [void](Devant $blanc 1600 200); Pomper 400
  VerifierIle (IleVide) "fenêtre au premier plan sous la barre : l'île reste à sa place ($([W]::LargeurSombre($cx, $ySous)) px)"
  [void](Devant $devant 400 600)

  # Masquée, l'île ne réagit ni au survol ni au clic.
  MasquerIle
  $a = [W]::Points($cx - 70, 4, $cx + 70, 27)
  [W]::Aller($cx, $ySous); Pomper 500
  VerifierIle ([W]::Differents($a, [W]::Points($cx - 70, 4, $cx + 70, 27)) -eq 0) 'île masquée : sa place reste vide au survol'
  if ([W]::RacineSous($cx, $ySous) -eq $barre) { [W]::Clic($cx, $ySous); Pomper 400 }
  VerifierIle (-not [W]::IsWindowVisible((Fenetre 'Design.Capsule')) -and (Regle 'ile.affichee=0')) 'île masquée : un clic sur sa place ne la rend pas'
  [W]::Aller($cx, 400); Pomper 200
  # Première ligne du sous-menu « Design ».
  [W]::Cliquer($barre, 25, 15)
  if (Attendre { [W]::IsWindowVisible([W]::Visible('Design.Menu')) } 2000) {
    $m = [W]::Visible('Design.Menu')
    foreach ($vk in 0x26, 0x27, 0x0D) { [W]::PostMessage($m, 0x100, [IntPtr]$vk, [IntPtr]::Zero) | Out-Null }
  } else { VerifierIle $false 'le menu système s''ouvre' }
  VerifierIle (Attendre { IleMontree } 2000) "menu système, « Île active » : l'île revient ($([W]::LargeurSombre($cx, $ySous)) px)"
  VerifierIle (Attendre { Regle 'ile.affichee=1' } 2000) 'île rouverte : réglage gardé'
  [void](Devant $devant 400 600)

  # Sans rien en cours, l'île s'ouvre sur les activités ; Échap la ferme.
  $n = (LignesDe $journal).Count
  CliquerCapsule $cx $ySous
  VerifierIle (Attendre { $l = [W]::LargeurSombre($cx, $yOuverte); $l -ge 416 -and $l -le 424 } 3000) "clic : la capsule s'ouvre sur 420 px ($([W]::LargeurSombre($cx, $yOuverte)) px)"
  VerifierIle ([W]::GetForegroundWindow() -eq (Fenetre 'Design.Capsule')) 'capsule ouverte : elle a la main (Échap, clic ailleurs)'
  VerifierIle (Attendre { @(LignesDepuis $journal $n) -match 'Capsule : ouverte sur les activités \(' } 2000) "rien en cours : ouverte sur les activités ($(IleDepuis $n))"
  # Il n'y a plus d'onglets sous l'île : on n'y voit que le fond blanc. La forme grandit avec le nombre
  # d'activités, lu au journal : ce que le poste vient de recevoir s'y ajoute.
  $listee = [string](@(LignesDepuis $journal $n | Where-Object { $_ -match 'Capsule : ouverte sur les activités \((.+)\)$' }) | Select-Object -Last 1)
  $nbListees = if ($listee -match 'ouverte sur les activités \((.+)\)$' -and $Matches[1] -ne 'rien') { [Math]::Min(3, @($Matches[1] -split ', ').Count) } else { 1 }
  $yDessous = 4 + [Math]::Min(168, 112 + ($nbListees - 1) * 40) + 28 - 12
  VerifierIle (Attendre { [W]::LargeurSombre($cx + 120, $yDessous) -eq 0 } 2000) "île ouverte : aucun onglet sous la forme ($([W]::LargeurSombre($cx + 120, $yDessous)) px sombres à $yDessous, $nbListees activité(s))"
  VerifierIle (@(@(LignesDepuis $journal $n) -match 'minuteur').Count -eq 0) 'île ouverte : aucun minuteur'
  [W]::Touche(0x1B)
  IleRevientVide $n 3000 "Échap : capsule vide"

  # Le lecteur d'essai ouvre une vraie session, volume coupé.
  $essais = @((Join-Path (Split-Path -Parent $Exe) 'Essais.exe'), (Join-Path (Split-Path -Parent $PSScriptRoot) 'sortie\Essais.exe')) | Where-Object { Test-Path $_ } | Select-Object -First 1
  if (-not $essais) { 'Non vérifié : capsule en lecture (Essais.exe absent)' }
  else {
    $lecteur = Start-Process -FilePath $essais -ArgumentList '/lecteur', '40' -WindowStyle Hidden -PassThru
    VerifierIle (Attendre { $l = [W]::LargeurSombre($cx, $ySous); $l -ge 181 -and $l -le 187 } 6000) "session de lecture de Windows : capsule en lecture, 184 px ($([W]::LargeurSombre($cx, $ySous)) px)"
    # Sans pochette, l'égaliseur prend la teinte la plus claire de l'accent (AccentLight3).
    $clair = [Windows.UI.ViewManagement.UISettings, Windows.UI.ViewManagement, ContentType = WindowsRuntime]::new().GetColorValue([Windows.UI.ViewManagement.UIColorType]::AccentLight3)
    VerifierIle (Attendre { [W]::Couleurs($cx + 92 - 7 - 4 - 18, $ySous - 8, $cx + 92 - 7, $ySous + 8, $clair.R, $clair.G, $clair.B) -gt 6 } 2000) 'égaliseur dessiné à droite de la capsule'
    $a = [W]::Points($cx + 92 - 30, 6, $cx + 92, 24); Start-Sleep -Milliseconds 300
    VerifierIle ([W]::Differents($a, [W]::Points($cx + 92 - 30, 6, $cx + 92, 24)) -gt 0) 'égaliseur animé pendant la lecture'
    CliquerCapsule $cx $ySous
    VerifierIle (Attendre { $l = [W]::LargeurSombre($cx, $yOuverte); $l -ge 416 -and $l -le 424 } 3000) 'capsule ouverte sur la lecture'
    $n = (LignesDe $journal).Count
    CliquerCapsule ($cx + 210 - 18 - 108 + 32 + 6 + 16) $yOuverte
    VerifierIle (Attendre { @(LignesDepuis $journal $n) -match 'Médias : pause de « Essai de la capsule »' } 3000) 'pause depuis la capsule : Windows la rapporte'
    [W]::Touche(0x1B)
    # En pause, même largeur et égaliseur immobile.
    VerifierIle (Attendre { $l = [W]::LargeurSombre($cx, $ySous); $l -ge 181 -and $l -le 187 } 4000) "en pause : l'île garde la lecture, 184 px ($([W]::LargeurSombre($cx, $ySous)) px)"
    Start-Sleep -Milliseconds 600
    $a = [W]::Points($cx + 92 - 30, 6, $cx + 92, 24); Start-Sleep -Milliseconds 300
    VerifierIle ([W]::Differents($a, [W]::Points($cx + 92 - 30, 6, $cx + 92, 24)) -eq 0) 'en pause : égaliseur immobile'
    VerifierIle ([W]::Couleurs($cx + 92 - 7 - 4 - 18, $ySous - 8, $cx + 92 - 7, $ySous + 8, $clair.R, $clair.G, $clair.B) -eq 0) 'en pause : égaliseur atténué'
    # Deux lecteurs : « Lecture sur » passe de l'un à l'autre, puis un clic au milieu de la piste demande la
    # moitié de la durée.
    $second = Start-Process -FilePath $essais -ArgumentList '/lecteur', '40', 'musique', '"Essai B"' -WindowStyle Hidden -PassThru
    try {
      VerifierIle (Attendre { @(LignesDepuis $journal $n) -match '2 sessions' } 6000) 'second lecteur : l''île voit deux sessions'
      $change = $false
      foreach ($ligne in 1, 2) {
        if ($change) { break }
        $n = (LignesDe $journal).Count
        [W]::Aller($cx, $ySous); Start-Sleep -Milliseconds 100
        if ([W]::RacineSous($cx, $ySous) -ne (Fenetre 'Design.Capsule')) { VerifierIle $false "clic droit sur l'île : elle est sous la souris ($([W]::Sous($cx, $ySous)))"; break }
        [W]::ClicDroit($cx, $ySous)
        if (-not (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Menu')) } 2000)) { VerifierIle $false 'clic droit sur l''île : son menu s''ouvre'; break }
        $rm = RectDe (Fenetre 'Design.Menu'); $ligneH = 27
        [W]::Deplacer($cx, $ySous, $rm[0] + 60, $rm[1] + 5 + [int]($ligneH / 2))
        if (-not (Attendre { [W]::IsWindowVisible((Fenetre 'Design.SousMenu')) } 1500)) { VerifierIle $false '« Lecture sur » : son sous-menu s''ouvre au survol'; break }
        $rs = RectDe (Fenetre 'Design.SousMenu')
        $ys = $rs[1] + 5 + [int](($ligne - .5) * $ligneH)
        [W]::Deplacer($rm[0] + 60, $rm[1] + 5 + [int]($ligneH / 2), $rs[0] + 40, $ys)
        [W]::Clic($rs[0] + 40, $ys); Pomper 300
        $change = Attendre { @(LignesDepuis $journal $n) -match 'Médias : (lecture|pause) de' } 2500
      }
      VerifierIle $change '« Lecture sur » : une ligne du sous-menu montre l''autre session'
      CliquerCapsule $cx $ySous
      if (Attendre { $l = [W]::LargeurSombre($cx, $yOuverte); $l -ge 416 -and $l -le 424 } 3000) {
        $n = (LignesDe $journal).Count
        CliquerCapsule ($cx - 22) 74
        VerifierIle (Attendre { @(LignesDepuis $journal $n) -match 'Médias : position demandée 1:[23]\d' } 2000) 'clic au milieu de la piste : la moitié de la durée est demandée'
        [W]::Touche(0x1B)
      } else { VerifierIle $false 'île rouverte sur la lecture pour la piste' }
    } finally { if (-not $second.HasExited) { $second.Kill() } }
    $lecteur.Kill(); $lecteur = $null
    IleRevientVide $n 4000 "session fermée : capsule vide"
  }

  # Plein écran : l'île s'efface, puis revient.
  $f = OuvrirPleinEcran
  VerifierIle (Attendre { -not [W]::IsWindowVisible((Fenetre 'Design.Capsule')) } 2000) 'la capsule s''efface devant un plein écran'
  $f.Close(); $f.Dispose(); Pomper 200
  VerifierIle (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Capsule')) } 2000) 'la capsule revient après le plein écran'
} while ($false) } finally {
  if ($lecteur -and -not $lecteur.HasExited) { $lecteur.Kill() }
  $devant.Close(); $devant.Dispose(); $blanc.Close(); $blanc.Dispose(); Pomper 100
  [W]::Aller(960, 600)
}

}
if (Section '11 quater bis') {
# 11 quater bis. Annonces de l'île : copie, capture d'écran, progression, notification. Le presse-papiers est
# rendu dans tous ses formats ; la capture et la notification d'essai sont retirées.
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
[ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ITaskbarListEssai {
  void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); void ActivateTab(IntPtr h); void SetActiveAlt(IntPtr h);
  void MarkFullscreenWindow(IntPtr h, bool f);
  void SetProgressValue(IntPtr h, ulong fait, ulong total); void SetProgressState(IntPtr h, int etat);
}
[ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] public class TaskbarListEssai { }
public static class BarreEssai {
  // État 0 : aucune progression ; 2 : progression normale, « fait » sur 100.
  public static void Progres(IntPtr h, int etat, ulong fait) { var tb = (ITaskbarListEssai)new TaskbarListEssai(); tb.HrInit(); tb.SetProgressState(h, etat); if (etat == 2) tb.SetProgressValue(h, fait, 100); }
}
'@
[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime] | Out-Null
$appPS = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
$pressePapiersAvant = New-Object System.Windows.Forms.DataObject
$pressePapiersLu = [System.Windows.Forms.Clipboard]::GetDataObject()
if ($pressePapiersLu) {
  foreach ($formatPP in $pressePapiersLu.GetFormats($false)) {
    try { $donneePP = $pressePapiersLu.GetData($formatPP); if ($donneePP -is [System.IO.MemoryStream]) { $donneePP = New-Object System.IO.MemoryStream (, $donneePP.ToArray()) }; if ($donneePP -ne $null) { $pressePapiersAvant.SetData($formatPP, $donneePP) } } catch { }
  }
}
$dossierCaptures = Join-Path ([Environment]::GetFolderPath('MyPictures')) 'Screenshots'
$captureEssai = Join-Path $dossierCaptures 'Essai de l''île.png'
$blanc = New-Object System.Windows.Forms.Form; $blanc.Text = 'Fond de l''île'; $blanc.FormBorderStyle = 'None'; $blanc.StartPosition = 'Manual'
$blanc.Bounds = [System.Drawing.Rectangle]::new(0, 0, [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width, 300); $blanc.BackColor = 'White'
$devant = New-Object System.Windows.Forms.Form; $devant.Text = 'Téléchargement d''essai'; $devant.StartPosition = 'Manual'
$devant.Bounds = [System.Drawing.Rectangle]::new(200, 500, 420, 260)
try {
  $blanc.Show(); $devant.Show(); Pomper 400
  [void](Devant $devant 400 600)
  IleRevientVide $n 3000 "île vide avant les activités"

  # Contenu marqué par un gestionnaire de mots de passe : ni lu, ni annoncé.
  $n = (LignesDe $journal).Count
  $secret = New-Object System.Windows.Forms.DataObject
  $secret.SetData([System.Windows.Forms.DataFormats]::UnicodeText, 'motdepasse-essai')
  $secret.SetData('ExcludeClipboardContentFromMonitorProcessing', (New-Object System.IO.MemoryStream (, [byte[]](0, 0, 0, 0))))
  [System.Windows.Forms.Clipboard]::SetDataObject($secret, $true, 20, 250); Pomper 1200
  Verifier (@(@(LignesDepuis $journal $n) -match 'Île : copie').Count -eq 0) 'copie marquée « à ne pas surveiller » : rien annoncé'
  Verifier ([W]::LargeurSombre($cx, $ySous) -le 135) 'copie protégée : l''île reste vide'

  $n = (LignesDe $journal).Count
  [System.Windows.Forms.Clipboard]::SetDataObject('Rendez-vous jeudi à 15 h', $true, 20, 250)
  Verifier (Attendre { $l = [W]::LargeurSombre($cx, $ySous); $l -ge 181 -and $l -le 187 } 2000) "copie : île compacte, 184 px ($([W]::LargeurSombre($cx, $ySous)) px)"
  # Le journal note la copie sans son texte.
  $depuis = @(LignesDepuis $journal $n)
  $vus = @($depuis -match 'Île : copie$')
  Verifier ($vus.Count -eq 1) "copie : aperçu du texte annoncé une seule fois ($($vus.Count))"
  Verifier (@($depuis -match 'Rendez-vous jeudi').Count -eq 0) 'copie : le texte copié n''entre pas au journal'
  IleRevientVide $n 4000 'copie : l''île revient vide'

  if (Test-Path $dossierCaptures) {
    $bmp = New-Object System.Drawing.Bitmap 400, 300; $gg = [System.Drawing.Graphics]::FromImage($bmp)
    $gg.Clear([System.Drawing.Color]::FromArgb(255, 61, 139, 255)); $gg.Dispose()
    $bmp.Save($captureEssai, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    Verifier (Attendre { $l = [W]::LargeurSombre($cx, 4 + 38); $l -ge 369 -and $l -le 375 } 3000) "capture d'écran déposée : bannière de 372 px ($([W]::LargeurSombre($cx, 4 + 38)) px)"
    Verifier ([W]::Couleurs($cx + 186 - 80, 12, $cx + 186 - 12, 72, 61, 139, 255) -gt 300) 'bannière : vignette de la capture à droite'
    IleRevientVide $n 7000 'bannière de capture refermée après 5 s'
    # La capture reste dans les activités récentes, la copie non. Le clic du milieu l'oublie.
    $n = (LignesDe $journal).Count
    CliquerCapsule $cx $ySous
    Verifier (Attendre { @(LignesDepuis $journal $n) -match 'Capsule : ouverte sur les activités \(.*capture' } 3000) "île ouverte après la capture : la capture dans les récents ($(IleDepuis $n))"
    $ouverture = @(LignesDepuis $journal $n) -match 'Capsule : ouverte sur les activités' | Select-Object -Last 1
    Verifier ($ouverture -and [string]$ouverture -notmatch 'copie') "récents : la copie n'y entre jamais ($ouverture)"
    # Une notification d'ailleurs peut être passée devant : on lit le genre.
    $premier = if ($ouverture -match 'activités \(([^,)]+)') { $Matches[1] } else { 'capture' }
    if ([W]::RacineSous($cx, 4 + 14 + 10) -eq (Fenetre 'Design.Capsule')) { [W]::ClicMilieu($cx, 4 + 14 + 10) } else { Verifier $false "première ligne des récents sous la souris ($([W]::Sous($cx, 4 + 14 + 10)))" }
    Verifier (Attendre { @(LignesDepuis $journal $n) -match "Île : récente oubliée \($([regex]::Escape($premier))\)" } 2000) "clic du milieu sur la première récente : oubliée ($premier)"
    [W]::Touche(0x1B)
    IleRevientVide $n 3000 'récents refermés : île vide'
  } else { 'Non vérifié : bannière de capture (aucun dossier des captures)' }

  $n = (LignesDe $journal).Count
  [BarreEssai]::Progres($devant.Handle, 2, 40); Pomper 600
  Verifier (Attendre { $l = [W]::LargeurSombre($cx, $ySous); $l -ge 181 -and $l -le 187 } 3000) "progression dans la barre des tâches : île compacte, 184 px ($([W]::LargeurSombre($cx, $ySous)) px)"
  Verifier (@(@(LignesDepuis $journal $n) -match 'Île : progression de «').Count -ge 1) 'progression : annoncée avec le nom de l''application'
  $a = [W]::Points($cx + 92 - 34, 6, $cx + 92, 24)
  [BarreEssai]::Progres($devant.Handle, 2, 80); Pomper 600
  Verifier ([W]::Differents($a, [W]::Points($cx + 92 - 34, 6, $cx + 92, 24)) -gt 0) 'progression de 40 à 80 % : l''anneau change'
  [BarreEssai]::Progres($devant.Handle, 2, 100); Pomper 300; [BarreEssai]::Progres($devant.Handle, 0, 0)
  Verifier (Attendre { @(LignesDepuis $journal $n) -match '\(Terminé\)' } 3000) 'progression achevée : « Terminé » annoncé'
  IleRevientVide $n 6000 "progression achevée : l'île revient vide"

  # Notification d'une application : l'île montre une bannière.
  $notifPermise = (Get-ItemProperty -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\$appPS" -Name Enabled -ErrorAction SilentlyContinue).Enabled -ne 0
  if (-not $notifPermise) { 'Non vérifié : notification d''application (notifications de Windows PowerShell coupées dans Windows)' }
  else {
    $n = (LignesDe $journal).Count
    $xml = New-Object Windows.Data.Xml.Dom.XmlDocument
    $xml.LoadXml("<toast><visual><binding template='ToastGeneric'><text>Essai de l'île</text><text>Texte privé de l'essai</text></binding></visual></toast>")
    $toast = New-Object Windows.UI.Notifications.ToastNotification $xml; $toast.Tag = 'DesignEssai'; $toast.Group = 'DesignEssai'
    [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($appPS).Show($toast)
    Verifier (Attendre { @(LignesDepuis $journal $n) -match 'Île : notification de Windows PowerShell' } 5000) 'notification d''une application : annoncée par l''île'
    Verifier (Attendre { $l = [W]::LargeurSombre($cx, 4 + 38); $l -ge 369 -and $l -le 375 } 3000) "notification : bannière de 372 px ($([W]::LargeurSombre($cx, 4 + 38)) px)"
    Verifier (@(@(LignesDepuis $journal $n) -match 'Texte privé').Count -eq 0) 'notification : son texte n''est jamais écrit au journal'
    IleRevientVide $n 9000 "bannière de notification refermée après 6 s"
    # La fenêtre « Nouvelle notification » de Windows ne doit pas apparaître dans le dock.
    Verifier (@(@(LignesDepuis $journal $n) -match 'Dock : disposition.*ShellExperienceHost').Count -eq 0) 'notification : la fenêtre de notification de Windows n''entre pas au dock'
  }
} finally {
  try { [Windows.UI.Notifications.ToastNotificationManager]::History.Remove('DesignEssai', 'DesignEssai', $appPS) } catch { }
  try { [BarreEssai]::Progres($devant.Handle, 0, 0) } catch { }
  $devant.Close(); $devant.Dispose(); $blanc.Close(); $blanc.Dispose(); Pomper 100
  if (Test-Path -LiteralPath $captureEssai) { Remove-Item -LiteralPath $captureEssai }
  # Un autre programme peut tenir le presse-papiers un instant : on réessaie cinq secondes avant de renoncer.
  if ($pressePapiersAvant.GetFormats($false).Count -gt 0) { [System.Windows.Forms.Clipboard]::SetDataObject($pressePapiersAvant, $true, 20, 250) } else { [System.Windows.Forms.Clipboard]::Clear() }
  [W]::Aller(960, 600)
}

}
if (Section '11 quater ter') {
# 11 quater ter. Micro : un vrai micro ouvert allume le point orange ; un clic dans l'île le coupe (vérifié
# avec Core Audio), un second le rétablit. L'état d'origine est rendu.
$cx = [int]([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width / 2)
$ySous = 4 + 11; $yOuverte = 4 + 56
$essais = Join-Path (Split-Path -Parent $Exe) 'Essais.exe'
$microAvant = [SonSysteme]::MicroMuet()
# Point orange de 6 px, à 11 px du bord droit. L'état de l'île se lit au journal.
function EtatIle { $l = DernierDe $journal ' Capsule : '; if ($l) { $l.Line -replace '^.*? Capsule : ', '' } }
function PointMicro { [W]::Couleurs($cx + 44, $ySous - 6, $cx + 64, $ySous + 6, 0xFF, 0x9F, 0x0A) }
# Ouvre l'île et clique la ligne du micro, dont le rang se lit au journal.
function CliquerLigneMicro([string]$quoi) {
  $n = (LignesDe $journal).Count
  $null = CliquerCapsule $cx $ySous
  if (-not (Attendre { $l = [W]::LargeurSombre($cx, $yOuverte); $l -ge 416 -and $l -le 424 } 3000)) { Verifier $false "$quoi : l'île s'ouvre ($([W]::LargeurSombre($cx, $yOuverte)) px ; $(IleDepuis $n))"; return $false }
  $null = Attendre { @(LignesDepuis $journal $n) -match 'Capsule : ouverte sur les activités \(' } 2000
  $ligne = @(LignesDepuis $journal $n | Where-Object { $_ -match 'Capsule : ouverte sur les activités \((.+)\)$' }) | Select-Object -Last 1
  $genres = @(); if ($ligne -match 'ouverte sur les activités \((.+)\)$') { $genres = @($Matches[1] -split ', ') }
  $i = [Array]::IndexOf([string[]]$genres, 'micro')
  $visible = $i -ge 0 -and $i -lt 3
  Verifier $visible "$quoi : la ligne du micro est listée et visible ($($genres -join ', '))"
  if (-not $visible) { $null = [W]::Touche(0x1B); return $false }
  # Hauteur calculée d'après Theme : 112 px, plus 40 par ligne, 168 au plus. La mesurer à l'écran prenait 2 s,
  # le temps que l'île change.
  $c = [Math]::Min(3, $genres.Count); $h = [Math]::Min(168, 112 + ($c - 1) * 40)
  $y = [int](4 + 14 + ($i + 0.5) * ($h - 28) / $c)
  [W]::Aller($cx, $y); Start-Sleep -Milliseconds 100
  if (-not (Viser $cx $y (Fenetre 'Design.Capsule') "$quoi : île ouverte" "$([W]::LargeurSombre($cx, $yOuverte)) px ; $(IleDepuis $n)")) { return $false }
  [W]::Clic($cx, $y)
  return $true
}
$micro = $null
$blancMicro = New-Object System.Windows.Forms.Form; $blancMicro.Text = 'Fond de la capsule'; $blancMicro.FormBorderStyle = 'None'; $blancMicro.StartPosition = 'Manual'
$blancMicro.Bounds = [System.Drawing.Rectangle]::new(0, 0, [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width, 300); $blancMicro.BackColor = 'White'
try {
  if ($microAvant -lt 0) { 'Non vérifié : micro dans l''île (aucun micro par défaut dans Windows)' }
  elseif (-not (Test-Path $essais)) { 'Non vérifié : micro dans l''île (Essais.exe absent)' }
  else {
    # La fenêtre blanche doit être au premier plan pour que la barre la laisse voir : un vrai clic le lui
    # donne.
    $blancMicro.Show(); [W]::PremierPlanSansEvenement($blancMicro.Handle); Pomper 400
    Verifier (Devant $blancMicro 1600 200) "fond blanc de l'essai au premier plan ($([W]::Sous(1600, 200)))"
    [W]::Aller($cx, 400); Pomper 400
    # État lu au journal, car Windows ne rend pas toujours le flou de la barre et la largeur se mesure alors
    # mal. On laisse 15 s à une notification de passer.
    $n = (LignesDe $journal).Count
    Verifier (Attendre { (EtatIle) -eq 'vide' } 15000) "micro libre : île au repos ($(EtatIle) ; $(IleDepuis $n))"
    Verifier ((PointMicro) -eq 0) "micro libre : aucun point orange ($(PointMicro) points)"
    $micro = Start-Process -FilePath $essais -ArgumentList '/micro', '90' -WindowStyle Hidden -PassThru
    Verifier (Attendre { @(LignesDepuis $journal $n) -match 'Île : micro en usage par .*Essais' } 6000) "micro ouvert : l'île nomme l'application qui écoute ($(IleDepuis $n))"
    Verifier (Attendre { (PointMicro) -ge 8 } 3000) "micro ouvert : point orange dans l'île ($(PointMicro) points)"
    Pomper 500
    Verifier ((EtatIle) -eq 'vide') "micro en usage seul : l'île reste au repos, sans compacte ni bulle ($(EtatIle) ; $(IleDepuis $n))"
    # Premier clic : le micro change d'état ; second clic : il revient.
    foreach ($tour in 1, 2) {
      $attendu = if ($tour -eq 1) { 1 - $microAvant } else { $microAvant }
      $quoi = if ($attendu -eq 1) { 'clic sur la ligne du micro : coupé' } else { 'clic sur la ligne du micro : rétabli' }
      if (CliquerLigneMicro $quoi) {
        Verifier (Attendre { [SonSysteme]::MicroMuet() -eq $attendu } 2000) "$quoi, relu par Core Audio ($([SonSysteme]::MicroMuet()))"
        Verifier (Attendre { -not [W]::IsWindowVisible((Fenetre 'Design.Capsule')) -or [W]::LargeurSombre($cx, $yOuverte) -eq 0 } 2000) "$quoi : l'île se referme"
      }
      # On laisse passer l'annonce (2,2 s) avant le tour suivant.
      [W]::Aller($cx, 400); Pomper 600; $null = Attendre { (EtatIle) -eq 'vide' } 5000
    }
    $n = (LignesDe $journal).Count
    $micro.Kill(); $micro = $null
    Verifier (Attendre { @(LignesDepuis $journal $n) -match 'Île : micro libre' } 6000) "micro refermé : l'île le voit libre ($(IleDepuis $n))"
    Verifier (Attendre { (PointMicro) -eq 0 } 3000) "micro refermé : point orange éteint ($(PointMicro) points)"
  }
} finally {
  if ($micro -and -not $micro.HasExited) { $micro.Kill() }
  if ($microAvant -ge 0 -and [SonSysteme]::MicroMuet() -ne $microAvant) { [SonSysteme]::RendreMicro($microAvant) }
  Verifier ([SonSysteme]::MicroMuet() -eq $microAvant) "micro rendu à son état d'avant l'essai ($microAvant)"
  $blancMicro.Close(); $blancMicro.Dispose(); Pomper 100
  [W]::Aller(960, 600)
}

}
if (Section '11 quinquies') {
# 11 quinquies. Lanceur : ouverture, Échap, « paint » puis Entrée, clic ailleurs.
$xRecherche = $clics['rechercher']
function OuvrirLanceur {
  [W]::Aller($xRecherche, 15); Start-Sleep -Milliseconds 150
  if (-not (Viser $xRecherche 15 $barre 'rechercher')) { return $false }
  [W]::Clic($xRecherche, 15)
  Attendre { [W]::IsWindowVisible((Fenetre 'Design.Lanceur')) } 3000
}
# Durée d'ouverture, lue au journal : rien ne doit être lu sur le fil de l'interface.
function DureeOuverture($depuis) {
  $l = LignesDepuis $journal $depuis | Select-String 'Lanceur : ouvert, \d+ applications \((\d+) ms\)' | Select-Object -Last 1
  if ($l) { [int]$l.Matches[0].Groups[1].Value } else { -1 }
}
$n = (LignesDe $journal).Count
Verifier (OuvrirLanceur) "clic sur « rechercher » de la barre : le lanceur s'ouvre"
$ms = DureeOuverture $n
Verifier ($ms -ge 0 -and $ms -le 100) "première ouverture du lanceur : immédiate ($ms ms, 100 au plus)"
Verifier (Attendre { LignesDepuis $journal $n | Select-String 'Lanceur : catalogue préparé, 1\d\d+ applications' -Quiet } 5000) 'lanceur : catalogue préparé hors de l''interface'
$lanceur = Fenetre 'Design.Lanceur'
$e = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$attendu = "$([int](($e.Width - 780) / 2)),$($e.Height - 82 - 620),$([int](($e.Width + 780) / 2)),$($e.Height - 82)"
Verifier ([W]::Rect($lanceur) -eq $attendu) "lanceur à la place de la maquette ($([W]::Rect($lanceur)), attendu $attendu)"
Verifier ([W]::GetForegroundWindow() -eq $lanceur) 'lanceur ouvert : il a la main (saisie au clavier)'
[W]::Touche(0x1B)
Verifier (Attendre { -not [W]::IsWindowVisible($lanceur) } 2000) 'Échap ferme le lanceur'
# Seconde ouverture : catalogue et icônes en cache.
$n = (LignesDe $journal).Count
if (OuvrirLanceur) {
  $ms = DureeOuverture $n
  Verifier ($ms -ge 0 -and $ms -le 100) "seconde ouverture du lanceur : catalogue gardé ($ms ms, 100 au plus)"
  Verifier (Attendre { LignesDepuis $journal $n | Select-String 'Lanceur : catalogue préparé' -Quiet } 3000) 'seconde ouverture : catalogue revalidé hors de l''interface'
  [W]::Touche(0x1B); Attendre { -not [W]::IsWindowVisible($lanceur) } 2000 | Out-Null
}
if ((FenetresPaint).Count -eq 0) {
  if (OuvrirLanceur) {
    foreach ($vk in 0x50, 0x41, 0x49, 0x4E, 0x54) { [W]::Touche([uint16]$vk) }
    $n = (LignesDe $journal).Count
    [W]::Touche(0x0D)
    Verifier (Attendre { (FenetresPaint).Count -ge 1 } 20000) 'recherche « paint » puis Entrée : Paint se lance'
    Verifier (LignesDepuis $journal $n | Select-String 'Lanceur : lancement de Microsoft.Paint' -Quiet) 'le lanceur a lancé Paint par son identifiant'
    Verifier (-not [W]::IsWindowVisible($lanceur)) 'application lancée : le lanceur se ferme'
    foreach ($h in FenetresPaint) { [W]::PostMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null }
    Verifier (Attendre { (FenetresPaint).Count -eq 0 } 10000) 'Paint ouverte par le lanceur : refermée'
  }
} else { 'Non vérifié : lancement depuis le lanceur (Paint déjà ouverte)' }
# Dossiers : un clic ouvre le premier, son titre le referme ; Échap ferme le dossier, puis le lanceur.
# Grille : 7 colonnes de 708/7 px depuis 36 px, première rangée à 137 px, pas de 81 px.
$ligne = DernierDe $journal 'Lanceur : accueil, \d+ tuiles, \d+ dossiers \(premier : « (.+) », case (\d+)\)'
if (-not $ligne) { Verifier $false 'lanceur : l''accueil a des dossiers (ligne « Lanceur : accueil » au journal)' }
elseif (OuvrirLanceur) {
  $nomDossier = $ligne.Matches[0].Groups[1].Value; $case = [int]$ligne.Matches[0].Groups[2].Value
  $r = [W]::Rect($lanceur).Split(','); $lg = [int]$r[0]; $lh = [int]$r[1]
  $tx = $lg + [int](36 + ($case % 7) * 708 / 7 + 708 / 14); $ty = $lh + 137 + [int][math]::Floor($case / 7) * 81
  if ($ty -gt $lh + 560) { "Non vérifié : dossier de l'accueil hors de la première page (case $case)" }
  else {
    function Dossier($motif, $depuis) { LignesDepuis $journal $depuis | Select-String $motif -SimpleMatch -Quiet }
    $n = (LignesDe $journal).Count
    [W]::Aller($tx, $ty); Start-Sleep -Milliseconds 150
    if (Viser $tx $ty $lanceur 'dossier de l''accueil') {
      [W]::Clic($tx, $ty)
      Verifier (Attendre { Dossier "dossier « $nomDossier » ouvert" $n } 2000) "clic sur la tuile « $nomDossier » : le dossier s'ouvre sur place"
      $bx = $lg + 60; $by = $lh + 92; [W]::Aller($bx, $by); Start-Sleep -Milliseconds 150; [W]::Clic($bx, $by)
      Verifier (Attendre { Dossier "dossier « $nomDossier » refermé" $n } 2000) 'clic sur le titre du dossier : retour à l''accueil'
      Verifier ([W]::IsWindowVisible($lanceur)) 'retour à l''accueil : le lanceur reste ouvert'
      $n = (LignesDe $journal).Count
      [W]::Aller($tx, $ty); Start-Sleep -Milliseconds 150; [W]::Clic($tx, $ty)
      Attendre { Dossier "dossier « $nomDossier » ouvert" $n } 2000 | Out-Null
      [W]::Touche(0x1B)
      Verifier (Attendre { Dossier "dossier « $nomDossier » refermé" $n } 2000) 'Échap dans un dossier : retour à l''accueil'
      Verifier ([W]::IsWindowVisible($lanceur)) 'Échap dans un dossier : le lanceur reste ouvert'
    }
  }
  [W]::Touche(0x1B)
  Verifier (Attendre { -not [W]::IsWindowVisible($lanceur) } 2000) 'Échap à l''accueil : le lanceur se ferme'
}
$ailleurs = New-Object System.Windows.Forms.Form; $ailleurs.Text = 'Essai du lanceur'; $ailleurs.StartPosition = 'Manual'
$ailleurs.Bounds = [System.Drawing.Rectangle]::new(100, 100, 300, 200)
try {
  # Une fenêtre de dossier peut déjà être à cet endroit : on passe la nôtre devant.
  $ailleurs.Show(); [W]::PremierPlanSansEvenement($ailleurs.Handle); Pomper 300
  if (OuvrirLanceur) {
    [W]::Aller(250, 200); Start-Sleep -Milliseconds 100
    if ([W]::RacineSous(250, 200) -eq $ailleurs.Handle) { [W]::Clic(250, 200) }
    Pomper 300
    # En cas d'échec, le message dit quelle fenêtre était sous la souris et laquelle était au premier plan.
    Verifier (Attendre { -not [W]::IsWindowVisible($lanceur) } 2000) "clic sur une autre fenêtre : le lanceur se ferme (sous la souris : $([W]::Sous(250, 200)), racine $([W]::ProcessusEtClasse([W]::RacineSous(250, 200))) ; essai visible $([W]::IsWindowVisible($ailleurs.Handle)), réduit $([W]::IsIconic($ailleurs.Handle)), place $([W]::Rect($ailleurs.Handle)) ; premier plan $([W]::ProcessusEtClasse([W]::GetForegroundWindow())))"
  }
} finally { $ailleurs.Close(); $ailleurs.Dispose() }
[W]::Aller(960, 600)

Add-Type -ReferencedAssemblies Accessibility, System.Drawing -TypeDefinition @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using Accessibility;
public static class IconesEssai {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object o);
  [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible p, int debut, int n, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] object[] enfants, out int obtenus);
  public static List<System.Drawing.Point> Centres() {
    var r = new List<System.Drawing.Point>();
    IntPtr vue = FindWindowEx(FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
    for (IntPtr w = IntPtr.Zero; vue == IntPtr.Zero && (w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero; ) vue = FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
    IntPtr lv = vue == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(vue, IntPtr.Zero, "SysListView32", null);
    if (lv == IntPtr.Zero || !IsWindowVisible(lv)) return r;
    Guid iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); object o;
    if (AccessibleObjectFromWindow(lv, 0xFFFFFFFC, ref iid, out o) != 0) return r;
    var a = (IAccessible)o; int n = a.accChildCount, obt; if (n <= 0) return r;
    var enf = new object[n]; if (AccessibleChildren(a, 0, n, enf, out obt) != 0) return r;
    for (int i = 0; i < obt; i++) {
      if (!(enf[i] is int)) continue;
      int g, h, l, ht; a.accLocation(out g, out h, out l, out ht, enf[i]);
      if (l > 0 && ht > 0) r.Add(new System.Drawing.Point(g + l / 2, h + ht / 2));
    }
    return r;
  }
}
'@

}
if (Section '11 sexies') {
# 11 sexies. Widgets : Win+D montre le bureau, les cartes sont juste au-dessus et se relisent.
$gauche = [W]::Visible('Design.Widget.calendrier'); $droite = [W]::Visible('Design.Widget.poste')
if ($gauche -eq [IntPtr]::Zero -or $droite -eq [IntPtr]::Zero) { Verifier $false 'les cartes Calendrier et Poste existent' }
else {
  [W]::Combinaison(0x5B, 0x44)
  try {
    $rg = RectDe $gauche; $rd = RectDe $droite
    $xg = [int](($rg[0] + $rg[2]) / 2); $yg = $rg[1] + 40; $xd = [int](($rd[0] + $rd[2]) / 2); $yd = $rd[1] + 40
    Verifier (Attendre { [W]::RacineSous($xg, $yg) -eq $gauche -and [W]::RacineSous($xd, $yd) -eq $droite } 3000) "bureau montré : les widgets sont visibles (sous les cartes : $([W]::Sous($xg, $yg)), $([W]::Sous($xd, $yd)))"
    $a = [W]::Points($rd[0], $rd[1], $rd[2], [math]::Min($rd[3], $rd[1] + 200))
    Verifier (Attendre { [W]::Differents($a, [W]::Points($rd[0], $rd[1], $rd[2], [math]::Min($rd[3], $rd[1] + 200))) -gt 0 } 6000) 'bureau visible : la carte « Poste » se relit'
    # Aucune carte ne recouvre une icône du bureau.
    $icones = [IconesEssai]::Centres()
    if ($icones.Count -eq 0) { 'Non vérifié : icônes du bureau sous les widgets (aucune icône affichée)' }
    else {
      $couvertes = @($icones | Where-Object { $r = [W]::RacineSous($_.X, $_.Y); $r -eq $gauche -or $r -eq $droite -or [W]::Titre($r) -like 'Design.Widget*' })
      Verifier ($couvertes.Count -eq 0) "bureau montré : aucune des $($icones.Count) icônes du bureau sous une carte (couvertes : $(($couvertes | ForEach-Object { "$($_.X),$($_.Y)" }) -join ' '))"
    }
    # Sous-menu : la souris le rejoint en passant sur une autre ligne, il reste ouvert ; arrêtée sur l'autre
    # ligne, il se ferme.
    [W]::ClicDroit($xd, $yd)
    if (Attendre { [W]::IsWindowVisible((Fenetre 'Design.Menu')) } 2000) {
      $rm = RectDe (Fenetre 'Design.Menu'); $ligneH = 27
      $x1 = $rm[0] + 60; $y1 = $rm[1] + 5 + [int]($ligneH / 2); $y2 = $y1 + $ligneH
      [W]::Deplacer($xd, $yd, $x1, $y1)
      if (Attendre { [W]::IsWindowVisible((Fenetre 'Design.SousMenu')) } 1000) {
        $rs = RectDe (Fenetre 'Design.SousMenu')
        [W]::Deplacer($x1, $y1, $rs[0] + 30, $y2 + 4)
        Start-Sleep -Milliseconds 500
        Verifier ([W]::IsWindowVisible((Fenetre 'Design.SousMenu'))) 'sous-menu : la traversée en diagonale ne le referme pas'
        [W]::Deplacer($rs[0] + 30, $y2 + 4, $x1, $y2)
        Verifier (Attendre { -not [W]::IsWindowVisible((Fenetre 'Design.SousMenu')) } 1500) 'sous-menu : refermé quand la souris s''arrête sur une autre ligne'
        Verifier ([W]::IsWindowVisible((Fenetre 'Design.Menu'))) 'sous-menu : le menu reste ouvert'
      } else { 'Non vérifié : sous-menu à la souris (la carte visée n''a qu''une taille)' }
      [W]::PostMessage((Fenetre 'Design.Menu'), 0x100, [IntPtr]0x1B, [IntPtr]::Zero) | Out-Null
      Attendre { -not [W]::IsWindowVisible((Fenetre 'Design.Menu')) } 1000 | Out-Null
    } else { Verifier $false 'clic droit sur une carte : son menu s''ouvre' }
  } finally { [W]::Combinaison(0x5B, 0x44); Pomper 500 }

  # Bureau déjà au premier plan : Win+D le fait passer devant tout sans annoncer de premier plan. Les cartes restent
  # visibles.
  $ouvertes = [W]::Ouvertes()
  $xc = [int](([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width) / 2); $yc = [int](([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Height) / 2)
  try {
    foreach ($h in $ouvertes) { [W]::ShowWindow($h, 7) | Out-Null }
    Pomper 800
    if ([W]::Classe([W]::RacineSous($xc, $yc)) -notin 'Progman', 'WorkerW') { "Non vérifié : Win+D depuis le bureau (sous la souris : $([W]::Sous($xc, $yc)))" }
    else {
      [W]::Clic($xc, $yc); Pomper 500
      foreach ($i in 1, 2) {
        [W]::Combinaison(0x5B, 0x44); Pomper 700
        Verifier (Attendre { [W]::RacineSous($xg, $yg) -eq $gauche -and [W]::RacineSous($xd, $yd) -eq $droite } 3000) "Win+D depuis le bureau, fois $i : les widgets restent visibles (sous les cartes : $([W]::Sous($xg, $yg)), $([W]::Sous($xd, $yd)))"
      }
    }
  } finally { foreach ($h in $ouvertes) { if ([W]::IsIconic($h)) { [W]::ShowWindow($h, 9) | Out-Null } }; Pomper 500 }
}

}
if (Section '12') {
# 12. Redémarrage de l'Explorateur (en option) : tout se remet en place.
if ($RelancerExplorateur) {
  $ancienne = [W]::Explorateur()
  Get-Process explorer -ErrorAction SilentlyContinue | Stop-Process -Force
  if (-not (Attendre { $h = [W]::Explorateur(); $h -ne [IntPtr]::Zero -and $h -ne $ancienne } 8000)) { Start-Process explorer.exe }
  Verifier (Attendre { $h = [W]::Explorateur(); $h -ne [IntPtr]::Zero -and $h -ne $ancienne } 15000) 'l''Explorateur redémarre avec une nouvelle barre'
  Verifier (Attendre { [bool](DernierDe $journal 'Explorateur relancé') } 10000) 'le programme voit le redémarrage'
  Verifier (Attendre { -not [W]::IsWindowVisible([W]::Explorateur()) } 5000) 'nouvelle barre de Windows remasquée'
  # La taille du dock a pu changer : on calcule la bande d'après sa taille actuelle.
  $t = TailleDock; $basAlors = 1080 - ($t + 2 * [math]::Round(5 * $t / 48) + 12)
  Verifier (Attendre { [W]::Zone() -eq "0,30,1920,$basAlors" } 5000) "places réinscrites après le redémarrage ($([W]::Zone()), attendu 0,30,1920,$basAlors pour un dock de $t)"
  Verifier (Attendre { [W]::Proprietaire([W]::FindWindow('Shell_TrayWnd', $null)) -eq 'Design' } 5000) 'notre zone de notification redevient la première'
} else { 'Non vérifié : redémarrage de l''Explorateur (option -RelancerExplorateur : ferme les fenêtres de dossiers)' }

}
if (Section '13') {
# 13. Arrêt normal : tout est rendu.
Quitter
Verifier (Attendre { -not (Get-Process Design -ErrorAction SilentlyContinue) } 5000) 'le programme s''arrête sur demande'
Verifier ([W]::Etat() -eq $origine.etat) "réglage de la barre Windows rendu ($([W]::Etat()))"
Verifier (Attendre { [W]::Zone() -eq $origine.zone }) "zone de travail rendue ($([W]::Zone()))"
Verifier ([W]::IsWindowVisible([W]::Explorateur())) 'barre de Windows visible'
Verifier ([W]::Proprietaire([W]::FindWindow('Shell_TrayWnd', $null)) -eq 'explorer') 'zone de notification rendue à l''Explorateur'

}
if (Section '14') {
# 14. Arrêt brutal : « /restaurer » répare. On attend que la barre de Windows soit cachée, sinon il n'y a rien
# à rendre.
Lancer
$fichierEtat = Join-Path (Split-Path -Parent $Exe) 'donnees\barre_windows.txt'
Verifier (Attendre { (Test-Path $fichierEtat) -and -not [W]::IsWindowVisible([W]::Explorateur()) } 5000) 'avant l''arrêt brutal, Design a pris la barre de Windows'
Get-Process Design | Stop-Process -Force
Start-Sleep -Milliseconds 500
# Le fichier d'origine survit à l'arrêt, puis « /restaurer » le retire. Si la barre était déjà en masquage
# automatique, lui seul prouve que tout s'est bien passé.
Verifier (Test-Path $fichierEtat) 'après arrêt brutal, le réglage d''origine reste gardé'
Start-Process -FilePath $Exe -ArgumentList '/restaurer' -Wait | Out-Null
Verifier (-not (Test-Path $fichierEtat)) 'après /restaurer, le réglage d''origine est rendu puis oublié'
Verifier ([W]::Etat() -eq $origine.etat) 'après arrêt brutal, réglage rendu par /restaurer'
Verifier ([W]::IsWindowVisible([W]::Explorateur())) 'après arrêt brutal, barre de Windows visible'
Verifier (Attendre { [W]::Zone() -eq $origine.zone }) "après arrêt brutal, zone de travail rendue ($([W]::Zone()))"

}
if (Section '15') {
# 15. Argument inconnu refusé.
$p = Start-Process -FilePath $Exe -ArgumentList '/inconnu' -Wait -PassThru
Verifier ($p.ExitCode -eq 2) 'argument inconnu refusé'
}

} finally {
  # Rend le volume, les réglages, les épingles et la souris, et ferme ce que l'essai a ouvert, même après une
  # erreur.
  Get-Process Design -ErrorAction SilentlyContinue | Stop-Process -Force
  if ($fv) { [W]::VoisineRetiree($fv.Handle); $fv.Dispose() }
  foreach ($h in $script:fenetresOuvertes) { if ([W]::IsWindow($h)) { [W]::PostMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null } }
  if ($photosAvant -eq 0) { Get-Process Photos -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $debutEssai } | Stop-Process -ErrorAction SilentlyContinue }
  # Un dépôt à côté peut ouvrir la boîte « Ouvrir avec » : on la ferme.
  Get-Process OpenWith -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $debutEssai } | Stop-Process -ErrorAction SilentlyContinue
  if ($paintAvant -eq 0) { Get-Process mspaint -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $debutEssai } | Stop-Process -ErrorAction SilentlyContinue }
  foreach ($d in $script:dossiersCrees) { Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue }
  # Un glisser resté en cours garde la souris : on arrête l'Explorateur de l'essai, et l'essai échoue.
  $principal = [W]::Pid([W]::Explorateur())
  $glissersLaisses = @(Get-Process explorer -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $principal -and $_.StartTime -ge $debutEssai -and [W]::GlisserEnCours($_.Id) })
  $glissersLaisses | Stop-Process -ErrorAction SilentlyContinue
  $sonFinal = $null
  if ($sonDispo -and [SonSysteme]::Disponible()) {
    $sonFinal = @{ Niveau = [SonSysteme]::Niveau(); Muet = [SonSysteme]::Muet() }
    [SonSysteme]::Rendre($sonOrigine.Niveau, $sonOrigine.Muet)
  }
  if ($null -ne $reglagesOrigine) { [IO.File]::WriteAllText($reglages, $reglagesOrigine) } else { Remove-Item $reglages -ErrorAction SilentlyContinue }
  if ($null -ne $epinglesOrigine) { [IO.File]::WriteAllText($epingles, $epinglesOrigine) } else { Remove-Item $epingles -ErrorAction SilentlyContinue }
  OublierReglages (Split-Path -Parent $reglages)
  [W]::Aller($curseur.X, $curseur.Y)
}
Verifier ($glissersLaisses.Count -eq 0) "aucun glisser laissé en cours par l'essai ($($glissersLaisses.Count) processus de l'Explorateur arrêté(s))"
if ($sonFinal) {
  Verifier ([math]::Round($sonFinal.Niveau * 100) -eq [math]::Round($sonOrigine.Niveau * 100) -and $sonFinal.Muet -eq $sonOrigine.Muet) "son de l'utilisateur intact après l'essai ($([math]::Round($sonFinal.Niveau * 100)) %, coupé : $($sonFinal.Muet))"
}

"$script:reussis assertion(s) réussie(s), $script:echecs échec(s)"
# Une fenêtre venue d'ailleurs pendant l'essai suffit à déplacer le dock ou à couvrir une cible : on la nomme.
if ($script:echecs -gt 0) {
  $vues = @{}; $avant = $null
  foreach ($l in @(LignesDe $journal | Where-Object { $_ -match ' Dock : disposition \| ' -and [datetime]::ParseExact($_.Substring(0, 19), 'yyyy-MM-dd HH:mm:ss', $null) -ge $debutEssai })) {
    $ids = @($l -split ' \| ' | Where-Object { $_ -match '^(.+) \d+-\d+ \d+$' } | ForEach-Object { $_ -replace ' \d+-\d+ \d+$', '' })
    if ($null -ne $avant) { foreach ($i in $ids) { if ($avant -notcontains $i) { $vues[$i] = @($vues[$i]) + $l.Substring(11, 8) } } }
    $avant = $ids
  }
  if ($vues.Count) { 'Entrées dans le dock pendant l''essai : ' + (($vues.Keys | ForEach-Object { "$(Split-Path $_ -Leaf) ($(($vues[$_] | Where-Object { $_ }) -join ', '))" }) -join ' ; ') }
}
if ([W]::Etrangers -gt 0) { "Souris déplacée par quelqu'un d'autre pendant l'essai, $([W]::Etrangers) fois (la dernière : $([W]::DernierEtranger))." }
# Code 3 : une partie n'a pas pu être jugée, ou une autre main sur la souris a pu causer les échecs.
if ($script:echecs -gt 0 -and [W]::Etrangers -gt 0) { exit 3 } elseif ($script:echecs -gt 0) { exit 1 } elseif ($script:nonJuges -gt 0) { exit 3 } else { exit 0 }
