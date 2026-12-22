# Lance la démonstration locale (Docker Desktop requis). « -Reinitialiser » efface les données fictives et recommence.
param([switch]$Reinitialiser, [int]$Port = 4300)

$compose = Join-Path $PSScriptRoot '../docker/docker-compose.demo.yml'
$fichierEnv = Join-Path $PSScriptRoot '../docker/.env.demo'
$adresse = "http://localhost:$Port"
$env:KD_PORT_DEMO = "$Port"

docker info *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host "Docker ne répond pas. Ouvrir Docker Desktop, attendre qu'il soit prêt, puis relancer." -ForegroundColor Red
    exit 1
}

# Mot de passe SQL propre à ce poste, jamais commité (.env.demo est ignoré par git).
if (-not (Test-Path $fichierEnv)) {
    Set-Content -Path $fichierEnv -Encoding ascii -Value "SQL_SA_MOT_DE_PASSE=Kd1-$([guid]::NewGuid().ToString('N'))"
}

$pile = @('compose', '--env-file', $fichierEnv, '-f', $compose)
if ($Reinitialiser) {
    docker @pile down -v
}

Write-Host 'Construction et démarrage (long la première fois : téléchargement de SQL Server et .NET)...'
docker @pile up -d --build
if ($LASTEXITCODE -ne 0) {
    Write-Host "Échec du démarrage. Le message d'erreur est au-dessus." -ForegroundColor Red
    exit 1
}

foreach ($essai in 1..60) {
    try {
        if ((Invoke-WebRequest "$adresse/health" -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200) {
            Write-Host "Prêt : $adresse" -ForegroundColor Green
            if ($env:OS -eq 'Windows_NT') { Start-Process $adresse }
            exit 0
        }
    }
    catch { Start-Sleep -Seconds 2 }
}

Write-Host "L'application n'a pas répondu. Journal de l'API :" -ForegroundColor Red
docker @pile logs --tail 40 api
exit 1
