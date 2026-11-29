import { expect, test } from '@playwright/test';
import {
  EMAIL_GESTORA,
  entrarPelaTela,
  SENHA_GESTORA_DEFINITIVA,
  senhaForte,
  tokenDaGestora,
} from './apoio';

/**
 * Fluxos administrativos (Etapa 9a) ponta a ponta:
 * Filiais (expediente com sábado e feriados), Usuários e Criar/Editar/Reatribuir tickets.
 */
test.describe.configure({ mode: 'serial' });

const SENHA_HELENA_INICIAL = senhaForte();
const SENHA_IGOR_INICIAL = senhaForte();

test.beforeAll(async ({ request }) => {
  // Garante que a gestora já esteja com a senha definitiva mesmo rodando este spec isolado.
  await tokenDaGestora(request);
});

test('gestora gerencia filiais com expediente aos sábados, feriados e ativação', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Filiais', exact: true }).click();
  await expect(page).toHaveURL(/\/filiais$/);

  // Cria Filial Leste com expediente incluindo sábado.
  await page.getByTestId('botao-nova-filial').click();
  await page.getByTestId('filial-nome').fill('Filial Leste E2E');
  await page.getByTestId('atalho-com-sabado').click();
  await page.getByTestId('filial-salvar').click();

  await expect(page.getByTestId('filial-item-Filial Leste E2E')).toBeVisible();
  await expect(page.getByTestId('expediente-dia-Saturday').locator('input')).toBeChecked();

  // Renomeia a filial.
  await page.getByTestId('editar-filial-nome').fill('Filial Leste Matriz');
  await page.getByTestId('salvar-filial-nome').click();
  await expect(page.getByTestId('filial-item-Filial Leste Matriz')).toBeVisible();

  // Ajusta horário de sábado para até 13:00 e salva.
  await page.getByTestId('expediente-fim-Saturday').fill('13:00');
  await page.getByTestId('salvar-expediente').click();
  await expect(page.getByText('Expediente salvo.')).toBeVisible();

  // Adiciona e remove data sem expediente (feriado).
  await page.getByTestId('feriado-data').fill('2026-12-25');
  await page.getByTestId('feriado-descricao').fill('Natal');
  await page.getByTestId('adicionar-feriado').click();
  await expect(page.getByTestId('lista-feriados')).toContainText('25/12/2026');
  await expect(page.getByTestId('lista-feriados')).toContainText('Natal');

  await page.getByTestId('remover-feriado-2026-12-25').click();
  await expect(page.getByText('Nenhuma data sem expediente cadastrada.')).toBeVisible();

  // Cria segunda filial, desativa e reativa.
  await page.getByTestId('botao-nova-filial').click();
  await page.getByTestId('filial-nome').fill('Filial Oeste E2E');
  await page.getByTestId('filial-salvar').click();
  await expect(page.getByTestId('filial-item-Filial Oeste E2E')).toBeVisible();

  await page.getByTestId('alternar-filial-ativa').click();
  await expect(page.getByTestId('filial-item-Filial Oeste E2E')).toContainText('Inativa');
  await page.getByTestId('alternar-filial-ativa').click();
  await expect(page.getByTestId('filial-item-Filial Oeste E2E')).toContainText('Ativa');
});

