import { expect, Locator, Page, test } from '@playwright/test';
import {
  criarFuncionarioAtivo,
  EMAIL_GESTORA,
  entrarPelaTela,
  SENHA_GESTORA_DEFINITIVA,
  tokenDaGestora,
} from './apoio';

/**
 * Kanban (arrastar e soltar com CDK DragDrop) e Calendário (mensal/semanal + painel sem prazo).
 */
test.describe.configure({ mode: 'serial' });

let func = { id: '', email: '', senha: '' };
let ticketComPrazo: { id: string; codigo: string; titulo: string };
let ticketSemPrazo: { id: string; codigo: string; titulo: string };

async function arrastarPara(page: Page, origem: Locator, destino: Locator): Promise<void> {
  await origem.scrollIntoViewIfNeeded();
  await destino.scrollIntoViewIfNeeded();
  const boxOrigem = (await origem.boundingBox())!;
  const boxDestino = (await destino.boundingBox())!;

  await page.mouse.move(boxOrigem.x + boxOrigem.width / 2, boxOrigem.y + 18);
  await page.mouse.down();
  await page.mouse.move(boxDestino.x + boxDestino.width / 2, boxDestino.y + 60, { steps: 14 });
  await page.mouse.up();
}

test.beforeAll(async ({ request }) => {
  const token = await tokenDaGestora(request);
  const auth = { Authorization: `Bearer ${token}` };

  const f = await request.post('/api/filiais', {
    headers: auth,
    data: {
      nome: 'Filial Visões E2E',
      expedientes: [
        { dia: 'Monday', inicio: '08:00', fim: '18:00' },
        { dia: 'Tuesday', inicio: '08:00', fim: '18:00' },
        { dia: 'Wednesday', inicio: '08:00', fim: '18:00' },
        { dia: 'Thursday', inicio: '08:00', fim: '18:00' },
        { dia: 'Friday', inicio: '08:00', fim: '18:00' },
        { dia: 'Saturday', inicio: '08:00', fim: '12:00' },
      ],
    },
  });
  expect(f.status()).toBe(201);
  const filialId = (await f.json()).id;

  func = await criarFuncionarioAtivo(request, token, {
    nome: 'Renata Visões',
    email: 'renata.visoes@teste.local',
    filialId,
  });

  const hojeFim = new Date();
  hojeFim.setHours(23, 45, 0, 0);
  const prazo = hojeFim.getTime() > Date.now() + 60_000 ? hojeFim : new Date(Date.now() + 30 * 60_000);

  const r1 = await request.post('/api/tickets', {
    headers: auth,
    data: {
      titulo: 'Conferir inventário mensal',
      descricao: 'Usado nos testes de Kanban e Calendário.',
      prioridade: 'Alta',
      periodicidade: 'Mensal',
      prazo: prazo.toISOString(),
      responsavelId: func.id,
    },
  });
  expect(r1.status()).toBe(201);
  ticketComPrazo = await r1.json();

  const r2 = await request.post('/api/tickets', {
    headers: auth,
    data: {
      titulo: 'Atualizar manual interno',
      descricao: 'Sem prazo definido.',
      prioridade: 'Media',
      periodicidade: 'Avulso',
      prazo: null,
      responsavelId: func.id,
    },
  });
  expect(r2.status()).toBe(201);
  ticketSemPrazo = await r2.json();
});

