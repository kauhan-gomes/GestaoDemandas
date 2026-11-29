import { expect, test } from '@playwright/test';
import {
  criarFuncionarioAtivo,
  EMAIL_GESTORA,
  entrarPelaTela,
  SENHA_GESTORA_DEFINITIVA,
  tokenDaGestora,
} from './apoio';

/**
 * Modelos recorrentes de ponta a ponta (Etapa 9b):
 * criação com prévia ao vivo das 5 gerações, edição, reatribuição, pausar/ativar,
 * execução manual "Gerar agora" idempotente e bloqueio de funcionário.
 */
test.describe.configure({ mode: 'serial' });

let func1 = { id: '', email: '', senha: '' };

test.beforeAll(async ({ request }) => {
  const token = await tokenDaGestora(request);
  const auth = { Authorization: `Bearer ${token}` };

  const f1 = await request.post('/api/filiais', {
    headers: auth,
    data: {
      nome: 'Filial Modelo A',
      expedientes: [
        { dia: 'Monday', inicio: '00:01', fim: '23:59' },
        { dia: 'Tuesday', inicio: '00:01', fim: '23:59' },
        { dia: 'Wednesday', inicio: '00:01', fim: '23:59' },
        { dia: 'Thursday', inicio: '00:01', fim: '23:59' },
        { dia: 'Friday', inicio: '00:01', fim: '23:59' },
        { dia: 'Saturday', inicio: '00:01', fim: '23:59' },
        { dia: 'Sunday', inicio: '00:01', fim: '23:59' },
      ],
    },
  });
  expect(f1.status()).toBe(201);
  const filialAId = (await f1.json()).id;

  const f2 = await request.post('/api/filiais', {
    headers: auth,
    data: {
      nome: 'Filial Modelo B',
      expedientes: [
        { dia: 'Monday', inicio: '00:01', fim: '23:59' },
        { dia: 'Tuesday', inicio: '00:01', fim: '23:59' },
        { dia: 'Wednesday', inicio: '00:01', fim: '23:59' },
        { dia: 'Thursday', inicio: '00:01', fim: '23:59' },
        { dia: 'Friday', inicio: '00:01', fim: '23:59' },
        { dia: 'Saturday', inicio: '00:01', fim: '23:59' },
        { dia: 'Sunday', inicio: '00:01', fim: '23:59' },
      ],
    },
  });
  expect(f2.status()).toBe(201);
  const filialBId = (await f2.json()).id;

  func1 = await criarFuncionarioAtivo(request, token, {
    nome: 'Lucas Modelo',
    email: 'lucas.modelo@teste.local',
    filialId: filialAId,
  });

  await criarFuncionarioAtivo(request, token, {
    nome: 'Paula Modelo',
    email: 'paula.modelo@teste.local',
    filialId: filialBId,
  });
});

test('gestora cria modelo com prévia ao vivo, edita, reatribui, pausa/ativa e executa Gerar agora', async ({ page }) => {
  test.setTimeout(90_000);
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);
  await page.getByRole('link', { name: 'Modelos', exact: true }).click();
  await expect(page).toHaveURL(/\/modelos$/);

  // Abre criação e valida a prévia ao vivo antes de salvar.
  await page.getByTestId('botao-novo-modelo').click();
  await page.getByTestId('modelo-titulo').fill('Conferência diária de caixa');
  await page.getByTestId('modelo-descricao').fill('Conferir abertura e fechamento.');
  await page.getByTestId('modelo-prioridade').click();
  await page.getByRole('option', { name: 'Alta' }).click();
  await page.getByTestId('modelo-responsavel').click();
  await page.getByRole('option', { name: /Lucas Modelo/ }).click();

  // Prévia ao vivo mostra 5 próximas gerações calculadas pela API real.
  await expect(page.getByTestId('item-previa')).toHaveCount(5);

  await page.getByTestId('modelo-salvar').click();
  const card = page.getByTestId('modelo-card-Conferência diária de caixa');
  await expect(card).toBeVisible();
  await expect(card).toContainText('Ativo');
  await expect(card).toContainText('Lucas Modelo (Filial Modelo A)');

  // Edita título e prioridade.
  await card.getByTestId('modelo-acao-editar').click();
  await expect(page.getByTestId('item-previa')).toHaveCount(5);
  await page.getByTestId('modelo-titulo').fill('Conferência diária de caixa (v2)');
  await page.getByTestId('modelo-prioridade').click();
  await page.getByRole('option', { name: 'Urgente' }).click();
  await page.getByTestId('modelo-salvar').click();

  const cardV2 = page.getByTestId('modelo-card-Conferência diária de caixa (v2)');
  await expect(cardV2).toBeVisible();
  await expect(cardV2).toContainText('Urgente');

  // Reatribui para Paula Modelo (Filial Modelo B).
  await cardV2.getByTestId('modelo-acao-reatribuir').click();
  await page.getByTestId('reatribuir-responsavel').click();
  await page.getByRole('option', { name: /Paula Modelo/ }).click();
  await page.getByTestId('reatribuir-confirmar').click();
  await expect(cardV2).toContainText('Paula Modelo (Filial Modelo B)');

  // Pausa e reativa.
  await cardV2.getByTestId('modelo-acao-alternar').click();
  await expect(cardV2).toContainText('Pausado');
  await cardV2.getByTestId('modelo-acao-alternar').click();
  await expect(cardV2).toContainText('Ativo');

  // Executa "Gerar agora": gera o ticket de hoje e, na segunda execução, é idempotente (0 novos).
  await page.getByTestId('botao-gerar-agora').click();
  await expect(page.getByTestId('resultado-geracao')).toContainText('1 ticket gerado');

  await page.getByTestId('botao-gerar-agora').click();
  await expect(page.getByTestId('resultado-geracao')).toContainText('0 tickets gerados');
});

test('funcionário não acessa a tela de modelos recorrentes', async ({ page }) => {
  await entrarPelaTela(page, func1.email, func1.senha);
  await page.goto('/modelos');
  await expect(page).toHaveURL('/');
});
