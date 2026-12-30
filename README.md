# Gestão de Demandas

Sistema web para controle de demandas (tickets) diárias, semanais, mensais e avulsas em múltiplas filiais sob uma mesma gestora.

**Stack:** ASP.NET Core (.NET 10 LTS · `Kauhan.Backend v0.2.0`) · EF Core 10 · PostgreSQL (Supabase em produção / PostgreSQL 17 local) · SignalR · Angular 22 · `@kauhan/ui v0.8.0` (Design System oficial — preset Corporate, Light & Dark WCAG AA) · Render (Docker).

> Princípio do projeto: **sem dados mockados**. Nada de dados fictícios na UI ou no banco, e os testes de integração e E2E rodam contra um PostgreSQL real.

## Principais funcionalidades

- **Gestão multi-filial com calendário real:** expediente configurável por dia da semana (incluindo sábado) e datas sem expediente/feriados por filial.
- **Tickets avulsos e Modelos Recorrentes:** geração automática idempotente (diária, semanal e mensal, com opção *somente dias úteis* e prévia ao vivo das próximas 5 gerações).
- **Checklist de subtarefas:** até 30 subtarefas por ticket ou modelo recorrente (herdadas automaticamente a cada ocorrência gerada), com barra de progresso no detalhe e selos `X/Y` na Minha Fila e no Kanban.
- **Gestão de tempo, lotação e foco único:**
  - **Lotação ao atribuir/reatribuir:** exibe em tempo real quem está `Livre`, quantos tickets cada funcionário tem em execução, pausados, na fila, atrasados e o total de horas estimadas pendentes (`GET /api/usuarios/carga`).
  - **Foco único com pausa automática:** iniciar ou retomar um ticket pausa automaticamente qualquer outro ticket que estava em execução ativa pelo mesmo funcionário; pausas voluntárias (`Pausar` / `Retomar foco`) também são descontadas do tempo útil líquido.
  - **Tempo estimado × realizado e cronômetro ao vivo:** estimativa opcional (`5..2400 min`) com atalhos rápidos (`15 min`, `30 min`, `1 h`, `2 h`, `4 h`), cronômetro líquido ao vivo na Minha Fila, Kanban e Detalhe, e comparativo *Tempo médio estimado × Tempo útil líquido* no Dashboard.
- **Fechamento com evidência e histórico completo:** relato obrigatório *"O que foi feito"* na conclusão, comentários de andamento (`Ctrl + Enter`), impedimentos com motivo, ajuste auditado de horários e trilha completa de auditoria (`Antes → Depois`).
- **Central de Notificações e Tempo Real (SignalR):** sininho na barra superior com contador de não lidas e atualização instantânea via WebSocket autenticado (`/hubs/demandas`) em todas as telas abertas.
- **Exportação de relatórios:** download em **CSV compatível com Excel PT-BR** (UTF-8 com BOM, separador `;` e proteção contra *CSV Formula Injection*) e **Impressão / PDF** multipágina (`@media print`) em **Tickets** e no **Dashboard**.
- **Modo Claro/Escuro e PWA:** identidade visual vetorial própria, alternância de tema em 1 clique e manifesto PWA instalável.

## Pré-requisitos (desenvolvimento local)

- .NET SDK 10.0.404+ (fixado em `backend/global.json`)
- PostgreSQL 17 rodando localmente (porta 5432)
- Node.js 24 + npm 11 (frontend Angular 22)

## Rodando localmente

```powershell
# Terminal 1 — API (https://localhost:7096; aplica migrations e cria a gestora inicial)
cd backend
dotnet run --project src/GestaoDemandas.Api --launch-profile https

# Terminal 2 — Frontend (http://localhost:4200; /api e /hubs são encaminhados pelo proxy)
cd frontend
npm ci
npm start
```

## Frontend

```powershell
cd frontend
npm run lint          # angular-eslint (zero erros)
npm test              # testes unitários (Vitest) — funções puras, sem mocks
npm run build         # build de produção (zero warnings)
npm audit             # auditoria de vulnerabilidades npm
npm run e2e           # Playwright: navegador real + API real + PostgreSQL real (banco de testes)
```

O E2E limpa o banco `gestao_demandas_test`, sobe a API (porta 5299) e o Angular (porta 4299) com **segredos aleatórios gerados a cada execução** e roda os cenários no Chromium.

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

