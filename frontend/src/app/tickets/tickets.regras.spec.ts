import { describe, expect, it } from 'vitest';
import { STATUS, StatusTicket } from './tickets.modelos';
import {
  acoesDisponiveis,
  AcaoTicket,
  calcularMinutosExecucaoAoVivo,
  descreverMudancas,
  FILTRO_VAZIO,
  filtroDaUrl,
  filtroParaApi,
  filtroParaUrl,
  formatarCargaResponsavel,
  isoParaLocal,
  localParaIso,
} from './tickets.regras';

const RESPONSAVEL = { id: 'ana', papel: 'Funcionario' as const };
const OUTRO = { id: 'bruno', papel: 'Funcionario' as const };
const GESTORA = { id: 'gestora', papel: 'Gestora' as const };

function ticket(status: StatusTicket, iniciado = status !== 'Aberto') {
  return { status, responsavelId: 'ana', iniciadoEm: iniciado ? '2026-12-01T12:00:00Z' : null };
}

describe('acoesDisponiveis (espelho das regras do domínio)', () => {
  const esperado: Record<StatusTicket, { responsavel: AcaoTicket[]; gestora: AcaoTicket[] }> = {
    Aberto: { responsavel: ['iniciar', 'impedimento'], gestora: ['editar', 'reatribuir', 'cancelar'] },
    EmAndamento: {
      responsavel: ['pausar', 'finalizar', 'impedimento', 'ajustarHorarios'],
      gestora: ['editar', 'reatribuir', 'cancelar'],
    },
    EmImpedimento: { responsavel: ['retomar', 'ajustarHorarios'], gestora: ['editar', 'reatribuir', 'cancelar'] },
    Concluido: { responsavel: ['ajustarHorarios'], gestora: ['reabrir'] },
    Cancelado: { responsavel: [], gestora: [] },
  };

  it.each(STATUS)('status %s: responsável, outro funcionário e gestora', (status) => {
    expect(acoesDisponiveis(ticket(status), RESPONSAVEL)).toEqual(esperado[status].responsavel);
    expect(acoesDisponiveis(ticket(status), OUTRO)).toEqual([]);
    expect(acoesDisponiveis(ticket(status), GESTORA)).toEqual(esperado[status].gestora);
  });

  it('impedimento antes de iniciar não permite ajustar horários', () => {
    expect(acoesDisponiveis(ticket('EmImpedimento', false), RESPONSAVEL)).toEqual(['retomar']);
  });

  it('em andamento pausado oferece retomarPausa em vez de pausar', () => {
    expect(acoesDisponiveis({ ...ticket('EmAndamento'), emPausa: true }, RESPONSAVEL)).toEqual([
      'retomarPausa',
      'finalizar',
      'impedimento',
      'ajustarHorarios',
    ]);
  });
});

describe('cronômetro ao vivo e resumo de lotação', () => {
  it('calcula minutos ativos descontando pausas encerradas e pausa aberta', () => {
    const inicio = Date.parse('2026-12-15T12:00:00Z');
    const pausaAtual = '2026-12-15T12:50:00Z';
    const agora = Date.parse('2026-12-15T13:10:00Z'); // 70 min corridos, 20 min pausa aberta, 15 min acumulados = 35 min ativos

    expect(
      calcularMinutosExecucaoAoVivo(
        {
          iniciadoEm: new Date(inicio).toISOString(),
          minutosPausadosAcumulados: 15,
          pausaAtualInicioEm: pausaAtual,
        },
        agora,
      ),
    ).toBe(35);
  });

  it('formata resumo de lotação do responsável', () => {
    expect(formatarCargaResponsavel(null)).toBe('Livre');
    expect(
      formatarCargaResponsavel({
        usuarioId: 'u1',
        emExecucao: 1,
        pausados: 1,
        naFila: 2,
        atrasados: 1,
        minutosEstimadosPendentes: 90,
      }),
    ).toBe('1 em execução · 1 pausado · 2 na fila · 1h 30min prev. · 1 atrasado');
  });
});

describe('filtros na URL', () => {
  it('ida e volta preserva os filtros', () => {
    const filtro = {
      ...FILTRO_VAZIO,
      busca: 'caixa',
      status: ['Aberto', 'EmAndamento'] as StatusTicket[],
      atrasados: true,
      pagina: 3,
      responsavelId: '0f1c3a52-0000-4000-8000-00000000000a',
    };
    expect(filtroDaUrl(filtroParaUrl(filtro))).toEqual(filtro);
  });

  it('descarta valores desconhecidos ou malformados vindos da URL', () => {
    const filtro = filtroDaUrl({
      status: ['Aberto', 'Voando'],
      prioridade: '<script>',
      filialId: "1' OR '1'='1",
      de: '31/12/2026',
      pagina: '-5',
      tamanhoPagina: '9999',
    });
    expect(filtro.status).toEqual(['Aberto']);
    expect(filtro.prioridade).toEqual([]);
    expect(filtro.filialId).toBeNull();
    expect(filtro.de).toBeNull();
    expect(filtro.pagina).toBe(1);
    expect(filtro.tamanhoPagina).toBe(20);
  });

  it('URL fica limpa com o filtro padrão', () => {
    expect(Object.values(filtroParaUrl(FILTRO_VAZIO)).every((v) => v === null)).toBe(true);
  });

  it('para a API, o período vira início e fim do dia', () => {
    const api = filtroParaApi({ ...FILTRO_VAZIO, de: '2026-12-01', ate: '2026-12-01' });
    expect(new Date(api['de'] as string).getHours()).toBe(0);
    expect(new Date(api['ate'] as string).getHours()).toBe(23);
    expect(api['pagina']).toBe('1');
    expect(api).not.toHaveProperty('busca');
  });
});

describe('descreverMudancas (histórico)', () => {
  const data = (iso: string) => `D(${iso})`;

  it('lista só os campos alterados, com rótulos em português', () => {
    expect(
      descreverMudancas(
        { Status: 'Aberto', Prioridade: 'Alta', Titulo: 'A' },
        { Status: 'EmAndamento', Prioridade: 'Alta', Titulo: 'A' },
        data,
      ),
    ).toEqual(['Status: Aberto → Em andamento']);
  });

  it('formata datas, vazios e responsável', () => {
    expect(
      descreverMudancas(
        { IniciadoEm: '2026-12-01T10:00:00Z', Descricao: null, ResponsavelId: 'a' },
        { IniciadoEm: '2026-12-01T09:30:00Z', Descricao: 'Nova', ResponsavelId: 'b' },
        data,
        { a: 'Ana', b: 'Bruno' },
      ),
    ).toEqual([
      'Início: D(2026-12-01T10:00:00Z) → D(2026-12-01T09:30:00Z)',
      'Descrição: — → Nova',
      'Responsável: Ana → Bruno',
    ]);
  });
});

describe('datas do datetime-local', () => {
  it('ida e volta preserva o minuto local', () => {
    expect(isoParaLocal(localParaIso('2026-12-01T08:30'))).toBe('2026-12-01T08:30');
  });
});
