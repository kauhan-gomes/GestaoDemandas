<#
.SYNOPSIS
  Prepara o PostgreSQL LOCAL de desenvolvimento do GestaoDemandas.

.DESCRIPTION
  - Cria (de forma idempotente) o usuário de aplicação 'gestao_app' (sem superuser, sem createdb, sem createrole)
    e os bancos 'gestao_demandas_dev' e 'gestao_demandas_test', com o 'gestao_app' como dono.
  - Gera uma senha aleatória forte para o 'gestao_app' e a guarda SOMENTE no 'dotnet user-secrets'
    do projeto da API. Nenhuma senha é gravada em arquivo versionado nem passada pela linha de comando.
  - A senha do superusuário 'postgres' é pedida interativamente pelo próprio psql (-W).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\scripts\setup-db-local.ps1
#>
[CmdletBinding()]
param(
    [string]$PsqlPath = 'C:\Program Files\PostgreSQL\17\bin\psql.exe',
    [string]$PgHost = 'localhost',
    [int]$Port = 5432,
    [string]$SuperUser = 'postgres'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if (-not (Test-Path $PsqlPath)) { throw "psql não encontrado em '$PsqlPath'." }

$apiProject = (Resolve-Path (Join-Path $PSScriptRoot '..\src\GestaoDemandas.Api\GestaoDemandas.Api.csproj')).Path

# Senha aleatória criptograficamente segura (apenas alfanuméricos, evitando problemas de escape).
$alfabeto = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
$senhaApp = -join ($bytes | ForEach-Object { $alfabeto[$_ % $alfabeto.Length] })

# O SQL não contém segredo (a senha vem de variável de ambiente via \getenv), então pode ir para arquivo temporário.
$sql = @'
\set ON_ERROR_STOP on
\getenv app_password GD_APP_PASSWORD

SELECT format('CREATE ROLE gestao_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD %L', :'app_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'gestao_app') \gexec

SELECT format('ALTER ROLE gestao_app WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD %L', :'app_password') \gexec

SELECT 'CREATE DATABASE gestao_demandas_dev OWNER gestao_app ENCODING ''UTF8'''
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'gestao_demandas_dev') \gexec

SELECT 'CREATE DATABASE gestao_demandas_test OWNER gestao_app ENCODING ''UTF8'''
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'gestao_demandas_test') \gexec

REVOKE ALL ON DATABASE gestao_demandas_dev FROM PUBLIC;
REVOKE ALL ON DATABASE gestao_demandas_test FROM PUBLIC;
'@

$sqlFile = Join-Path ([System.IO.Path]::GetTempPath()) ("gd-setup-{0}.sql" -f [guid]::NewGuid())
[System.IO.File]::WriteAllText($sqlFile, $sql, (New-Object System.Text.UTF8Encoding $false))

$env:GD_APP_PASSWORD = $senhaApp
try {
    Write-Host "Conectando como '$SuperUser'. Digite a senha do '$SuperUser' quando solicitado:" -ForegroundColor Cyan
    & $PsqlPath -h $PgHost -p $Port -U $SuperUser -d postgres -W -q -v ON_ERROR_STOP=1 -f $sqlFile
    if ($LASTEXITCODE -ne 0) { throw "psql retornou código $LASTEXITCODE. Nada foi salvo no user-secrets." }
}
finally {
    Remove-Item Env:\GD_APP_PASSWORD -ErrorAction SilentlyContinue
    Remove-Item $sqlFile -ErrorAction SilentlyContinue
}

$base = "Host=$PgHost;Port=$Port;Username=gestao_app;Password=$senhaApp"
dotnet user-secrets set 'ConnectionStrings:Default' "$base;Database=gestao_demandas_dev" --project $apiProject | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Falha ao gravar ConnectionStrings:Default no user-secrets.' }
dotnet user-secrets set 'ConnectionStrings:Testes' "$base;Database=gestao_demandas_test" --project $apiProject | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Falha ao gravar ConnectionStrings:Testes no user-secrets.' }

Write-Host 'Pronto: bancos criados e connection strings salvas no dotnet user-secrets da API.' -ForegroundColor Green
