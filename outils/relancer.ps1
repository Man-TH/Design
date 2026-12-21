# Arrête Design et le relance par WMI, détaché de la console. Lancé depuis une application empaquetée (MSIX),
# il écrirait sinon dans le registre privé de ce paquet.
# Usage : powershell -ExecutionPolicy Bypass -File outils\relancer.ps1 [-SansRelance]
param([switch]$SansRelance)
$ErrorActionPreference = 'Stop'
$sortie = Join-Path (Split-Path $PSScriptRoot) 'sortie'
$exe = Join-Path $sortie 'Design.exe'
if (-not (Test-Path $exe)) { throw "absent : $exe" }
if (Get-Process Design -ErrorAction SilentlyContinue) {
  # Design vient peut-être de démarrer et n'écoute pas encore « /quitter » : on renvoie l'ordre toutes les 2
  # s.
  $fin = (Get-Date).AddSeconds(10); $envoi = [datetime]::MinValue
  while ((Get-Process Design -ErrorAction SilentlyContinue) -and (Get-Date) -lt $fin) {
    if ((Get-Date) -ge $envoi) { & $exe /quitter; $envoi = (Get-Date).AddSeconds(2) }
    Start-Sleep -Milliseconds 200
  }
  if (Get-Process Design -ErrorAction SilentlyContinue) { throw 'Design ne s''est pas arrêté en 10 s' }
}
# Design est arrêté : un essai tué en route a pu laisser ses réglages à la place de ceux de l'utilisateur.
. (Join-Path $PSScriptRoot '..\essais\reglages_gardes.ps1'); RendreReglages (Join-Path $sortie 'donnees')
if ($SansRelance) { 'Design arrêté'; exit 0 }
$r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = '"' + $exe + '"'; CurrentDirectory = $sortie }
if ($r.ReturnValue -ne 0) {
  # Smart App Control peut refuser un exécutable tout juste compilé (journal CodeIntegrity, événements 3077 et
  # 3118). Il faut le recompiler.
  $refus = @(Get-WinEvent -LogName 'Microsoft-Windows-CodeIntegrity/Operational' -MaxEvents 20 -ErrorAction SilentlyContinue |
    Where-Object { $_.Id -in 3077, 3118 -and $_.TimeCreated -gt (Get-Date).AddMinutes(-2) }).Count
  if ($refus -gt 0) { throw "lancement refusé par Windows (contrôle des applications) : recompiler (outils\compiler.ps1 -Cible programme) puis relancer" }
  throw "lancement refusé par WMI (code $($r.ReturnValue))"
}
"Design relancé (processus $($r.ProcessId))"