test('gestora gerencia usuários (criar, editar, redefinir senha, desativar/ativar) e funcionário é bloqueado', async ({
  page,
}) => {
  test.setTimeout(90_000);
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Usuários', exact: true }).click();
  await expect(page).toHaveURL(/\/usuarios$/);

  // Cria Helena na Filial Leste Matriz.
  await page.getByTestId('botao-novo-usuario').click();
  await page.getByTestId('usuario-nome').fill('Helena E2E');
  await page.getByTestId('usuario-email').fill('helena.e2e@teste.local');
  await page.getByTestId('usuario-filial').click();
  await page.getByRole('option', { name: 'Filial Leste Matriz' }).click();
  await page.getByTestId('usuario-senha').fill(SENHA_HELENA_INICIAL);
  await page.getByTestId('usuario-salvar').click();

  const linhaHelena = page.getByTestId('linha-usuario-helena.e2e@teste.local');
  await expect(linhaHelena).toContainText('Helena E2E');
  await expect(linhaHelena).toContainText('Filial Leste Matriz');
  await expect(linhaHelena).toContainText('Senha provisória');

  // Cria Igor na Filial Oeste E2E.
  await page.getByTestId('botao-novo-usuario').click();
  await page.getByTestId('usuario-nome').fill('Igor E2E');
  await page.getByTestId('usuario-email').fill('igor.e2e@teste.local');
  await page.getByTestId('usuario-filial').click();
  await page.getByRole('option', { name: 'Filial Oeste E2E' }).click();
  await page.getByTestId('usuario-senha').fill(SENHA_IGOR_INICIAL);
  await page.getByTestId('usuario-salvar').click();

  const linhaIgor = page.getByTestId('linha-usuario-igor.e2e@teste.local');
  await expect(linhaIgor).toContainText('Igor E2E');

  // Edita nome de Helena.
  await page.getByTestId('usuario-editar-helena.e2e@teste.local').click();
  await page.getByTestId('usuario-nome').fill('Helena Martins');
  await page.getByTestId('usuario-salvar').click();
  await expect(linhaHelena).toContainText('Helena Martins');

  // Redefine senha de Helena usando o gerador.
  await page.getByTestId('usuario-redefinir-helena.e2e@teste.local').click();
  await page.getByTestId('redefinir-gerar-senha').click();
  const senhaRedefinida = await page.getByTestId('redefinir-senha-campo').inputValue();
  await page.getByTestId('redefinir-senha-confirmar').click();
  await expect(page.getByText(/Senha provisória redefinida/i)).toBeVisible();

  // Desativa e reativa Igor.
  await page.getByTestId('usuario-alternar-igor.e2e@teste.local').click();
  await expect(linhaIgor).toContainText('Inativo');
  await page.getByTestId('usuario-alternar-igor.e2e@teste.local').click();
  await expect(linhaIgor).toContainText('Ativo');

  // Helena entra com a senha redefinida, troca a senha e é barrada nas telas de admin.
  await page.getByTestId('botao-sair').click();
  await expect(page).toHaveURL(/\/entrar$/);
  await page.getByTestId('email').fill('helena.e2e@teste.local');
  await page.getByTestId('senha').fill(senhaRedefinida);
  await page.getByTestId('botao-entrar').click();
  await expect(page).toHaveURL(/\/trocar-senha$/);

  const novaSenhaHelena = senhaForte();
  await page.getByTestId('senha-atual').fill(senhaRedefinida);
  await page.getByTestId('nova-senha').fill(novaSenhaHelena);
  await page.getByTestId('confirmacao').fill(novaSenhaHelena);
  await page.getByTestId('botao-salvar-senha').click();
  await expect(page.getByTestId('saudacao')).toHaveText('Olá, Helena Martins');

  await page.goto('/filiais');
  await expect(page).toHaveURL('/');
  await page.goto('/usuarios');
  await expect(page).toHaveURL('/');
});

test('gestora cria, edita e reatribui ticket pela interface com auditoria completa', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Tickets', exact: true }).click();
  await expect(page).toHaveURL(/\/tickets$/);

  // Cria novo ticket pela interface atribuído a Helena Martins.
  await page.getByTestId('botao-novo-ticket').click();
  await page.getByTestId('ticket-titulo').fill('Auditar notas da Filial Leste');
  await page.getByTestId('ticket-descricao').fill('Conferir todas as entradas fiscais.');
  await page.getByTestId('ticket-prioridade').click();
  await page.getByRole('option', { name: 'Alta' }).click();
  await page.getByTestId('ticket-periodicidade').click();
  await page.getByRole('option', { name: 'Semanal' }).click();
  await page.getByTestId('ticket-responsavel').click();
  await page.getByRole('option', { name: /Helena Martins/ }).click();
  await page.getByTestId('ticket-salvar').click();

  await expect(page.getByTestId('tabela-tickets')).toContainText('Auditar notas da Filial Leste');
  await page.getByRole('link', { name: 'Auditar notas da Filial Leste' }).click();
  await expect(page.getByTestId('detalhe-filial')).toHaveText('Filial Leste Matriz');
  await expect(page.getByTestId('detalhe-responsavel')).toHaveText('Helena Martins');

  // Edita título e prioridade.
  await page.getByTestId('acao-editar').click();
  await page.getByTestId('ticket-titulo').fill('Auditar notas da Filial Leste (revisado)');
  await page.getByTestId('ticket-prioridade').click();
  await page.getByRole('option', { name: 'Urgente' }).click();
  await page.getByTestId('ticket-salvar').click();

  await expect(page.getByTestId('detalhe-titulo')).toHaveText('Auditar notas da Filial Leste (revisado)');
  await expect(page.getByTestId('detalhe-prioridade')).toHaveText('Urgente');
  await expect(page.getByTestId('historico-auditoria').getByTestId('evento-Editado')).toContainText('Alta → Urgente');

  // Reatribui para Igor E2E (outra filial) e confere atualização automática da filial e auditoria.
  await page.getByTestId('acao-reatribuir').click();
  await page.getByTestId('reatribuir-responsavel').click();
  await page.getByRole('option', { name: /Igor E2E/ }).click();
  await page.getByTestId('reatribuir-confirmar').click();

  await expect(page.getByTestId('detalhe-responsavel')).toHaveText('Igor E2E');
  await expect(page.getByTestId('detalhe-filial')).toHaveText('Filial Oeste E2E');
  const eventoReatribuido = page.getByTestId('historico-auditoria').getByTestId('evento-Reatribuido');
  await expect(eventoReatribuido).toContainText('Helena Martins → Igor E2E');
  await expect(eventoReatribuido).toContainText('Filial Leste Matriz → Filial Oeste E2E');
});
