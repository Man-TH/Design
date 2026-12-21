# Réglages et épingles de l'utilisateur pendant un essai. La copie vit sur le disque : si l'essai est tué avant son
# « finally », le prochain essai ou outils\relancer.ps1 la remet.
function RendreReglages([string]$dossier) {
  foreach ($c in @(Get-ChildItem -LiteralPath $dossier -Filter '*.avant_essai' -File -ErrorAction SilentlyContinue)) {
    Move-Item -LiteralPath $c.FullName -Destination ($c.FullName -replace '\.avant_essai$', '') -Force
    "remis après un essai interrompu : $($c.BaseName)"
  }
}
function GarderReglages([string]$dossier) {
  RendreReglages $dossier
  foreach ($n in 'reglages.txt', 'dock.txt') { $f = Join-Path $dossier $n; if (Test-Path -LiteralPath $f) { Copy-Item -LiteralPath $f "$f.avant_essai" } }
}
function OublierReglages([string]$dossier) { Remove-Item (Join-Path $dossier '*.avant_essai') -ErrorAction SilentlyContinue }