test('kanban permite arrastar cartões entre colunas válidas e pede motivo ao soltar em impedimento', async ({ page }) => {
  test.setTimeout(90_000);
  await entrarPelaTela(page, func.email, func.senha);
  await page.getByRole('link', { name: 'Kanban', exact: true }).click();
  await expect(page).toHaveURL(/\/kanban$/);

  const card = () => page.getByTestId(`kanban-card-${ticketComPrazo.codigo}`);
  await expect(page.getByTestId('kanban-coluna-Aberto').getByTestId(`kanban-card-${ticketComPrazo.codigo}`)).toBeVisible();

  // Aberto -> Em andamento (Iniciar)
  await arrastarPara(page, card(), page.getByTestId('kanban-drop-EmAndamento'));
  await expect(
    page.getByTestId('kanban-coluna-EmAndamento').getByTestId(`kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();

  // Em andamento -> Em impedimento (pede motivo obrigatório)
  await arrastarPara(page, card(), page.getByTestId('kanban-drop-EmImpedimento'));
  await page.getByTestId('dialogo-motivo-campo').fill('Sistema de estoque fora do ar');
  await page.getByTestId('dialogo-motivo-confirmar').click();
  await expect(
    page.getByTestId('kanban-coluna-EmImpedimento').getByTestId(`kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();

  // Em impedimento -> Em andamento (Retomar)
  await arrastarPara(page, card(), page.getByTestId('kanban-drop-EmAndamento'));
  await expect(
    page.getByTestId('kanban-coluna-EmAndamento').getByTestId(`kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();

  // Em andamento -> Concluído (Finalizar exige relato do que foi feito)
  await arrastarPara(page, card(), page.getByTestId('kanban-drop-Concluido'));
  await page.getByTestId('dialogo-motivo-campo').fill('Inventário conferido e planilhas atualizadas.');
  await page.getByTestId('dialogo-motivo-confirmar').click();
  await expect(
    page.getByTestId('kanban-coluna-Concluido').getByTestId(`kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();
});

test('gestora filtra o kanban por filial e reabre ticket concluído arrastando para Em andamento', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Kanban', exact: true }).click();

  await page.getByTestId('kanban-filtro-filial').click();
  await page.getByRole('option', { name: 'Filial Visões E2E' }).click();

  const card = page.getByTestId('kanban-coluna-Concluido').getByTestId(`kanban-card-${ticketComPrazo.codigo}`);
  await expect(card).toBeVisible();

  // Gestora arrasta Concluído -> Em andamento (Reabrir com motivo)
  await arrastarPara(page, card, page.getByTestId('kanban-drop-EmAndamento'));
  await page.getByTestId('dialogo-motivo-campo').fill('Revisar divergência encontrada');
  await page.getByTestId('dialogo-motivo-confirmar').click();

  await expect(
    page.getByTestId('kanban-coluna-EmAndamento').getByTestId(`kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();
});

test('calendário exibe tickets com prazo na grade mensal/semanal e tickets sem prazo no painel lateral', async ({ page }) => {
  await entrarPelaTela(page, func.email, func.senha);
  await page.getByRole('link', { name: 'Calendário', exact: true }).click();
  await expect(page).toHaveURL(/\/calendario$/);

  await expect(page.getByTestId(`calendario-evento-${ticketComPrazo.codigo}`)).toBeVisible();
  await expect(page.getByTestId('painel-sem-prazo').getByTestId(`sem-prazo-${ticketSemPrazo.codigo}`)).toBeVisible();
  await expect(page.getByTestId('calendario-legenda')).toContainText('Filial Visões E2E');

  // Alterna para visão semanal e verifica destaque real da filial da funcionária (Seg–Sáb úteis, Dom sem expediente).
  await page.getByTestId('calendario-modo-semana').click();
  const celulasSemana = page.locator('[data-testid^="calendario-dia-"]');
  await expect(celulasSemana).toHaveCount(7);
  await expect(celulasSemana.nth(0)).toHaveAttribute('data-dia-util', 'true');
  await expect(celulasSemana.nth(4)).toHaveAttribute('data-dia-util', 'true');
  await expect(celulasSemana.nth(5)).toHaveAttribute('data-dia-util', 'true');
  await expect(celulasSemana.nth(6)).toHaveAttribute('data-dia-util', 'false');
  await expect(page.getByTestId(`calendario-evento-${ticketComPrazo.codigo}`)).toBeVisible();

  await page.getByTestId(`calendario-evento-${ticketComPrazo.codigo}`).click();
  await expect(page).toHaveURL(new RegExp(`/tickets/${ticketComPrazo.id}$`));
});
