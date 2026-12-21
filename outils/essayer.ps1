# Compile, puis joue les essais des règles et l'essai d'intégration. Rend 0 si tout passe.
# Usage : powershell -ExecutionPolicy Bypass -File outils\essayer.ps1 [-SansIntegration] [-Maquette <dossier
# du prototype HTML>]
param([string]$Maquette, [switch]$SansIntegration)
$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
# PowerShell 5 lit en ANSI un script sans BOM, et les accents deviennent faux sans erreur. Tout script
# accentué doit donc commencer par EF BB BF.
$sansMarque = @(Get-ChildItem -Path $racine -Filter *.ps1 -Recurse | Where-Object { $_.FullName -notlike (Join-Path $racine 'sortie\*') } | Where-Object {
  $o = [IO.File]::ReadAllBytes($_.FullName)
  -not ($o.Length -ge 3 -and $o[0] -eq 0xEF -and $o[1] -eq 0xBB -and $o[2] -eq 0xBF) -and @($o -ge 0x80).Count -gt 0
})
if ($sansMarque.Count) { $sansMarque | ForEach-Object { "Script accentué sans marque UTF-8 : $($_.FullName)" }; exit 1 }
# Windows verrouille Design.exe quand il tourne. Les essais compilent les mêmes sources : ils suffisent alors.
$exe = Join-Path $racine 'sortie\Design.exe'
$tourne = $SansIntegration -and @(Get-Process Design -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }).Count -gt 0
if ($tourne) { 'Design tourne : seuls les essais sont recompilés' }
try { & (Join-Path $racine 'outils\compiler.ps1') -Cible $(if ($tourne) { 'essais' } else { 'tout' }) } catch { "$_"; exit 1 }
$a = @(); if ($Maquette) { $a = @($Maquette) }
& (Join-Path $racine 'sortie\Essais.exe') @a
if ($LASTEXITCODE -ne 0) { exit 1 }
if (-not $SansIntegration) {
  & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $racine 'essais\integration.ps1')
  if ($LASTEXITCODE -ne 0) { exit 1 }
  # Code 3 : Windows n'a pas posé le verrou. Le reste n'échoue pas pour autant.
  & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $racine 'essais\verrou.ps1')
  if ($LASTEXITCODE -eq 1) { exit 1 }
}
