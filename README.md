# Gestão de Demandas

Sistema web para controle de demandas (tickets) diárias, semanais, mensais e avulsas, para filiais sob uma mesma gestora.

**Stack:** ASP.NET Core (.NET 10) · EF Core · PostgreSQL 17 · Angular · Render.

> Princípio do projeto: **sem dados mockados**. Nada de dados fictícios na UI ou no banco, e os testes de integração rodam contra um PostgreSQL real.

## Pré-requisitos

- .NET SDK 10.0.404+ (fixado em `backend/global.json`)
- PostgreSQL 17 rodando localmente (porta 5432)
- Node.js 24 + Angular CLI (a partir da etapa do front-end)

## Configuração local (uma vez)

### 1. Proteção contra vazamento de segredos (obrigatório)

```powershell
winget install Gitleaks.Gitleaks
git config core.hooksPath .githooks
```

O hook `.githooks/pre-commit` roda o **gitleaks** sobre o que está no stage e **bloqueia o commit** se encontrar senha, token, chave ou connection string. Também bloqueia se o gitleaks não estiver instalado.

### 2. Banco de dados local

```powershell
cd backend
powershell -ExecutionPolicy Bypass -File .\scripts\setup-db-local.ps1
```

O script pede a senha do superusuário `postgres` e então:

- cria o usuário `gestao_app` (sem superuser) e os bancos `gestao_demandas_dev` e `gestao_demandas_test`;
- gera uma senha aleatória para o `gestao_app` e salva as connection strings **somente** no `dotnet user-secrets` da API.

Nenhum segredo é versionado.

## Comandos

```powershell
cd backend
dotnet build -warnaserror
dotnet test
dotnet list package --vulnerable --include-transitive
dotnet run --project src/GestaoDemandas.Api   # GET /health
```

## Estrutura

```
backend/
  src/    Domain · Application · Infrastructure · Api
  tests/  Domain.Tests · Application.Tests · Api.IntegrationTests
  scripts/setup-db-local.ps1
```
