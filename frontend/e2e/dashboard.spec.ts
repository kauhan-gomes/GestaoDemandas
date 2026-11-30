import { expect, test } from '@playwright/test';
import {
  criarFuncionarioAtivo,
  EMAIL_GESTORA,
  entrarPelaTela,
  SENHA_GESTORA_DEFINITIVA,
  tokenDaGestora,
  vencerPrazoNoBanco,
} from './apoio';

/** Dashboard (Etapa 11): KPIs reais, tempo corrido x útil líquido, motivos de impedimento e isolamento por papel. */
test.describe.configure({ mode: 'serial' });

let funcA = { id: '', email: '', senha: '' };

test.beforeAll(async ({ request }) => {
  const token = await tokenDaGestora(request);
  const auth = { Authorization: `Bearer ${token}` };

  const f = await request.post('/api/filiais', {
    headers: auth,
    data: {
      nome: 'Filial Dash E2E',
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

  funcA = await criarFuncionarioAtivo(request, token, {
    nome: 'Marcos Dash',
    email: 'marcos.dash@teste.local',
    filialId,
  });

  // Token do Marcos para executar o ticket.
  const loginMarcos = await request.post('/api/auth/entrar', {
    data: { email: funcA.email, senha: funcA.senha },
  });
  const authMarcos = { Authorization: `Bearer ${(await loginMarcos.json()).tokenAcesso}` };

  // Ticket 1: concluído no prazo com impedimento.
  const t1 = await (
    await request.post('/api/tickets', {
      headers: auth,
      data: {
        titulo: 'Ticket Dash Concluído',
        prioridade: 'Alta',
        periodicidade: 'Avulso',
        prazo: new Date(Date.now() + 4 * 3_600_000).toISOString(),
        responsavelId: funcA.id,
      },
    })
  ).json();

  await request.post(`/api/tickets/${t1.id}/iniciar`, { headers: authMarcos });
  await request.post(`/api/tickets/${t1.id}/impedimento`, {
    headers: authMarcos,
    data: { motivo: 'Falta energia na filial' },
  });
  await request.post(`/api/tickets/${t1.id}/retomar`, { headers: authMarcos });
  await request.post(`/api/tickets/${t1.id}/finalizar`, {
    headers: authMarcos,
    data: { resolucao: 'Concluído no prazo após retorno da energia.' },
  });

  // Ticket 2: em impedimento e atrasado.
  const t2 = await (
    await request.post('/api/tickets', {
      headers: auth,
      data: {
        titulo: 'Ticket Dash Atrasado',
        prioridade: 'Urgente',
        periodicidade: 'Avulso',
        prazo: new Date(Date.now() + 2 * 3_600_000).toISOString(),
        responsavelId: funcA.id,
      },
    })
  ).json();
  await request.post(`/api/tickets/${t2.id}/impedimento`, {
    headers: authMarcos,
    data: { motivo: 'Falta energia na filial' },
  });
  await vencerPrazoNoBanco(t2.id);
});

test('gestora visualiza KPIs, ambos tempos de execução, motivos de impedimento e filtro por filial', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Dashboard', exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard$/);

  // Filtra pela Filial Dash E2E para conferir números exatos.
  await page.getByTestId('dash-filtro-filial').click();
  await page.getByRole('option', { name: 'Filial Dash E2E' }).click();

  await expect(page.getByTestId('kpi-total')).toContainText('2');
  await expect(page.getByTestId('kpi-atrasados')).toContainText('1');
  await expect(page.getByTestId('kpi-impedimento')).toContainText('1');
  await expect(page.getByTestId('kpi-no-prazo')).toContainText('100%');
  await expect(page.getByTestId('kpi-tempo-corrido')).toContainText('min');
  await expect(page.getByTestId('kpi-tempo-util')).toContainText('min');
  await expect(page.getByTestId('card-top-motivos')).toContainText('Falta energia na filial');
  await expect(page.getByTestId('card-top-motivos')).toContainText('2×');
  await expect(page.getByTestId('card-por-filial')).toContainText('Filial Dash E2E');
  await expect(page.getByTestId('card-por-responsavel')).toContainText('Marcos Dash');
});

test('funcionário vê apenas os próprios indicadores no dashboard, sem quebras por filial/equipe', async ({ page }) => {
  await entrarPelaTela(page, funcA.email, funcA.senha);
  await page.getByRole('link', { name: 'Dashboard', exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard$/);

  await expect(page.getByTestId('kpi-total')).toContainText('2');
  await expect(page.getByTestId('kpi-no-prazo')).toContainText('100%');
  await expect(page.getByTestId('dash-filtro-filial')).toHaveCount(0);
  await expect(page.getByTestId('card-por-filial')).toHaveCount(0);
  await expect(page.getByTestId('card-por-responsavel')).toHaveCount(0);
});
