import { APIRequestContext, expect, Locator, Page } from '@playwright/test';
import { randomBytes } from 'node:crypto';
import pg from 'pg';

export const EMAIL_GESTORA = 'gestora.e2e@teste.local';
export const SENHA_GESTORA_INICIAL = process.env['E2E_SENHA_GESTORA']!;
export const SENHA_GESTORA_DEFINITIVA = process.env['E2E_SENHA_GESTORA_DEFINITIVA']!;

export function senhaForte(): string {
  return 'Aa1-' + randomBytes(12).toString('base64url');
}

/** Seleciona uma <option> nativa de um <select kui-select> cujo texto casa com o padrão informado. */
export async function selecionarOpcaoPorPadrao(select: Locator, padrao: RegExp): Promise<void> {
  const valor = await select.evaluate(
    (el, fonte) => {
      const rx = new RegExp(fonte);
      const opt = Array.from((el as HTMLSelectElement).options).find((o) => rx.test(o.textContent ?? ''));
      return opt?.value ?? null;
    },
    padrao.source,
  );
  expect(valor, `Nenhuma opção encontrada para ${padrao}`).not.toBeNull();
  await select.selectOption(valor!);
}

export async function entrarPelaTela(page: Page, email: string, senha: string): Promise<void> {
  await page.goto('/entrar');
  await page.getByTestId('email').fill(email);
  await page.getByTestId('senha').fill(senha);
  await page.getByTestId('botao-entrar').click();
  await expect(page.getByTestId('usuario-logado')).toBeVisible({ timeout: 15_000 });
}

/**
 * Obtém um token válido da gestora (troca a senha provisória na primeira chamada caso o spec
 * rode isolado antes de autenticacao.spec.ts).
 */
export async function tokenDaGestora(request: APIRequestContext): Promise<string> {
  const tentativa = await request.post('/api/auth/entrar', {
    data: { email: EMAIL_GESTORA, senha: SENHA_GESTORA_DEFINITIVA },
  });
  if (tentativa.ok()) {
    return (await tentativa.json()).tokenAcesso;
  }

  const inicial = await request.post('/api/auth/entrar', {
    data: { email: EMAIL_GESTORA, senha: SENHA_GESTORA_INICIAL },
  });
  expect(inicial.ok()).toBeTruthy();
  const { tokenAcesso } = await inicial.json();

  const troca = await request.post('/api/auth/trocar-senha', {
    headers: { Authorization: `Bearer ${tokenAcesso}` },
    data: { senhaAtual: SENHA_GESTORA_INICIAL, novaSenha: SENHA_GESTORA_DEFINITIVA },
  });
  expect(troca.ok()).toBeTruthy();

  const final = await request.post('/api/auth/entrar', {
    data: { email: EMAIL_GESTORA, senha: SENHA_GESTORA_DEFINITIVA },
  });
  expect(final.ok()).toBeTruthy();
  return (await final.json()).tokenAcesso;
}

/** Cria um funcionário via API e conclui a troca da senha provisória para uso imediato nos testes. */
export async function criarFuncionarioAtivo(
  request: APIRequestContext,
  tokenGestora: string,
  dados: { nome: string; email: string; filialId: string },
): Promise<{ id: string; email: string; senha: string }> {
  const senhaInicial = senhaForte();
  const senhaDefinitiva = senhaForte();

  const criado = await request.post('/api/usuarios', {
    headers: { Authorization: `Bearer ${tokenGestora}` },
    data: {
      nome: dados.nome,
      email: dados.email,
      papel: 'Funcionario',
      filialId: dados.filialId,
      senhaInicial,
    },
  });
  expect(criado.status()).toBe(201);
  const { id } = await criado.json();

  const login = await request.post('/api/auth/entrar', { data: { email: dados.email, senha: senhaInicial } });
  expect(login.ok()).toBeTruthy();
  const { tokenAcesso } = await login.json();

  const troca = await request.post('/api/auth/trocar-senha', {
    headers: { Authorization: `Bearer ${tokenAcesso}` },
    data: { senhaAtual: senhaInicial, novaSenha: senhaDefinitiva },
  });
  expect(troca.ok()).toBeTruthy();

  return { id, email: dados.email, senha: senhaDefinitiva };
}

function paraConfigPg(connectionString: string): pg.ClientConfig {
  const partes = Object.fromEntries(
    connectionString
      .split(';')
      .filter(Boolean)
      .map((p) => {
        const i = p.indexOf('=');
        return [p.slice(0, i).trim().toLowerCase(), p.slice(i + 1).trim()];
      }),
  );
  return {
    host: partes['host'],
    port: Number(partes['port'] ?? 5432),
    user: partes['username'] ?? partes['user id'],
    password: partes['password'],
    database: partes['database'],
  };
}

/** Move o prazo de um ticket para 2 horas no passado no PostgreSQL real (a API não permite criar já atrasado). */
export async function vencerPrazoNoBanco(ticketId: string): Promise<void> {
  const cliente = new pg.Client(paraConfigPg(process.env['E2E_CONNECTION_STRING']!));
  await cliente.connect();
  try {
    await cliente.query(`UPDATE tickets SET prazo = now() - interval '2 hours' WHERE id = $1`, [ticketId]);
  } finally {
    await cliente.end();
  }
}
