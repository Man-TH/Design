# Compile Design et ses essais avec le compilateur C# livré avec Windows (.NET Framework 4.8).
# Ne recompile que ce qui a changé ; les deux programmes se compilent en même temps.
# Usage : powershell -ExecutionPolicy Bypass -File outils\compiler.ps1 [-Cible tout|programme|essais]
param([ValidateSet('tout', 'programme', 'essais')][string]$Cible = 'tout')
$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
$sortie = Join-Path $racine 'sortie'
New-Item -ItemType Directory -Force $sortie | Out-Null
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$sources = Get-ChildItem (Join-Path $racine 'src') -Recurse -Filter *.cs | ForEach-Object FullName
$communs = @('-nologo', '-optimize+', '-unsafe', '-warn:4', '-warnaserror+', '-nowarn:1591', '-r:System.dll', '-r:System.Core.dll', '-r:System.Management.dll', '-r:Accessibility.dll', '-r:System.Data.dll')
# Métadonnées WinRT fournies par Windows, et façade System.Runtime qui les relie au Framework.
$meta = Join-Path $env:WINDIR 'System32\WinMetadata'
# Composition, notifications, vecteurs et couleurs.
$communs += @('-r:System.Runtime.dll', '-r:System.Runtime.InteropServices.WindowsRuntime.dll', "-r:$fw\System.Runtime.WindowsRuntime.dll", '-r:System.Numerics.dll', "-r:$fw\System.Numerics.Vectors.dll", '-r:System.Web.Extensions.dll') + (@('Windows.Foundation', 'Windows.Media', 'Windows.Storage', 'Windows.Graphics', 'Windows.UI', 'Windows.ApplicationModel', 'Windows.Devices') | ForEach-Object { '-r:' + (Join-Path $meta ($_ + '.winmd')) })

$essais = Get-ChildItem (Join-Path $racine 'essais') -Filter *.cs | ForEach-Object FullName
$manifeste = "$racine\src\Design.manifest"
$cibles = @(
  # Les essais envoient une vraie notification, décrite en XML (Windows.Data).
  if ($Cible -ne 'programme') { @{ Nom = 'Essais'; Sources = @($sources) + @($essais); Options = @(('-r:' + (Join-Path $meta 'Windows.Data.winmd')), '-target:exe', '-main:Design.Essais.Lanceur') } }
  if ($Cible -ne 'essais') { @{ Nom = 'Design'; Sources = @($sources); Options = @('-target:winexe') } }
)

# Empreinte de tout ce qui entre dans un exécutable : liste, tailles et dates des sources, ce script, et
# l'exécutable produit.
function Empreinte($c) {
  $exe = "$sortie\$($c.Nom).exe"
  if (-not (Test-Path $exe)) { return '' }
  (@($c.Sources) + $manifeste, $PSCommandPath, $csc, $exe | ForEach-Object { $_ } | ForEach-Object { $f = [IO.FileInfo]$_; "$($f.FullName)|$($f.Length)|$($f.LastWriteTimeUtc.Ticks)" }) -join "`n"
}

$lances = foreach ($c in $cibles) {
  $c.Exe = "$sortie\$($c.Nom).exe"; $c.Temoin = "$sortie\$($c.Nom).empreinte"
  if ((Test-Path $c.Temoin) -and (Test-Path $c.Exe) -and [IO.File]::ReadAllText($c.Temoin) -eq (Empreinte $c)) { "À jour : $($c.Exe)" | Out-Host; continue }
  if ($c.Nom -eq 'Design') {
    # Design verrouille son exécutable quand il tourne : autant le dire clairement.
    $enMarche = @(Get-Process Design -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $c.Exe })
    if ($enMarche.Count -gt 0) { throw "Design tourne depuis $sortie : lancer « Design.exe /quitter » avant de compiler, puis le relancer." }
  }
  # Un échec ne doit pas laisser croire que l'ancien exécutable est le nouveau.
  Remove-Item -Force -ErrorAction SilentlyContinue $c.Exe, $c.Temoin
  # Les chemins passent par un fichier de réponse : la ligne de commande de Windows est bornée.
  $reponse = "$sortie\$($c.Nom).rsp"
  [IO.File]::WriteAllLines($reponse, [string[]](@($communs | Where-Object { $_ -ne '-nologo' }) + $c.Options + "-out:$($c.Exe)" + "-win32manifest:$manifeste" + $c.Sources | ForEach-Object { if ($_ -match '^(-[^:]+:)(.*\\.*)$') { $matches[1] + '"' + $matches[2] + '"' } elseif ($_ -notlike '-*') { '"' + $_ + '"' } else { $_ } }))
  $i = New-Object Diagnostics.ProcessStartInfo $csc, "-nologo @`"$reponse`""
  $i.UseShellExecute = $false; $i.CreateNoWindow = $true; $i.RedirectStandardOutput = $true
  $c.Processus = [Diagnostics.Process]::Start($i)
  $c.Lecture = $c.Processus.StandardOutput.ReadToEndAsync()
  $c
}
$rates = @()
foreach ($c in $lances) {
  $texte = $c.Lecture.Result; $c.Processus.WaitForExit()
  Remove-Item -Force -ErrorAction SilentlyContinue "$sortie\$($c.Nom).rsp"
  if ($texte.Trim()) { $texte.Trim() }
  if ($c.Processus.ExitCode -ne 0) { $rates += $c.Nom; continue }
  [IO.File]::WriteAllText($c.Temoin, (Empreinte $c))
  "Compilé : $($c.Exe)"
}
if ($rates.Count) { throw "Compilation en échec : $($rates -join ', ')" }
