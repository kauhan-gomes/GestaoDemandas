import { expect, test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import {
  criarFuncionarioAtivo,
  EMAIL_GESTORA,
  entrarPelaTela,
  SENHA_GESTORA_DEFINITIVA,
  tokenDaGestora,
  vencerPrazoNoBanco,
} from './apoio';

/**
 * Capturas de tela para documentação. Só roda quando CAPTURAS_DIR está definida
 * (ex.: $env:CAPTURAS_DIR='C:\caminho'; npx playwright test capturas). Usa o mesmo ambiente real do E2E.
 */
const destino = process.env['CAPTURAS_DIR'];

test.skip(!destino, 'Defina CAPTURAS_DIR para gerar as capturas.');

test('capturas das telas de acesso e tickets', async ({ page, request }) => {
  test.setTimeout(120_000);
  mkdirSync(destino!, { recursive: true });
  await page.setViewportSize({ width: 1280, height: 800 });

  const token = await tokenDaGestora(request);
  const auth = { Authorization: `Bearer ${token}` };

  const filialResp = await request.post('/api/filiais', {
    headers: auth,
    data: {
      nome: 'Filial Centro',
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
  expect(filialResp.status()).toBe(201);
  const filialId = (await filialResp.json()).id;

  const func = await criarFuncionarioAtivo(request, token, {
    nome: 'Marina Silva',
    email: 'marina.captura@teste.local',
    filialId,
  });

  const futuro = (h: number) => new Date(Date.now() + h * 3_600_000).toISOString();
  const t1 = await (
    await request.post('/api/tickets', {
      headers: auth,
      data: {
        titulo: 'Conferir fechamento do caixa',
        descricao: 'Validar dinheiro, cartões e Pix com o relatório do sistema.',
        prioridade: 'Alta',
        periodicidade: 'Diario',
        prazo: futuro(2),
        responsavelId: func.id,
      },
    })
  ).json();
  await vencerPrazoNoBanco(t1.id);

  const t2 = await (
    await request.post('/api/tickets', {
      headers: auth,
      data: {
        titulo: 'Enviar notas fiscais para a contabilidade',
        descricao: 'Conferir XMLs emitidos na semana e enviar pelo portal.',
        prioridade: 'Urgente',
        periodicidade: 'Semanal',
        prazo: futuro(5),
        responsavelId: func.id,
      },
    })
  ).json();

  await request.post('/api/tickets', {
    headers: auth,
    data: {
      titulo: 'Organizar documentos do mês',
      descricao: 'Separar comprovantes por categoria.',
      prioridade: 'Media',
      periodicidade: 'Mensal',
      prazo: null,
      responsavelId: func.id,
    },
  });

  await request.post('/api/modelos-recorrentes', {
    headers: auth,
    data: {
      titulo: 'Conferência diária de estoque',
      descricao: 'Validar saldo inicial com o sistema antes da abertura.',
      prioridade: 'Alta',
      frequencia: 'Diaria',
      somenteDiasUteis: true,
      tipoPrazo: 'FimDoExpediente',
      prazoEmDiasUteis: false,
      dataInicio: new Date().toISOString().slice(0, 10),
      responsavelId: func.id,
    },
  });

  // Entra como funcionária para gerar histórico rico no t2 e capturar Início, Minha fila e Detalhe.
  await entrarPelaTela(page, func.email, func.senha);
  await page.screenshot({ path: join(destino!, 'inicio.png'), fullPage: true });
  await page.getByRole('link', { name: 'Minha fila', exact: true }).click();
  await page.getByTestId(`fila-card-${t2.codigo}`).getByTestId('acao-iniciar').click();
  await page.getByTestId(`fila-card-${t2.codigo}`).getByTestId('acao-impedimento').click();
  await page.getByTestId('dialogo-motivo-campo').fill('Portal da contabilidade em manutenção');
  await page.getByTestId('dialogo-motivo-confirmar').click();
  await expect(page.getByTestId(`fila-card-${t2.codigo}`)).toContainText('Em impedimento');
  await page.screenshot({ path: join(destino!, 'minha-fila.png'), fullPage: true });

  await page.goto(`/tickets/${t2.id}`);
  await expect(page.getByTestId('historico-auditoria').getByTestId('evento-ImpedimentoSinalizado')).toBeVisible();
  await page.getByTestId('comentario-campo').fill('Separei todos os XMLs da semana e validei os valores com o ERP.');
  await page.getByTestId('comentario-enviar').click();
  await expect(page.getByTestId('lista-comentarios')).toContainText('Separei todos os XMLs');

  await request.post(`/api/tickets/${t2.id}/comentarios`, {
    headers: auth,
    data: { texto: 'Perfeito Marina! Assim que o portal voltar, pode finalizar o envio.' },
  });

  await page.getByTestId('acao-retomar').click();
  await page.getByTestId('acao-finalizar').click();
  await page
    .getByTestId('dialogo-motivo-campo')
    .fill('Portal restabelecido. Todos os 42 XMLs enviados com sucesso e protocolo #88412 salvo na pasta fiscal.');
  await page.getByTestId('dialogo-motivo-confirmar').click();
  await expect(page.getByTestId('card-resolucao')).toBeVisible();
  await page.screenshot({ path: join(destino!, 'ticket-detalhe.png'), fullPage: true });

  // Entra como gestora para capturar a Lista de tickets, Filiais e Usuários.
  await page.getByTestId('botao-sair').click();
  await expect(page).toHaveURL(/\/entrar$/);
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Tickets', exact: true }).click();
  await expect(page.getByTestId('tabela-tickets')).toContainText('Conferir fechamento do caixa');
  await page.screenshot({ path: join(destino!, 'tickets-lista.png'), fullPage: true });

  await page.getByRole('link', { name: 'Filiais', exact: true }).click();
  await expect(page.getByTestId('detalhe-filial')).toBeVisible();
  await page.screenshot({ path: join(destino!, 'filiais.png'), fullPage: true });

  await page.getByRole('link', { name: 'Usuários', exact: true }).click();
  await expect(page.getByTestId('tabela-usuarios')).toBeVisible();
  await page.screenshot({ path: join(destino!, 'usuarios.png'), fullPage: true });

  await page.getByRole('link', { name: 'Modelos', exact: true }).click();
  await expect(page.getByTestId('lista-modelos')).toBeVisible();
  await page.screenshot({ path: join(destino!, 'modelos.png'), fullPage: true });

  await page.getByRole('link', { name: 'Kanban', exact: true }).click();
  await expect(page.getByTestId(`kui-kanban-card-${t2.codigo}`)).toBeVisible();
  await page.screenshot({ path: join(destino!, 'kanban.png'), fullPage: true });

  await page.getByRole('link', { name: 'Calendário', exact: true }).click();
  await expect(page.getByTestId(`kui-cal-event-${t1.codigo}`)).toBeVisible();
  await page.screenshot({ path: join(destino!, 'calendario.png'), fullPage: true });

  await page.getByRole('link', { name: 'Dashboard', exact: true }).click();
  await expect(page.getByTestId('kpi-total')).toBeVisible();
  await page.screenshot({ path: join(destino!, 'dashboard.png'), fullPage: true });

  // Alterna para o modo escuro e captura Dashboard + Detalhe do ticket.
  await page.getByTestId('botao-tema').click();
  await expect(page.locator('html')).toHaveAttribute('data-tema', 'escuro');
  await page.screenshot({ path: join(destino!, 'dashboard-dark.png'), fullPage: true });

  await page.goto(`/tickets/${t2.id}`);
  await expect(page.getByTestId('card-resolucao')).toBeVisible();
  await page.screenshot({ path: join(destino!, 'ticket-detalhe-dark.png'), fullPage: true });

  await page.getByRole('link', { name: 'Calendário', exact: true }).click();
  await expect(page.getByTestId(`kui-cal-event-${t1.codigo}`)).toBeVisible();
  await page.screenshot({ path: join(destino!, 'calendario-dark.png'), fullPage: true });

  await page.getByRole('link', { name: 'Kanban', exact: true }).click();
  await expect(page.getByTestId(`kui-kanban-card-${t2.codigo}`)).toBeVisible();
  await page.screenshot({ path: join(destino!, 'kanban-dark.png'), fullPage: true });

  await page.getByRole('link', { name: 'Início', exact: true }).click();
  await expect(page.getByTestId('saudacao')).toBeVisible();
  await page.screenshot({ path: join(destino!, 'inicio-dark.png'), fullPage: true });

  // Capturas Mobile (390x844) em Cinema Dark com menu fechado e gaveta aberta.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.getByRole('link', { name: 'Dashboard', exact: true }).click({ force: true }).catch(() => {});
  await page.goto('/dashboard');
  await expect(page.getByTestId('kpi-total')).toBeVisible();
  await page.screenshot({ path: join(destino!, 'mobile-dashboard-dark.png'), fullPage: true });

  await page.getByRole('button', { name: 'Abrir menu' }).click();
  await page.screenshot({ path: join(destino!, 'mobile-menu-aberto-dark.png') });
});
