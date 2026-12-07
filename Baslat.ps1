$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    docker info --format '{{.OSType}}' | ForEach-Object {
        if ($_ -ne 'linux') { throw 'Docker Linux containers are required.' }
    }
    if ($LASTEXITCODE -ne 0) { throw 'Docker engine is unavailable.' }
    if (-not (Test-Path -LiteralPath '.env')) {
        $saPassword = 'Aa1_' + [guid]::NewGuid().ToString('N')
        $appPassword = 'Aa1_' + [guid]::NewGuid().ToString('N')
        Set-Content -LiteralPath '.env' -Value @(
            ('SQL_SA_PASSWORD=' + $saPassword)
            ('SQL_APP_PASSWORD=' + $appPassword)
        ) -Encoding ascii
    }
    Write-Host 'Gorevli girisi: gorevli / gorevli'
    docker compose up -d --build
    if ($LASTEXITCODE -ne 0) { throw 'Docker Compose failed. Run docker compose ps -a.' }
    docker compose ps -a
}
finally {
    Pop-Location
}
