<#
.SYNOPSIS
  Verificação completa de regressão do backend (rode antes de cada commit/etapa).

.DESCRIPTION
  Falha (código de saída 1) se QUALQUER item regredir:
    1. build com warnings tratados como erro (analisadores/SAST);
    2. todos os testes (unitários + integração no PostgreSQL real + contrato OpenAPI);
    3. cobertura mínima de linhas por camada;
    4. pacotes NuGet com vulnerabilidade conhecida (inclui transitivos);
    5. segredos no histórico do Git (gitleaks).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\scripts\verificar.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$backend = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$raiz = (Resolve-Path (Join-Path $backend '..')).Path
$coberturaMinima = [ordered]@{
    'GestaoDemandas.Domain'         = 0.90
    'GestaoDemandas.Application'    = 0.90
    'GestaoDemandas.Infrastructure' = 0.85
    'GestaoDemandas.Api'            = 0.85
}
$falhas = New-Object System.Collections.Generic.List[string]

function Etapa([string]$nome) { Write-Host "`n=== $nome ===" -ForegroundColor Cyan }

Push-Location $backend
try {
    Etapa '1/5 Build (warnings = erro)'
    dotnet build -warnaserror --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'Build falhou.' }

    Etapa '2/5 Testes + cobertura'
    Get-ChildItem tests -Recurse -Directory -Filter TestResults | Remove-Item -Recurse -Force
    dotnet test --no-build -s coverlet.runsettings --nologo -v q
    if ($LASTEXITCODE -ne 0) { $falhas.Add('Há testes falhando.') }

    Etapa '3/5 Cobertura mínima por camada'
    $linhas = @{}
    foreach ($arquivo in Get-ChildItem tests -Recurse -Filter coverage.cobertura.xml) {
        [xml]$xml = Get-Content $arquivo.FullName
        foreach ($pacote in $xml.coverage.packages.package) {
            $taxa = [double]$pacote.'line-rate'
            if (-not $linhas.ContainsKey($pacote.name) -or $linhas[$pacote.name] -lt $taxa) { $linhas[$pacote.name] = $taxa }
        }
    }
    foreach ($camada in $coberturaMinima.Keys) {
        $taxa = if ($linhas.ContainsKey($camada)) { $linhas[$camada] } else { 0 }
        $ok = $taxa -ge $coberturaMinima[$camada]
        $cor = if ($ok) { 'Green' } else { 'Red' }
        Write-Host ("{0,-32} {1,7:P1}  (mínimo {2:P0})" -f $camada, $taxa, $coberturaMinima[$camada]) -ForegroundColor $cor
        if (-not $ok) { $falhas.Add("Cobertura de $camada abaixo do mínimo.") }
    }

    Etapa '4/5 Pacotes vulneráveis'
    $vulneraveis = dotnet list package --vulnerable --include-transitive 2>&1 | Select-String 'has the following vulnerable|tem os seguintes pacotes vulneráveis'
    if ($vulneraveis) { $vulneraveis | ForEach-Object { Write-Host $_ -ForegroundColor Red }; $falhas.Add('Há pacotes vulneráveis.') }
    else { Write-Host 'Nenhum pacote vulnerável.' -ForegroundColor Green }
}
finally {
    Pop-Location
}

Etapa '5/5 Segredos no histórico (gitleaks)'
if (Get-Command gitleaks -ErrorAction SilentlyContinue) {
    gitleaks git $raiz --redact --no-banner
    if ($LASTEXITCODE -ne 0) { $falhas.Add('gitleaks encontrou possíveis segredos.') }
}
else {
    $falhas.Add('gitleaks não encontrado no PATH (winget install Gitleaks.Gitleaks).')
}

if ($falhas.Count -gt 0) {
    Write-Host "`nVERIFICAÇÃO FALHOU:" -ForegroundColor Red
    $falhas | ForEach-Object { Write-Host " - $_" -ForegroundColor Red }
    exit 1
}

Write-Host "`nVERIFICAÇÃO OK: build, testes, cobertura, dependências e segredos." -ForegroundColor Green
