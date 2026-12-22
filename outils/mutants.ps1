# Banc de mutants : introduit un défaut à la fois dans une copie des sources, recompile et rejoue les essais,
# qui doivent échouer. La copie intacte sert de témoin.
# Usage : powershell -ExecutionPolicy Bypass -File outils\mutants.ps1 [-Niveau regles|integration|verrou|tous]
# [-Paralleles <n>] [-Maquette <dossier>] [-Modifies] [-Fichiers <noms>]
# -Modifies : seulement les défauts des fichiers changés depuis le dernier commit, et les lignes neuves de
# mutants.txt.
# -Fichiers : seulement les défauts de ces fichiers ("Menu.cs,Volet.cs").
# Pour aller plus vite, chaque défaut joue d'abord les essais qui l'ont trouvé la fois précédente
# (sortie\historique_banc.txt) ou, s'il est neuf, ceux qui trouvent le plus de défauts dans son fichier. S'ils
# ne le trouvent pas, le passage complet décide.
# Les sources sont copiées une fois ; chaque fil les reçoit par liens durs et ne réécrit que le fichier changé.
# Les règles tournent en parallèle ; l'intégration et le verrou, qui prennent l'écran, un par un. Tous en
# priorité normale : en priorité basse, sur une machine occupée, les essais vont six fois moins vite et ceux
# qui ont un délai échouent sans défaut. Au-delà de 4 fils, l'analyse antivirus de chaque exécutable annule
# le gain.
# Les mutants « maquette » ont besoin du prototype HTML (-Maquette), absent du dépôt ; sans lui, ils sont
# « non jugés » et le banc sort en code 3.
param([ValidateSet('regles', 'integration', 'verrou', 'tous')][string]$Niveau = 'regles', [string]$Maquette, [int]$Paralleles = 4, [switch]$Modifies, [string]$Fichiers)
$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
# Copies laissées par un banc interrompu.
Get-ChildItem ([IO.Path]::GetTempPath()) -Directory -Filter 'bureau_mutants_*' | Where-Object { $_.CreationTime -lt (Get-Date).AddDays(-1) } | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
$copie = Join-Path ([IO.Path]::GetTempPath()) ('bureau_mutants_' + [Guid]::NewGuid().ToString('N'))
$Paralleles = [math]::Max(1, [math]::Min($Paralleles, [math]::Floor([Environment]::ProcessorCount / 2)))

Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Origine {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Ri, B; }
  [StructLayout(LayoutKind.Sequential)] public struct A { public int cb; public IntPtr h; public int m; public int e; public R rc; public IntPtr l; }
  [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(int m, ref A d);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
  public static int Lire() { var a = new A(); a.cb = Marshal.SizeOf(typeof(A)); return (int)SHAppBarMessage(4, ref a); }
  // Rend le réglage d'origine et remontre les barres de Windows, quoi qu'ait fait un mutant.
  public static void Rendre(int etat) {
    var a = new A(); a.cb = Marshal.SizeOf(typeof(A)); a.l = (IntPtr)etat; SHAppBarMessage(10, ref a);
    foreach (var c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }) {
      IntPtr h = IntPtr.Zero;
      while ((h = FindWindowEx(IntPtr.Zero, h, c, null)) != IntPtr.Zero) SetWindowPos(h, (IntPtr)(-1), 0, 0, 0, 0, 0x40 | 0x1 | 0x2 | 0x10);
    }
  }
}
'@

