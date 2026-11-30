import { expect, test } from '@playwright/test';
import {
  criarFuncionarioAtivo,
  EMAIL_GESTORA,
  entrarPelaTela,
  SENHA_GESTORA_DEFINITIVA,
  tokenDaGestora,
  vencerPrazoNoBanco,
} from './apoio';

/**
 * Fluxos de tickets de ponta a ponta: Minha fila, Lista com filtros na URL, Detalhe,
 * ajuste de horários, isolamento entre funcionários, conflito 409 e ações da gestora.
 */
test.describe.configure({ mode: 'serial' });

interface TicketCriado {
  id: string;
  codigo: string;
  titulo: string;
}

let tokenGestora = '';
let filialSulId = '';
let carla = { id: '', email: '', senha: '' };
let diego = { id: '', email: '', senha: '' };
let tAtrasado: TicketCriado;
let tFluxo: TicketCriado;
let tSemPrazo: TicketCriado;
let tConflito: TicketCriado;
let tDiego: TicketCriado;

function formatarLocal(data: Date): string {
  const p = (n: number) => String(n).padStart(2, '0');
  return `${data.getFullYear()}-${p(data.getMonth() + 1)}-${p(data.getDate())}T${p(data.getHours())}:${p(data.getMinutes())}`;
}

test.beforeAll(async ({ request }) => {
  tokenGestora = await tokenDaGestora(request);
  const auth = { Authorization: `Bearer ${tokenGestora}` };

  const criarFilial = async (nome: string): Promise<string> => {
    const resp = await request.post('/api/filiais', {
      headers: auth,
      data: {
        nome,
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
    expect(resp.status()).toBe(201);
    return (await resp.json()).id;
  };

  const filialNorteId = await criarFilial('Filial Norte E2E');
  filialSulId = await criarFilial('Filial Sul E2E');

  carla = await criarFuncionarioAtivo(request, tokenGestora, {
    nome: 'Carla E2E',
    email: 'carla.e2e@teste.local',
    filialId: filialNorteId,
  });
  diego = await criarFuncionarioAtivo(request, tokenGestora, {
    nome: 'Diego E2E',
    email: 'diego.e2e@teste.local',
    filialId: filialSulId,
  });

  const futuro = (horas: number) => new Date(Date.now() + horas * 3_600_000).toISOString();

  const criarTicket = async (corpo: Record<string, unknown>): Promise<TicketCriado> => {
    const resp = await request.post('/api/tickets', { headers: auth, data: corpo });
    expect(resp.status()).toBe(201);
    return await resp.json();
  };

  tAtrasado = await criarTicket({
    titulo: 'Conferir estoque da manhã',
    descricao: 'Validar saldo físico com o sistema.',
    prioridade: 'Alta',
    periodicidade: 'Diario',
    prazo: futuro(2),
    responsavelId: carla.id,
  });
  await vencerPrazoNoBanco(tAtrasado.id);

  tFluxo = await criarTicket({
    titulo: 'Fechar caixa principal',
    descricao: 'Conferir recebimentos em dinheiro, cartão e Pix.',
    prioridade: 'Urgente',
    periodicidade: 'Avulso',
    prazo: futuro(4),
    responsavelId: carla.id,
  });

  tSemPrazo = await criarTicket({
    titulo: 'Organizar arquivo semanal',
    descricao: 'Separar notas fiscais da semana.',
    prioridade: 'Media',
    periodicidade: 'Semanal',
    prazo: null,
    responsavelId: carla.id,
  });

  tConflito = await criarTicket({
    titulo: 'Revisar planilha de custos',
    descricao: 'Conferência mensal.',
    prioridade: 'Baixa',
    periodicidade: 'Mensal',
    prazo: futuro(12),
    responsavelId: carla.id,
  });

  tDiego = await criarTicket({
    titulo: 'Relatório exclusivo do Diego',
    descricao: 'Pertence à Filial Sul.',
    prioridade: 'Alta',
    periodicidade: 'Avulso',
    prazo: futuro(6),
    responsavelId: diego.id,
  });
});

test('minha fila destaca atrasados primeiro e executa ciclo completo pelas ações rápidas', async ({ page }) => {
  await entrarPelaTela(page, carla.email, carla.senha);
  await expect(page.getByTestId('saudacao')).toBeVisible();

  await page.getByRole('link', { name: 'Minha fila', exact: true }).click();
  await expect(page).toHaveURL(/\/minha-fila$/);

  const cards = page.locator('[data-testid^="fila-card-"]');
  await expect(cards).toHaveCount(4);
  // Atrasado aparece primeiro mesmo tendo prioridade Alta (menor que Urgente).
  await expect(cards.nth(0)).toHaveAttribute('data-testid', `fila-card-${tAtrasado.codigo}`);
  await expect(cards.nth(0).getByTestId('selo-atrasado')).toBeVisible();
  await expect(cards.nth(1)).toHaveAttribute('data-testid', `fila-card-${tFluxo.codigo}`);

  const cardFluxo = page.getByTestId(`fila-card-${tFluxo.codigo}`);
  await cardFluxo.getByTestId('acao-iniciar').click();
  await expect(cardFluxo).toContainText('Em andamento');

  await cardFluxo.getByTestId('acao-impedimento').click();
  await page.getByTestId('dialogo-motivo-campo').fill('Aguardando comprovante do banco');
  await page.getByTestId('dialogo-motivo-confirmar').click();
  await expect(cardFluxo).toContainText('Em impedimento');

  await cardFluxo.getByTestId('acao-retomar').click();
  await expect(cardFluxo).toContainText('Em andamento');

  await cardFluxo.getByTestId('acao-finalizar').click();
  await expect(page.getByTestId('dialogo-motivo-confirmar')).toBeDisabled();
  await page.getByTestId('dialogo-motivo-campo').fill('Caixa conferido sem divergências e relatório salvo.');
  await page.getByTestId('dialogo-motivo-confirmar').click();
  // Ticket concluído sai da fila de pendentes.
  await expect(cards).toHaveCount(3);
  await expect(cardFluxo).toHaveCount(0);

  // Clicar na área do card abre diretamente o detalhe do ticket para ver a descrição.
  await page.getByTestId(`fila-card-${tAtrasado.codigo}`).locator('mat-card-content').click();
  await expect(page).toHaveURL(new RegExp(`/tickets/${tAtrasado.id}$`));
  await expect(page.getByTestId('detalhe-descricao')).toHaveText('Validar saldo físico com o sistema.');
});

test('detalhe exibe o que foi feito, permite comentar andamento, ajustar horários e audita tudo', async ({ page }) => {
  await entrarPelaTela(page, carla.email, carla.senha);
  await page.goto(`/tickets/${tFluxo.id}`);

  await expect(page.getByTestId('detalhe-codigo')).toHaveText(tFluxo.codigo);
  await expect(page.getByTestId('detalhe-status')).toHaveText('Concluído');
  await expect(page.getByTestId('detalhe-resolucao')).toHaveText(
    'Caixa conferido sem divergências e relatório salvo.',
  );
  await expect(page.getByTestId('lista-impedimentos')).toContainText('Aguardando comprovante do banco');

  // Registra comentário de andamento e confirma persistência após recarregar.
  await page.getByTestId('comentario-campo').fill('Comprovante enviado também por e-mail para conferência.');
  await page.getByTestId('comentario-enviar').click();
  await expect(page.getByTestId('lista-comentarios')).toContainText(
    'Comprovante enviado também por e-mail para conferência.',
  );
  await expect(page.getByTestId('lista-comentarios')).toContainText('Carla E2E');

  await page.reload();
  await expect(page.getByTestId('lista-comentarios')).toContainText(
    'Comprovante enviado também por e-mail para conferência.',
  );

  // Ajusta o horário de início para 20 min atrás (não cai no impedimento, que aconteceu depois).
  await page.getByTestId('acao-ajustar-horarios').click();
  const vinteMinAtras = new Date(Date.now() - 20 * 60_000);
  await page.getByTestId('horario-inicio').fill(formatarLocal(vinteMinAtras));
  await page.getByTestId('horario-motivo').fill('Esqueci de clicar ao começar');
  await page.getByTestId('horario-confirmar').click();

  const historico = page.getByTestId('historico-auditoria');
  await expect(historico.getByTestId('evento-Criado')).toBeVisible();
  await expect(historico.getByTestId('evento-Iniciado')).toBeVisible();
  await expect(historico.getByTestId('evento-ImpedimentoSinalizado')).toContainText('Aguardando comprovante do banco');
  await expect(historico.getByTestId('evento-Retomado')).toBeVisible();
  await expect(historico.getByTestId('evento-Finalizado')).toContainText(
    'Caixa conferido sem divergências e relatório salvo.',
  );
  await expect(historico.getByTestId('evento-HorariosAjustados')).toContainText('Esqueci de clicar ao começar');
});

test('funcionário não acessa ticket de colega (404) nem vê filtros de filial/responsável', async ({ page }) => {
  await entrarPelaTela(page, carla.email, carla.senha);

  await page.goto(`/tickets/${tDiego.id}`);
  await expect(page.getByTestId('ticket-nao-encontrado')).toBeVisible();

  await page.goto('/tickets');
  await expect(page.getByTestId('tabela-tickets')).toBeVisible();
  await expect(page.getByTestId('tabela-tickets')).not.toContainText(tDiego.titulo);
  await expect(page.getByTestId('filtro-filial')).toHaveCount(0);
  await expect(page.getByTestId('filtro-responsavel')).toHaveCount(0);
});

test('conflito 409 ao agir sobre ticket alterado por outra pessoa recarrega os dados atualizados', async ({ page, request }) => {
  await entrarPelaTela(page, carla.email, carla.senha);
  await page.goto(`/tickets/${tConflito.id}`);
  await expect(page.getByTestId('detalhe-titulo')).toHaveText('Revisar planilha de custos');

  // Gestora altera o ticket pela API enquanto Carla está com a tela aberta.
  const edicao = await request.put(`/api/tickets/${tConflito.id}`, {
    headers: { Authorization: `Bearer ${tokenGestora}` },
    data: {
      titulo: 'Revisar planilha de custos (atualizada)',
      descricao: 'Conferência mensal revisada.',
      prioridade: 'Alta',
      periodicidade: 'Mensal',
      prazo: new Date(Date.now() + 12 * 3_600_000).toISOString(),
    },
  });
  expect(edicao.ok()).toBeTruthy();

  // Carla clica Iniciar com a versão antiga: recebe 409, aviso aparece e a tela recarrega o novo título.
  await page.getByTestId('acao-iniciar').click();
  await expect(page.getByText(/alterado por outra pessoa/i)).toBeVisible();
  await expect(page.getByTestId('detalhe-titulo')).toHaveText('Revisar planilha de custos (atualizada)');
  await expect(page.getByTestId('detalhe-status')).toHaveText('Aberto');

  // Com a versão atualizada, a ação funciona normalmente.
  await page.getByTestId('acao-iniciar').click();
  await expect(page.getByTestId('detalhe-status')).toHaveText('Em andamento');
});

test('gestora filtra a lista com persistência na URL e busca por código', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Tickets', exact: true }).click();
  await expect(page).toHaveURL(/\/tickets$/);

  // Filtra pela Filial Sul (onde está apenas o ticket do Diego).
  await page.getByTestId('filtro-filial').click();
  await page.getByRole('option', { name: 'Filial Sul E2E' }).click();
  await expect(page).toHaveURL(new RegExp(`filialId=${filialSulId}`));
  await expect(page.getByTestId('tabela-tickets')).toContainText(tDiego.titulo);
  await expect(page.getByTestId('tabela-tickets')).not.toContainText(tAtrasado.titulo);

  // Recarregar mantém o filtro da URL.
  await page.reload();
  await expect(page.getByTestId('tabela-tickets')).toContainText(tDiego.titulo);
  await expect(page.getByTestId('tabela-tickets')).not.toContainText(tAtrasado.titulo);

  // Limpa filtros e marca somente atrasados.
  await page.getByTestId('botao-limpar-filtros').click();
  await page.getByTestId('filtro-atrasados').click();
  await expect(page).toHaveURL(/atrasados=true/);
  await expect(page.getByTestId('tabela-tickets')).toContainText(tAtrasado.titulo);
  await expect(page.getByTestId('tabela-tickets')).not.toContainText(tDiego.titulo);

  // Limpa e busca por código exato.
  await page.getByTestId('botao-limpar-filtros').click();
  await page.getByTestId('filtro-busca').fill(tSemPrazo.codigo);
  await page.getByTestId('filtro-busca').press('Enter');
  await expect(page.getByTestId('tabela-tickets')).toContainText(tSemPrazo.titulo);
  await expect(page.getByTestId('tabela-tickets')).not.toContainText(tAtrasado.titulo);
});

test('gestora reabre ticket concluído e cancela ticket aberto registrando motivos na auditoria', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);

  // Reabre ticket concluído e registra comentário da gestora.
  await page.goto(`/tickets/${tFluxo.id}`);
  await expect(page.getByTestId('detalhe-status')).toHaveText('Concluído');
  await page.getByTestId('comentario-campo').fill('Favor anexar também o comprovante do Pix.');
  await page.getByTestId('comentario-enviar').click();
  await expect(page.getByTestId('lista-comentarios')).toContainText('Favor anexar também o comprovante do Pix.');
  await page.getByTestId('acao-reabrir').click();
  await page.getByTestId('dialogo-motivo-campo').fill('Faltou anexar o comprovante');
  await page.getByTestId('dialogo-motivo-confirmar').click();

  await expect(page.getByTestId('detalhe-status')).toHaveText('Em andamento');
  await expect(page.getByTestId('historico-auditoria').getByTestId('evento-Reaberto')).toContainText(
    'Faltou anexar o comprovante',
  );

  // Cancela ticket aberto (campo de comentário deixa de ser exibido).
  await page.goto(`/tickets/${tSemPrazo.id}`);
  await expect(page.getByTestId('detalhe-status')).toHaveText('Aberto');
  await page.getByTestId('acao-cancelar').click();
  await page.getByTestId('dialogo-motivo-campo').fill('Demanda substituída por novo processo');
  await page.getByTestId('dialogo-motivo-confirmar').click();

  await expect(page.getByTestId('detalhe-status')).toHaveText('Cancelado');
  await expect(page.getByTestId('barra-acoes')).toHaveCount(0);
  await expect(page.getByTestId('comentario-campo')).toHaveCount(0);
  await expect(page.getByTestId('historico-auditoria').getByTestId('evento-Cancelado')).toContainText(
    'Demanda substituída por novo processo',
  );
});
