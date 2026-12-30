import { expect, test } from '@playwright/test';
import {
  criarFuncionarioAtivo,
  EMAIL_GESTORA,
  entrarPelaTela,
  SENHA_GESTORA_DEFINITIVA,
  tokenDaGestora,
} from './apoio';

/**
 * Kanban (arrastar e soltar com KuiKanbanBoard @kauhan/ui) e Calendário (KuiCalendarView + painel sem prazo).
 */
test.describe.configure({ mode: 'serial' });

let func = { id: '', email: '', senha: '' };
let ticketComPrazo: { id: string; codigo: string; titulo: string };
let ticketSemPrazo: { id: string; codigo: string; titulo: string };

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

  const card = () => page.getByTestId(`kui-kanban-card-${ticketComPrazo.codigo}`);
  await expect(page.getByTestId('kui-kanban-col-Aberto').getByTestId(`kui-kanban-card-${ticketComPrazo.codigo}`)).toBeVisible();

  // Aberto -> Em andamento (Iniciar)
  await card().dragTo(page.getByTestId('kui-kanban-col-EmAndamento'));
  await expect(
    page.getByTestId('kui-kanban-col-EmAndamento').getByTestId(`kui-kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();

  // Em andamento -> Em impedimento (pede motivo obrigatório)
  await card().dragTo(page.getByTestId('kui-kanban-col-EmImpedimento'));
  await page.getByTestId('dialogo-motivo-campo').fill('Sistema de estoque fora do ar');
  await page.getByTestId('dialogo-motivo-confirmar').click();
  await expect(
    page.getByTestId('kui-kanban-col-EmImpedimento').getByTestId(`kui-kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();

  // Em impedimento -> Em andamento (Retomar)
  await card().dragTo(page.getByTestId('kui-kanban-col-EmAndamento'));
  await expect(
    page.getByTestId('kui-kanban-col-EmAndamento').getByTestId(`kui-kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();

  // Em andamento -> Concluído (Finalizar exige relato do que foi feito)
  await card().dragTo(page.getByTestId('kui-kanban-col-Concluido'));
  await page.getByTestId('dialogo-motivo-campo').fill('Inventário conferido e planilhas atualizadas.');
  await page.getByTestId('dialogo-motivo-confirmar').click();
  await expect(
    page.getByTestId('kui-kanban-col-Concluido').getByTestId(`kui-kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();
});

test('gestora filtra o kanban por filial e reabre ticket concluído arrastando para Em andamento', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Kanban', exact: true }).click();

  await page.getByTestId('kanban-filtro-filial').selectOption({ label: 'Filial Visões E2E' });

  const card = page.getByTestId('kui-kanban-col-Concluido').getByTestId(`kui-kanban-card-${ticketComPrazo.codigo}`);
  await expect(card).toBeVisible();

  // Gestora arrasta Concluído -> Em andamento (Reabrir com motivo)
  await card.dragTo(page.getByTestId('kui-kanban-col-EmAndamento'));
  await page.getByTestId('dialogo-motivo-campo').fill('Revisar divergência encontrada');
  await page.getByTestId('dialogo-motivo-confirmar').click();

  await expect(
    page.getByTestId('kui-kanban-col-EmAndamento').getByTestId(`kui-kanban-card-${ticketComPrazo.codigo}`),
  ).toBeVisible();
});

test('calendário exibe tickets com prazo na grade mensal/semanal e tickets sem prazo no painel lateral', async ({ page }) => {
  await entrarPelaTela(page, func.email, func.senha);
  await page.getByRole('link', { name: 'Calendário', exact: true }).click();
  await expect(page).toHaveURL(/\/calendario$/);

  await expect(page.getByTestId(`kui-cal-event-${ticketComPrazo.codigo}`)).toBeVisible();
  await expect(page.getByTestId('painel-sem-prazo').getByTestId(`sem-prazo-${ticketSemPrazo.codigo}`)).toBeVisible();
  await expect(page.getByTestId('calendario-legenda')).toContainText('Filial Visões E2E');

  // Alterna para visão semanal e verifica destaque real da filial da funcionária (Seg–Sáb úteis, Dom sem expediente).
  await page.getByTestId('calendario-modos').getByRole('button', { name: 'Semana' }).click();
  const celulasSemana = page.locator('[data-testid^="kui-cal-day-"]');
  await expect(celulasSemana).toHaveCount(7);
  await expect(celulasSemana.nth(0)).toHaveAttribute('data-business-day', 'true');
  await expect(celulasSemana.nth(4)).toHaveAttribute('data-business-day', 'true');
  await expect(celulasSemana.nth(5)).toHaveAttribute('data-business-day', 'true');
  await expect(celulasSemana.nth(6)).toHaveAttribute('data-business-day', 'false');
  await expect(page.getByTestId(`kui-cal-event-${ticketComPrazo.codigo}`)).toBeVisible();

  await page.getByTestId(`kui-cal-event-${ticketComPrazo.codigo}`).click();
  await expect(page).toHaveURL(new RegExp(`/tickets/${ticketComPrazo.id}$`));
});
