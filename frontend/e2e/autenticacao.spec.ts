import { APIRequestContext, expect, Page, test } from '@playwright/test';
import { randomBytes } from 'node:crypto';

/**
 * Autenticação de ponta a ponta: navegador real → Angular → API real → PostgreSQL real.
 * Sem mocks: a gestora é criada pela própria API (seed) com senha aleatória desta execução.
 */
test.describe.configure({ mode: 'serial' });

const EMAIL_GESTORA = 'gestora.e2e@teste.local';
const SENHA_INICIAL = process.env['E2E_SENHA_GESTORA']!;
const NOVA_SENHA_GESTORA = process.env['E2E_SENHA_GESTORA_DEFINITIVA']!;

function senhaForte(): string {
  return 'Aa1-' + randomBytes(12).toString('base64url');
}

async function entrar(page: Page, email: string, senha: string): Promise<void> {
  await page.goto('/entrar');
  await page.getByTestId('email').fill(email);
  await page.getByTestId('senha').fill(senha);
  await page.getByTestId('botao-entrar').click();
}

async function tokenDaGestora(request: APIRequestContext): Promise<string> {
  const resposta = await request.post('/api/auth/entrar', { data: { email: EMAIL_GESTORA, senha: NOVA_SENHA_GESTORA } });
  expect(resposta.ok()).toBeTruthy();
  return (await resposta.json()).tokenAcesso;
}

test('rota protegida sem sessão leva ao login guardando o destino', async ({ page }) => {
  await page.goto('/');

  await expect(page).toHaveURL(/\/entrar\?retorno=%2F$/);
  await expect(page.getByTestId('botao-entrar')).toBeVisible();
});

test('senha errada mostra mensagem genérica e não entra', async ({ page }) => {
  await entrar(page, EMAIL_GESTORA, 'Senha-Errada-123');

  await expect(page.getByTestId('erro-login')).toHaveText('E-mail ou senha inválidos, ou conta temporariamente bloqueada.');
  await expect(page).toHaveURL(/\/entrar/);
});

test('formulário de login valida os campos antes de enviar', async ({ page }) => {
  await page.goto('/entrar');
  await page.getByTestId('email').fill('nao-e-email');
  await page.getByTestId('botao-entrar').click();

  await expect(page.getByText('E-mail inválido.')).toBeVisible();
  await expect(page.getByText('Informe a senha.')).toBeVisible();
});

test('primeiro acesso obriga a trocar a senha e depois libera o sistema', async ({ page }) => {
  await entrar(page, EMAIL_GESTORA, SENHA_INICIAL);
  await expect(page).toHaveURL(/\/trocar-senha$/);

  // Com senha provisória, qualquer outra rota volta para a troca de senha.
  await page.goto('/');
  await expect(page).toHaveURL(/\/trocar-senha$/);

  // A checklist acompanha a digitação; a API rejeita senha atual errada.
  await page.getByTestId('senha-atual').fill('Senha-Errada-123');
  await page.getByTestId('nova-senha').fill(NOVA_SENHA_GESTORA);
  await page.getByTestId('confirmacao').fill(NOVA_SENHA_GESTORA);
  await page.getByTestId('botao-salvar-senha').click();
  await expect(page.getByTestId('erro-troca')).toHaveText('Senha atual incorreta.');

  await page.getByTestId('senha-atual').fill(SENHA_INICIAL);
  await page.getByTestId('botao-salvar-senha').click();

  await expect(page).toHaveURL('/');
  await expect(page.getByTestId('saudacao')).toHaveText('Olá, Gestora E2E');
  await expect(page.getByTestId('papel')).toHaveText('Gestora');
});

test('nenhum token fica acessível ao JavaScript da página', async ({ page }) => {
  await entrar(page, EMAIL_GESTORA, NOVA_SENHA_GESTORA);
  await expect(page.getByTestId('saudacao')).toBeVisible();

  const armazenado = await page.evaluate(() => ({
    local: JSON.stringify(window.localStorage),
    sessao: JSON.stringify(window.sessionStorage),
    cookies: document.cookie,
  }));
  expect(armazenado.local).toBe('{}');
  expect(armazenado.sessao).toBe('{}');
  expect(armazenado.cookies).not.toContain('gd_refresh'); // cookie HttpOnly: invisível ao JS

  const cookies = await page.context().cookies();
  const refresh = cookies.find((c) => c.name === 'gd_refresh');
  expect(refresh?.httpOnly).toBe(true);
  expect(refresh?.sameSite).toBe('Strict');
  expect(refresh?.path).toBe('/api/auth');
});

