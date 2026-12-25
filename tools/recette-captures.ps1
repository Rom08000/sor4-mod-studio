# Captures de contrôle avant publication (Windows, PowerShell).
# Lance SOR4 Mod Studio en mode capture, hors écran, sur une COPIE des données, puis affiche le contrôle automatique
# des textes coupés. Usage :
#   powershell -ExecutionPolicy Bypass -File tools\recette-captures.ps1 -Exe .\SOR4ModStudio.exe -Out C:\SOR4Test\shots
# Les images (une par écran, plus « _full » pour la page entière) sont à regarder avant de publier.
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$Out = "$env:TEMP\sor4ms-recette",
    [string]$Data = "",
    [string]$Steps = "accueil;assistant;assistant@niveau;assistant@niveau-ile-temple;niveaux;niveaux@0;histoires;survie;reglages;aide"
)
$ErrorActionPreference = "Stop"
if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
$copy = $null
if ($Data -ne "") {
    # Copie des données : le mode capture peut créer des niveaux d'essai, jamais dans les vraies données.
    $copy = Join-Path $env:TEMP ("sor4ms-donnees-" + [guid]::NewGuid().ToString("N"))
    Copy-Item -Recurse $Data $copy
    # Les niveaux (Documents\SOR4 Mod Studio\Niveaux) suivent dans la copie, sinon ils apparaissent tous « introuvables ».
    $levels = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "SOR4 Mod Studio\Niveaux"
    if (Test-Path $levels) { Copy-Item -Recurse $levels (Join-Path $copy "mes-niveaux") }
    $env:SOR4MS_DATA = $copy
}
$env:SOR4MS_SHOTS = $Out
$env:SOR4MS_SHOTSTEPS = $Steps
try {
    $p = Start-Process -FilePath $Exe -PassThru
    if (-not $p.WaitForExit(600000)) { $p.Kill(); throw "Captures trop longues (10 min) : arrêt." }
}
finally {
    Remove-Item Env:SOR4MS_SHOTS, Env:SOR4MS_SHOTSTEPS -ErrorAction SilentlyContinue
    if ($copy) { Remove-Item Env:SOR4MS_DATA -ErrorAction SilentlyContinue; Remove-Item -Recurse -Force $copy -ErrorAction SilentlyContinue }
}
$n = (Get-ChildItem $Out -Filter *.png).Count
Write-Host "$n capture(s) dans $Out"
$check = Join-Path $Out "controle.txt"
if (Test-Path $check) { Get-Content $check } else { Write-Warning "controle.txt absent : la capture n'est pas allée au bout (voir le journal)." }
