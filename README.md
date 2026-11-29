# Gestão de Demandas

Sistema web para controle de demandas (tickets) diárias, semanais, mensais e avulsas, para filiais sob uma mesma gestora.

**Stack:** ASP.NET Core (.NET 10) · EF Core · PostgreSQL 17 · Angular · Render.

> Princípio do projeto: **sem dados mockados**. Nada de dados fictícios na UI ou no banco, e os testes de integração rodam contra um PostgreSQL real.

## Pré-requisitos

- .NET SDK 10.0.404+ (fixado em `backend/global.json`)
- PostgreSQL 17 rodando localmente (porta 5432)
- Node.js 24 + npm 11 (frontend Angular 22)

## Rodando localmente

```powershell
# Terminal 1 — API (https://localhost:7096; aplica migrations e cria a gestora inicial)
cd backend
dotnet run --project src/GestaoDemandas.Api --launch-profile https

# Terminal 2 — Frontend (http://localhost:4200; /api é encaminhado para a API pelo proxy)
cd frontend
npm ci
npm start
```

## Frontend

```powershell
cd frontend
npm run lint          # angular-eslint
npm test              # testes unitários (Vitest) — funções puras, sem mocks
npm run build         # build de produção
npm run e2e           # Playwright: navegador real + API real + PostgreSQL real (banco de testes)
```

O E2E limpa o banco `gestao_demandas_test`, sobe a API (porta 5299) e o Angular (porta 4299) com **segredos aleatórios gerados a cada execução** e roda os cenários no Chromium. Não há dados mockados: tudo passa pela API de verdade.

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

### 3. Autenticação local (chave JWT + gestora inicial)

```powershell
cd backend
powershell -ExecutionPolicy Bypass -File .\scripts\configurar-auth-local.ps1
```

Gera uma chave JWT aleatória e pede o nome, o e-mail e a **senha provisória** da primeira gestora (digitada de forma oculta). Tudo fica só no `dotnet user-secrets`. A gestora é criada na próxima inicialização da API e precisa trocar a senha no primeiro acesso.

Em produção, as mesmas chaves vêm de variáveis de ambiente: `Jwt__ChaveAssinatura`, `Seed__GestoraEmail`, `Seed__GestoraSenha`, `Seed__GestoraNome`.

## Comandos

```powershell
cd backend
powershell -ExecutionPolicy Bypass -File .\scripts\verificar.ps1   # RODE ANTES DE CADA COMMIT: build, testes, cobertura mínima, vulnerabilidades e segredos
```

O `verificar.ps1` falha se qualquer item regredir. A cobertura mínima de linhas é: Domain 90%, Application 90%, Infrastructure 85% e Api 85%.

**Contrato da API:** o teste `ContratoApiTests` compara o OpenAPI gerado com `tests/.../Regressao/contrato-openapi.v1.json`. Se uma mudança de contrato for intencional, rode `$env:ATUALIZAR_CONTRATO='1'; dotnet test`, revise o diff do arquivo e versione.

Comandos individuais:

```powershell
cd backend
dotnet tool restore                                  # dotnet-ef (versão fixa no manifesto)
dotnet build -warnaserror
dotnet test                                          # unitários + integração no PostgreSQL real (gestao_demandas_test)
dotnet test -s coverlet.runsettings                  # com cobertura (ignora migrations geradas)
dotnet list package --vulnerable --include-transitive
dotnet run --project src/GestaoDemandas.Api          # Development: aplica migrations e expõe GET /health
```

### Migrations (EF Core)

```powershell
cd backend
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef migrations add <Nome> -p src/GestaoDemandas.Infrastructure -s src/GestaoDemandas.Api -o Persistencia/Migracoes
dotnet ef migrations script -p src/GestaoDemandas.Infrastructure -s src/GestaoDemandas.Api   # revisar o SQL
```

Em Development, a API aplica as migrations ao iniciar (`Database:MigrarNaInicializacao=true`). Em produção vem desligado por padrão.

## Estrutura

```
backend/
  src/    Domain · Application · Infrastructure · Api
  tests/  Domain.Tests · Application.Tests · Api.IntegrationTests
  scripts/setup-db-local.ps1
```


## Deploy no Render (Free — desenvolvimento/validação)

O projeto publica a API .NET 10 + Angular compilado num único container Docker não-root (`Dockerfile` multi-stage baseado em `aspnet:10.0-noble-chiseled-extra`, com ICU e `tzdata` para `pt-BR` e `America/Sao_Paulo`), servido na mesma origem (`/api/*` + SPA fallback).

### 1. Gerar uma chave JWT forte (64 bytes Base64)

```powershell
$b = New-Object byte[] 64
[System.Security.Cryptography.RandomNumberGenerator]::Fill($b)
[Convert]::ToBase64String($b)
```

### 2. Criar via Blueprint (`render.yaml`)

1. Envie o repositório para o GitHub.
2. No painel do [Render](https://dashboard.render.com), clique em **New → Blueprint** e selecione o repositório.
3. O Render lerá o `render.yaml` e pedirá as 3 variáveis sensíveis (`sync: false`):
   - `Jwt__ChaveAssinatura`: cole a chave Base64 gerada no passo 1.
   - `Seed__GestoraEmail`: e-mail da gestora inicial.
   - `Seed__GestoraSenha`: senha provisória forte (mín. 10 caracteres, maiúscula, minúscula e número).
4. Aguarde o build Docker e o health check `/health` ficar verde.
5. Acesse a URL pública, entre com o e-mail/senha provisória da gestora e troque a senha no primeiro acesso.

> **Observações do plano Free do Render:**
> - O serviço hiberna após ~15 min sem acesso (a primeira abertura demora ~30 s; o gerador de recorrências roda na inicialização e recupera até 31 dias pendentes sem duplicar).
> - O banco PostgreSQL **Free** expira após **30 dias**. Para recriar em ambiente de testes: remova o banco expirado no painel do Render, crie outro PostgreSQL Free (ou rode o Blueprint novamente), reconecte `ConnectionStrings__Default` e reinicie o Web Service (com `Database__MigrarNaInicializacao=true`, as tabelas e a gestora inicial são recriadas automaticamente).
> - **Ao ir para produção (plano pago):** migre o Web Service e o PostgreSQL para planos pagos, defina `Database__MigrarNaInicializacao=false` e mova a aplicação das migrations para um passo de `preDeployCommand`.

## Roteiro de testes manuais

Veja o passo a passo completo para validar todos os perfis e cenários em [ROTEIRO-TESTES.md](./ROTEIRO-TESTES.md).
