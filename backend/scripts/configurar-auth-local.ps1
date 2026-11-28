<#
.SYNOPSIS
  Configura a autenticação LOCAL de desenvolvimento do GestaoDemandas (somente no dotnet user-secrets).

.DESCRIPTION
  - Gera uma chave aleatória de 64 bytes (CSPRNG) para assinar os tokens JWT -> Jwt:ChaveAssinatura.
  - Pede o nome, o e-mail e a senha PROVISÓRIA da gestora inicial (senha digitada de forma oculta)
    -> Seed:GestoraNome, Seed:GestoraEmail, Seed:GestoraSenha.
  - A gestora é criada na próxima inicialização da API (se ainda não existir nenhuma gestora)
    e é obrigada a trocar a senha no primeiro acesso.
  Nenhum valor é gravado em arquivo versionado nem exibido na tela.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\scripts\configurar-auth-local.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$apiProject = (Resolve-Path (Join-Path $PSScriptRoot '..\src\GestaoDemandas.Api\GestaoDemandas.Api.csproj')).Path

function Set-Segredo([string]$chave, [string]$valor) {
    dotnet user-secrets set $chave $valor --project $apiProject | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Falha ao gravar $chave no user-secrets." }
}

function ConvertFrom-SecureStringPlain([securestring]$seguro) {
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($seguro)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

# 1) Chave JWT aleatória
$bytes = New-Object byte[] 64
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
Set-Segredo 'Jwt:ChaveAssinatura' ([Convert]::ToBase64String($bytes))
Write-Host 'Chave JWT gerada e salva.' -ForegroundColor Green

# 2) Gestora inicial
$nome = Read-Host 'Nome da gestora'
if ([string]::IsNullOrWhiteSpace($nome)) { $nome = 'Gestora' }

$email = Read-Host 'E-mail da gestora (será o login)'
if ($email -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') { throw 'E-mail inválido.' }

$senha1 = ConvertFrom-SecureStringPlain (Read-Host 'Senha PROVISÓRIA (mín. 10, com maiúscula, minúscula e número)' -AsSecureString)
$senha2 = ConvertFrom-SecureStringPlain (Read-Host 'Confirme a senha provisória' -AsSecureString)
if ($senha1 -cne $senha2) { throw 'As senhas não conferem.' }
if ($senha1.Length -lt 10 -or $senha1 -cnotmatch '[A-Z]' -or $senha1 -cnotmatch '[a-z]' -or $senha1 -notmatch '\d') {
    throw 'A senha deve ter ao menos 10 caracteres, com maiúscula, minúscula e número.'
}

Set-Segredo 'Seed:GestoraNome' $nome.Trim()
Set-Segredo 'Seed:GestoraEmail' $email.Trim()
Set-Segredo 'Seed:GestoraSenha' $senha1
$senha1 = $null; $senha2 = $null

Write-Host 'Pronto: autenticação configurada no user-secrets. Inicie a API para criar a gestora.' -ForegroundColor Green