test('recarregar a página mantém a sessão pelo cookie de refresh', async ({ page }) => {
  await entrar(page, EMAIL_GESTORA, NOVA_SENHA_GESTORA);
  await expect(page.getByTestId('saudacao')).toBeVisible();

  await page.reload();

  await expect(page).toHaveURL('/');
  await expect(page.getByTestId('saudacao')).toHaveText('Olá, Gestora E2E');
});

test('após o login volta para a página que o usuário tentou abrir', async ({ page }) => {
  await page.goto('/?origem=teste');
  await expect(page).toHaveURL(/retorno=/);

  await page.getByTestId('email').fill(EMAIL_GESTORA);
  await page.getByTestId('senha').fill(NOVA_SENHA_GESTORA);
  await page.getByTestId('botao-entrar').click();

  await expect(page).toHaveURL('/?origem=teste');
});

test('o retorno nunca leva para outro site (redirecionamento aberto)', async ({ page }) => {
  await page.goto('/entrar?retorno=//site-malicioso.example');
  await page.getByTestId('email').fill(EMAIL_GESTORA);
  await page.getByTestId('senha').fill(NOVA_SENHA_GESTORA);
  await page.getByTestId('botao-entrar').click();

  await expect(page).toHaveURL('/');
});

test('sair encerra a sessão e recarregar não a recupera', async ({ page }) => {
  await entrar(page, EMAIL_GESTORA, NOVA_SENHA_GESTORA);
  await expect(page.getByTestId('saudacao')).toBeVisible();

  await page.getByTestId('botao-sair').click();
  await expect(page).toHaveURL(/\/entrar$/);

  await page.reload();
  await expect(page).toHaveURL(/\/entrar/);
  await page.goto('/');
  await expect(page).toHaveURL(/\/entrar\?retorno=/);
});

test('funcionário criado pela gestora faz o primeiro acesso e vê o perfil Funcionário', async ({ page, request }) => {
  const token = await tokenDaGestora(request);
  const autorizacao = { Authorization: `Bearer ${token}` };

  const filial = await request.post('/api/filiais', {
    headers: autorizacao,
    data: { nome: 'Filial E2E', expedientes: [{ dia: 'Monday', inicio: '08:00', fim: '18:00' }] },
  });
  expect(filial.status()).toBe(201);

  const senhaInicial = senhaForte();
  const funcionario = await request.post('/api/usuarios', {
    headers: autorizacao,
    data: {
      nome: 'Ana E2E',
      email: 'ana.e2e@teste.local',
      papel: 'Funcionario',
      filialId: (await filial.json()).id,
      senhaInicial,
    },
  });
  expect(funcionario.status()).toBe(201);

  await entrar(page, 'ana.e2e@teste.local', senhaInicial);
  await expect(page).toHaveURL(/\/trocar-senha$/);
  const nova = senhaForte();
  await page.getByTestId('senha-atual').fill(senhaInicial);
  await page.getByTestId('nova-senha').fill(nova);
  await page.getByTestId('confirmacao').fill(nova);
  await page.getByTestId('botao-salvar-senha').click();

  await expect(page.getByTestId('saudacao')).toHaveText('Olá, Ana E2E');
  await expect(page.getByTestId('papel')).toHaveText('Funcionário');

  // Troca voluntária: acessa /trocar-senha pela barra superior e pode voltar sem sair.
  await page.getByTestId('botao-trocar-senha').click();
  await expect(page).toHaveURL(/\/trocar-senha$/);
  await expect(page.getByTestId('botao-voltar-senha')).toBeVisible();
  await page.getByTestId('botao-voltar-senha').click();
  await expect(page).toHaveURL('/');
});