# Joue un niveau d'essais dans une copie.
$jouer = {
  param([string]$dossier, [string]$niveau, [string]$maquette, [string]$premier)
  if ($niveau -eq 'maquette' -and -not $maquette) { return 'non jugé' }
  # Les erreurs des processus enfants sont attendues : seul le code de sortie compte.
  $ErrorActionPreference = 'Continue'
  $cible = if ($niveau -eq 'integration' -or $niveau -eq 'verrou') { 'programme' } else { 'essais' }
  # Windows peut encore tenir l'exécutable précédent : on réessaie une fois avant de déclarer le défaut
  # invalide.
  # Compilé dans ce processus : lancer un PowerShell par défaut coûterait autant que la compilation.
  $compiler = Join-Path $dossier 'outils\compiler.ps1'
  try { & $compiler -Cible $cible *> $null } catch { Start-Sleep -Seconds 2; try { & $compiler -Cible $cible *> $null } catch { return 'invalide' } }
  if ($niveau -eq 'verrou') {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $dossier 'essais\verrou.ps1') -Exe (Join-Path $dossier 'sortie\Design.exe') *> (Join-Path $dossier 'essai.log')
    if ($LASTEXITCODE -eq 3) { return 'non jugé' }
  } elseif ($niveau -eq 'integration') {
    # D'abord les sections qui l'ont trouvé la fois précédente, puis l'intégration complète. Code 2 : section
    # inconnue. Code 3 : l'écran n'était pas libre, le défaut n'est pas jugé.
    $int = Join-Path $dossier 'essais\integration.ps1'; $exe = Join-Path $dossier 'sortie\Design.exe'; $log = Join-Path $dossier 'essai.log'
    if ($premier) {
      & powershell -NoProfile -ExecutionPolicy Bypass -File $int -Exe $exe -ArretAuPremierEchec -Sections $premier *> $log
      if ($LASTEXITCODE -eq 3) { return 'non jugé' }
      if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 2) { return 'tue' }
    }
    & powershell -NoProfile -ExecutionPolicy Bypass -File $int -Exe $exe -ArretAuPremierEchec *> $log
    if ($LASTEXITCODE -eq 3) { return 'non jugé' }
  } else {
    # D'abord le groupe qui l'a trouvé la fois précédente, puis le passage complet, arrêté au premier échec.
    # Code 2 : groupe renommé depuis.
    $a = @('/arret'); if ($maquette) { $a += $maquette }
    $exe = Join-Path $dossier 'sortie\Essais.exe'; $log = Join-Path $dossier 'essai.log'
    # Smart App Control peut refuser un exécutable tout juste compilé : on le rejoue plus tard.
    if ($premier) {
      try { & $exe @a "/groupes:$premier" *> $log } catch { return 'bloqué' }
      if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 2) { return 'tue' }
    }
    try { & $exe @a *> $log } catch { return 'bloqué' }
  }
  if ($LASTEXITCODE -eq 0) { 'survit' } else { 'tue' }
}

# Introduit le défaut, joue les essais, rétablit le fichier et rend le verdict.
$muter = {
  param([string]$dossier, $m, [string]$maquette, $jouer, $historique, [string]$base)
  $f = Join-Path $dossier $m.Fichier
  $texte = [IO.File]::ReadAllText($f).Replace("`r`n", "`n")
  $n = ([regex]::Matches($texte, [regex]::Escape($m.Cherche))).Count
  if ($n -ne 1) { return [pscustomobject]@{ M = $m; R = "trouvé $n fois" } }
  # Écrire à travers le lien changerait la source commune : on le retire d'abord.
  [IO.File]::Delete($f)
  [IO.File]::WriteAllText($f, $texte.Replace($m.Cherche, $m.Remplace))
  $premier = $null; if ($historique -and $historique.ContainsKey($m.Ligne)) { $premier = $historique[$m.Ligne] } elseif ($m.Probable) { $premier = $m.Probable }
  if ($m.Niveau -eq 'integration') { $premier = $m.Sections }
  try { $r = & $jouer $dossier $m.Niveau $maquette $premier } finally { [IO.File]::Delete($f); [void](New-Item -ItemType HardLink -Path $f -Target (Join-Path $base $m.Fichier)) }
  # Premier groupe en échec, ou celui du plantage.
  $g = $null; $log = Join-Path $dossier 'essai.log'
  if ($r -eq 'tue' -and (Test-Path $log)) {
    $l = @(Select-String -Path $log -Pattern '^(?:Groupe|Section) en échec : (.+)$' -Encoding UTF8 | Select-Object -First 1)
    if (-not $l) { $l = @(Select-String -Path $log -Pattern '^Groupe en cours : (\w+)$|^Section (.+) : [\d,]+ s$' -Encoding UTF8 | Select-Object -Last 1) }
    if ($l) { $x = $l[0].Matches[0]; $g = if ($x.Groups[1].Success) { $x.Groups[1].Value } else { $x.Groups[2].Value } }
  }
  [pscustomobject]@{ M = $m; R = $r; G = $g }
}

