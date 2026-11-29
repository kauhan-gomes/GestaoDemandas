import { defineConfig, devices } from '@playwright/test';
import { execSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';

const PORTA_API = 5299;
const PORTA_WEB = 4299;

/** Connection string do banco de TESTES: variável de ambiente ou dotnet user-secrets (nunca no código). */
function connectionStringDeTestes(): string {
  if (process.env['E2E_CONNECTION_STRING']) {
    return process.env['E2E_CONNECTION_STRING'];
  }
  const segredos = execSync('dotnet user-secrets list --project ../backend/src/GestaoDemandas.Api', { encoding: 'utf8' });
  const linha = segredos.split(/\r?\n/).find((l) => l.startsWith('ConnectionStrings:Testes = '));
  if (!linha) {
    throw new Error('ConnectionStrings:Testes não encontrada. Rode backend/scripts/setup-db-local.ps1.');
  }
  return linha.slice('ConnectionStrings:Testes = '.length).trim();
}

// O arquivo de configuração é carregado também pelos workers: só o processo principal prepara o ambiente.
if (!process.env['E2E_PREPARADO']) {
  process.env['E2E_CONNECTION_STRING'] = connectionStringDeTestes();
  process.env['E2E_SENHA_GESTORA'] = 'Aa1-' + randomBytes(18).toString('base64url');
  process.env['E2E_SENHA_GESTORA_DEFINITIVA'] = 'Aa1-' + randomBytes(18).toString('base64url');
  process.env['E2E_CHAVE_JWT'] = randomBytes(64).toString('base64');
  execSync('node e2e/preparar-banco.mjs', { stdio: 'inherit', env: process.env });
  process.env['E2E_PREPARADO'] = '1';
}

export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  workers: 1,
  forbidOnly: !!process.env['CI'],
  retries: 0,
  reporter: [['list']],
  timeout: 45_000,
  expect: { timeout: 10_000 },
  use: {
    baseURL: `http://localhost:${PORTA_WEB}`,
    locale: 'pt-BR',
    timezoneId: 'America/Sao_Paulo',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'autenticacao', testMatch: /autenticacao\.spec\.ts/, use: { ...devices['Desktop Chrome'] } },
    {
      name: 'fluxos',
      testIgnore: /(autenticacao|capturas)\.spec\.ts/,
      dependencies: ['autenticacao'],
      use: { ...devices['Desktop Chrome'] },
    },
    { name: 'capturas', testMatch: /capturas\.spec\.ts/, use: { ...devices['Desktop Chrome'] } },
  ],
  webServer: [
    {
      // API real + PostgreSQL real de testes, com segredos aleatórios gerados para esta execução.
      command: 'dotnet run --project ../backend/src/GestaoDemandas.Api --no-launch-profile',
      url: `http://localhost:${PORTA_API}/health`,
      reuseExistingServer: false,
      timeout: 240_000,
      stdout: 'ignore',
      stderr: 'pipe',
      env: {
        ...process.env,
        ASPNETCORE_ENVIRONMENT: 'E2E',
        ASPNETCORE_URLS: `http://localhost:${PORTA_API}`,
        ConnectionStrings__Default: process.env['E2E_CONNECTION_STRING']!,
        Database__MigrarNaInicializacao: 'true',
        Jwt__ChaveAssinatura: process.env['E2E_CHAVE_JWT']!,
        Seed__GestoraNome: 'Gestora E2E',
        Seed__GestoraEmail: 'gestora.e2e@teste.local',
        Seed__GestoraSenha: process.env['E2E_SENHA_GESTORA']!,
        Recorrencia__Habilitado: 'false',
        RateLimit__Autenticacao__PermissoesPorMinuto: '1000',
      } as Record<string, string>,
    },
    {
      command: `npx ng serve --port ${PORTA_WEB}`,
      url: `http://localhost:${PORTA_WEB}`,
      reuseExistingServer: false,
      timeout: 240_000,
      stdout: 'ignore',
      env: { ...process.env, API_URL: `http://localhost:${PORTA_API}` } as Record<string, string>,
    },
  ],
});
