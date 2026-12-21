# Lignes du journal écrites depuis une marque (nombre de lignes avant le geste). Au-delà de 1 Mo, le journal
# est archivé et repart de zéro : si la marque dépasse sa longueur, on lit aussi la fin de l'archive.
function LignesDepuis([string]$Chemin, [int]$Marque) {
  $l = @(Get-Content $Chemin -Encoding UTF8)
  if ($l.Count -ge $Marque) { return $l | Select-Object -Skip $Marque }
  @(Get-Content (Join-Path (Split-Path -Parent $Chemin) 'journal.precedent.txt') -Encoding UTF8 -ErrorAction SilentlyContinue) | Select-Object -Skip $Marque
  $l
}

# Dernière ligne qui correspond au motif, au besoin dans l'archive.
function DernierDe([string]$Chemin, [string]$Motif) {
  $r = Select-String -Path $Chemin -Pattern $Motif -Encoding UTF8 | Select-Object -Last 1
  if (-not $r) { $p = Join-Path (Split-Path -Parent $Chemin) 'journal.precedent.txt'; if (Test-Path $p) { $r = Select-String -Path $p -Pattern $Motif -Encoding UTF8 | Select-Object -Last 1 } }
  $r
}