# Les règles seules ne touchent ni à l'écran ni au Design en marche : rien à remettre.
function Remettre() {
  if ($enSerie.Count -eq 0) { return }
  Get-Process Design -ErrorAction SilentlyContinue | Stop-Process -Force
  Start-Sleep -Milliseconds 300
  [Origine]::Rendre($etatOrigine)
}

$lignes = Get-Content (Join-Path $racine 'essais\mutants.txt') -Encoding UTF8 | Where-Object { $_ -and -not $_.StartsWith('#') }
$mutants = foreach ($l in $lignes) {
  $p = $l -split '(?<!\\)\|'
  [pscustomobject]@{ Niveau = $p[0]; Fichier = $p[1]; Cherche = ($p[2] -replace '\\\|', '|' -replace '\\n', "`n"); Remplace = ($p[3] -replace '\\\|', '|' -replace '\\n', "`n"); Ligne = $l }
}
# Groupe d'essais qui a trouvé chaque défaut.
$fichierHistorique = Join-Path $racine 'sortie\historique_banc.txt'
$historique = @{}
if (Test-Path $fichierHistorique) {
  foreach ($h in (Get-Content $fichierHistorique -Encoding UTF8)) { $i = $h.IndexOf("`t"); if ($i -gt 0) { $historique[$h.Substring($i + 1)] = $h.Substring(0, $i) } }
}
$mutants = @($mutants | Where-Object { $Niveau -eq 'tous' -or $_.Niveau -eq $Niveau -or ($Niveau -eq 'regles' -and $_.Niveau -eq 'maquette') })
if ($Fichiers) {
  $noms = $Fichiers -split ',' | ForEach-Object { $_.Trim() }
  $mutants = @($mutants | Where-Object { $noms -contains (Split-Path -Leaf $_.Fichier) })
  "Fichiers choisis : $($mutants.Count) défaut(s) sur $($lignes.Count)"
  if ($mutants.Count -eq 0) { throw "Aucun défaut pour : $Fichiers" }
}
if ($Modifies) {
  $changes = @{}; $neuves = @{}
  [Console]::OutputEncoding = [Text.Encoding]::UTF8   # Git écrit en UTF-8
  foreach ($f in @(& git -C $racine diff --name-only HEAD) + @(& git -C $racine ls-files -o --exclude-standard)) { $changes[$f.Replace('/', '\')] = $true }
  if ($LASTEXITCODE -ne 0) { throw '-Modifies demande Git et un dépôt' }
  foreach ($l in @(& git -C $racine -c core.quotepath=off diff -U0 HEAD -- essais/mutants.txt)) { if ($l -match '^\+[a-z]+\|') { $neuves[$l.Substring(1)] = $true } }
  $mutants = @($mutants | Where-Object { $changes.ContainsKey($_.Fichier) -or $neuves.ContainsKey($_.Ligne) })
  "Fichiers changés : $($mutants.Count) défaut(s) sur $($lignes.Count)"
  if ($mutants.Count -eq 0) { exit 0 }
}
# Groupe qui a trouvé le plus de défauts dans chaque fichier, pour les défauts neufs.
$parFichier = @{}
foreach ($h in $historique.Keys) {
  $p = $h -split '(?<!\\)\|'; if ($p[0] -ne 'regles') { continue }
  if (-not $parFichier.ContainsKey($p[1])) { $parFichier[$p[1]] = @{} }
  $parFichier[$p[1]][$historique[$h]]++
}
foreach ($m in $mutants) {
  if ($m.Niveau -ne 'regles' -or $historique.ContainsKey($m.Ligne) -or -not $parFichier.ContainsKey($m.Fichier)) { continue }
  $m | Add-Member -NotePropertyName Probable -NotePropertyValue ($parFichier[$m.Fichier].GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1).Key
}
$enSerie = @($mutants | Where-Object { $_.Niveau -eq 'integration' -or $_.Niveau -eq 'verrou' })
$enParallele = @($mutants | Where-Object { $_.Niveau -ne 'integration' -and $_.Niveau -ne 'verrou' })

if ($enSerie.Count -gt 0) {
  if (Get-Process Design -ErrorAction SilentlyContinue) { throw 'Design tourne déjà : arrêtez-le avant le banc.' }
  $etatOrigine = [Origine]::Lire()
}

$pool = $null
try {
  $fils = [math]::Max(1, [math]::Min($Paralleles, $enParallele.Count))
  $base = Join-Path $copie 'base'
  New-Item -ItemType Directory $base | Out-Null
  foreach ($s in 'src', 'essais', 'outils') { Copy-Item (Join-Path $racine $s) $base -Recurse }
  $copies = @(for ($i = 0; $i -lt $fils; $i++) {
    $d = Join-Path $copie "c$i"
    foreach ($x in Get-ChildItem $base -Recurse -Directory) { New-Item -ItemType Directory -Force ($d + $x.FullName.Substring($base.Length)) | Out-Null }
    foreach ($x in Get-ChildItem $base -Recurse -File) { New-Item -ItemType HardLink -Path ($d + $x.FullName.Substring($base.Length)) -Target $x.FullName | Out-Null }
    $d
  })

  # Témoins : chaque niveau doit passer sans défaut.
  foreach ($n in @($mutants | ForEach-Object Niveau | Sort-Object -Unique)) {
    $t = & $jouer $copies[0] $n $Maquette
    # Refusé par Windows : rejoué deux fois au plus.
    for ($k = 0; $t -eq 'bloqué' -and $k -lt 2; $k++) { Start-Sleep -Seconds 2; $t = & $jouer $copies[0] $n $Maquette }
    if ($n -eq 'integration' -or $n -eq 'verrou') { Remettre }
    if ($t -ne 'survit' -and $t -ne 'non jugé') {
      "Témoin rouge au niveau $n ($t) : les essais échouent sans mutant ; rien n'est jugé."
      $log = Join-Path $copies[0] 'essai.log'
      if (Test-Path $log) { Get-Content $log | Select-String 'ÉCHEC|chec|Exception|Arrêt au premier|introuvable|tourne déjà' | ForEach-Object { "  $_" } }
      exit 2
    }
  }

  # Sections à jouer d'abord pour chaque défaut, d'après l'historique ou le dossier du fichier. Une sélection
  # qui échoue déjà sur la copie intacte n'est pas utilisée.
  $prevues = @{ 'src\Dock' = '7,8,11 bis,11 ter'; 'src\Capsule' = '11 quater,11 quater bis'; 'src\Lanceur' = '11 quinquies'; 'src\Barre' = '3,4,6,6 bis'; 'src\Widgets' = '11 sexies' }
  $temoinsPartiels = @{}
  foreach ($m in $enSerie) {
    if ($m.Niveau -ne 'integration') { continue }
    $s = $null
    if ($historique.ContainsKey($m.Ligne)) { $s = $historique[$m.Ligne] } else { $s = $prevues[(Split-Path -Parent $m.Fichier)] }
    if (-not $s) { continue }
    if (-not $temoinsPartiels.ContainsKey($s)) {
      & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $copies[0] 'essais\integration.ps1') -Exe (Join-Path $copies[0] 'sortie\Design.exe') -Sections $s *> (Join-Path $copies[0] 'temoin_partiel.log')
      $temoinsPartiels[$s] = ($LASTEXITCODE -eq 0); Remettre
      if (-not $temoinsPartiels[$s]) { "Témoin partiel rouge (sections $s) : ces défauts passent directement à l'intégration complète." }
    }
    if ($temoinsPartiels[$s]) { $m | Add-Member -NotePropertyName Sections -NotePropertyValue $s -Force }
  }

  $resultats = New-Object System.Collections.ArrayList
  if ($enParallele.Count -gt 0) {
    $debut = Get-Date
    $pool = [RunspaceFactory]::CreateRunspacePool(1, $fils); $pool.Open()
    $taches = @(for ($i = 0; $i -lt $fils; $i++) {
      $lot = @(for ($k = $i; $k -lt $enParallele.Count; $k += $fils) { $enParallele[$k] })
      $ps = [PowerShell]::Create(); $ps.RunspacePool = $pool
      [void]$ps.AddScript({
        param($dossier, $lot, $maquette, $jouer, $muter, $historique, $base)
        $jouer = [scriptblock]::Create($jouer); $muter = [scriptblock]::Create($muter)
        foreach ($m in $lot) { & $muter $dossier $m $maquette $jouer $historique $base }
      }).AddArgument($copies[$i]).AddArgument($lot).AddArgument($Maquette).AddArgument($jouer.ToString()).AddArgument($muter.ToString()).AddArgument($historique).AddArgument($base)
      [pscustomobject]@{ Ps = $ps; Attente = $ps.BeginInvoke() }
    })
    foreach ($t in $taches) {
      foreach ($r in $t.Ps.EndInvoke($t.Attente)) { [void]$resultats.Add($r) }
      foreach ($e in $t.Ps.Streams.Error) { "  erreur d'un fil : $e" }
      $t.Ps.Dispose()
    }
    "Règles : $($enParallele.Count) mutant(s) en $fils fil(s), $([math]::Round(((Get-Date) - $debut).TotalSeconds)) s"
  }
  # Refusés par Windows : rejoués un par un, deux fois au plus.
  for ($essai = 0; $essai -lt 2; $essai++) {
    $bloques = @($resultats | Where-Object { $_.R -eq 'bloqué' })
    if ($bloques.Count -eq 0) { break }
    "Rejoués après refus de Windows : $($bloques.Count)"
    foreach ($b in $bloques) { [void]$resultats.Remove($b); [void]$resultats.Add((& $muter $copies[0] $b.M $Maquette $jouer $historique $base)) }
  }
  foreach ($m in $enSerie) { [void]$resultats.Add((& $muter $copies[0] $m $Maquette $jouer $historique $base)); Remettre }

  $tues = 0; $survivants = @(); $invalides = @(); $nonJuges = @(); $bloques = @()
  foreach ($x in $resultats) {
    $m = $x.M; $r = $x.R
    "  $r : $($m.Fichier) : $($m.Cherche -replace "`n", ' ')"
    switch -Regex ($r) {
      '^tue$' { $tues++ }
      '^survit$' { $survivants += "$($m.Fichier) : $($m.Cherche)" }
      '^non jugé$' { $nonJuges += "$($m.Fichier) : $($m.Cherche)" + $(if ($m.Niveau -eq 'verrou') { ' (Windows n''a pas posé le verrou)' } elseif ($m.Niveau -eq 'integration') { ' (écran non libre : voir essai.log de sa copie)' } else { ' (sans -Maquette)' }) }
      '^trouvé' { $invalides += "$($m.Fichier) : « $($m.Cherche) » $r" }
      '^bloqué$' { $bloques += "$($m.Fichier) : $($m.Cherche)" }
      default { $invalides += "$($m.Fichier) : ne compile plus" }
    }
  }
  foreach ($x in $resultats) { if ($x.G) { $historique[$x.M.Ligne] = $x.G } elseif ($x.R -ne 'tue') { $historique.Remove($x.M.Ligne) } }
  $existantes = @{}; foreach ($l in $lignes) { $existantes[$l] = $true }
  New-Item -ItemType Directory -Force (Split-Path -Parent $fichierHistorique) | Out-Null
  [IO.File]::WriteAllLines($fichierHistorique, [string[]]@($historique.Keys | Where-Object { $existantes.ContainsKey($_) } | Sort-Object | ForEach-Object { $historique[$_] + "`t" + $_ }), (New-Object Text.UTF8Encoding $false))
  "$tues mutant(s) tué(s), $($survivants.Count) survivant(s), $($invalides.Count) invalide(s), $($nonJuges.Count) non jugé(s), $($bloques.Count) bloqué(s) par Windows"
  $survivants | ForEach-Object { "  survivant : $_" }
  $invalides | ForEach-Object { "  invalide : $_" }
  $nonJuges | ForEach-Object { "  non jugé : $_" }
  $bloques | ForEach-Object { "  bloqué par Windows, non jugé : $_" }
  if ($survivants.Count -gt 0 -or $invalides.Count -gt 0 -or $bloques.Count -gt 0) { exit 1 }
  if ($nonJuges.Count -gt 0) { exit 3 }
} finally {
  if ($pool) { $pool.Close(); $pool.Dispose() }
  Remettre
  if (Test-Path $copie) { Remove-Item $copie -Recurse -Force }
  if (Test-Path $copie) { "Copie de travail non retirée : $copie" }
}