O script pede a senha do superusuário `postgres`, cria o usuário `gestao_app` (sem superuser) e os bancos `gestao_demandas_dev` e `gestao_demandas_test`, gera uma senha aleatória e grava as connection strings **somente** no `dotnet user-secrets` da API. Nenhum segredo é versionado.

### 3. Autenticação local (chave JWT + gestora inicial)

```powershell
cd backend
powershell -ExecutionPolicy Bypass -File .\scripts\configurar-auth-local.ps1
```

Gera uma chave JWT aleatória e pede nome, e-mail e **senha provisória** da primeira gestora (digitada de forma oculta), salvando apenas no `dotnet user-secrets`. Em produção, as mesmas chaves vêm de variáveis de ambiente: `Jwt__ChaveAssinatura`, `Seed__GestoraEmail`, `Seed__GestoraSenha`, `Seed__GestoraNome`.

## Verificação e qualidade

```powershell
cd backend
powershell -ExecutionPolicy Bypass -File .\scripts\verificar.ps1   # build -warnaserror, testes, cobertura mínima, NuGet/npm audit e gitleaks
```

**Contrato da API:** o teste `ContratoApiTests` compara o OpenAPI gerado com `tests/.../Regressao/contrato-openapi.v1.json`. Se uma mudança de contrato for intencional, rode `$env:ATUALIZAR_CONTRATO='1'; dotnet test --filter "FullyQualifiedName~ContratoApiTests"`, revise o diff e versione.

Comandos individuais do backend:

```powershell
cd backend
dotnet tool restore                                  # dotnet-ef
dotnet build -warnaserror
dotnet test                                          # unitários + integração no PostgreSQL real (gestao_demandas_test)
dotnet test -s coverlet.runsettings                  # com cobertura (ignora migrations geradas)
dotnet list package --vulnerable --include-transitive
```

### Migrations (EF Core)

```powershell
cd backend
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef migrations add <Nome> -p src/GestaoDemandas.Infrastructure -s src/GestaoDemandas.Api -o Persistencia/Migracoes
dotnet ef migrations script -p src/GestaoDemandas.Infrastructure -s src/GestaoDemandas.Api   # revisar o SQL
```

## Estrutura

```text
backend/
  src/      Domain · Application · Infrastructure · Api (Controllers + SignalR Hub)
  tests/    Domain.Tests · Application.Tests · Api.IntegrationTests
  scripts/  setup-db-local.ps1 · configurar-auth-local.ps1 · verificar.ps1
frontend/
  src/app/  core · layout · admin · tickets · modelos · dashboard · paginas
  public/   favicon.svg · ícones PWA · manifest.webmanifest
  e2e/      cenários Playwright ponta a ponta
```

## Produção (Render + Supabase PostgreSQL)

O sistema roda em produção combinando:

1. **Web Service Docker no Render (`Dockerfile` multi-stage não-root):** serve a API ASP.NET Core 10 (`/api/*`), o hub SignalR (`/hubs/demandas`), o health check (`/health`) e o bundle estático do Angular 22 (`wwwroot`) na mesma origem (sem CORS e com cookies `HttpOnly; Secure; SameSite=Strict`).
2. **Banco PostgreSQL permanente no Supabase (`us-east-1`):** conectado via *Session Pooler* IPv4 com TLS obrigatório (`SSL Mode=Require;Maximum Pool Size=10;`) e API pública PostgREST desativada (menor privilégio).
3. **Keep-alive automático no Supabase (`pg_cron` + `pg_net`):** jobs agendados no próprio PostgreSQL chamam `GET /health` a cada **10 minutos exatos das 07:00 às 22:50 BRT**, mantendo o serviço acordado durante todo o horário de operação sem estourar a franquia mensal de horas gratuitas do Render.

### Variáveis de ambiente essenciais no Render

- `ConnectionStrings__Default`: connection string Npgsql/URI do Session Pooler do Supabase (`SSL Mode=Require`).
- `Database__MigrarNaInicializacao`: `true` no plano Free (aplica novas migrations automaticamente ao subir o container).
- `Jwt__ChaveAssinatura`: chave aleatória de 64 bytes em Base64.
- `Seed__GestoraEmail`, `Seed__GestoraNome`, `Seed__GestoraSenha`: usados apenas na primeira inicialização caso não exista nenhuma gestora cadastrada.

## Roteiro de testes manuais

Veja o passo a passo completo para validar todos os perfis e funcionalidades em [ROTEIRO-TESTES.md](./ROTEIRO-TESTES.md).
