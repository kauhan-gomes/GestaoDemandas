import { describe, expect, it } from 'vitest';
import { TicketResumo } from './tickets.modelos';
import {
  agruparPorColuna,
  agruparTicketsPorDia,
  chaveDataLocal,
  gerarGradeMensal,
  gerarGradeSemanal,
  podeArrastarNoKanban,
  transicaoKanban,
} from './visualizacoes.regras';

const RESPONSAVEL = { id: 'ana', papel: 'Funcionario' as const };
const OUTRO = { id: 'bruno', papel: 'Funcionario' as const };
const GESTORA = { id: 'gestora', papel: 'Gestora' as const };

function resumo(parcial: Partial<TicketResumo> = {}): TicketResumo {
  return {
    id: 't1',
    numero: 1,
    codigo: 'TK-000001',
    titulo: 'Ticket teste',
    status: 'Aberto',
    prioridade: 'Media',
    periodicidade: 'Avulso',
    prazo: null,
    atrasado: false,
    filialId: 'f1',
    filialNome: 'Filial 1',
    responsavelId: 'ana',
    responsavelNome: 'Ana',
    iniciadoEm: null,
    finalizadoEm: null,
    criadoEm: '2026-12-01T10:00:00Z',
    ...parcial,
  };
}

describe('regras do Kanban', () => {
  it('permite ao responsável iniciar, sinalizar impedimento, retomar e finalizar conforme histórico de início', () => {
    const aberto = resumo({ status: 'Aberto', iniciadoEm: null });
    expect(transicaoKanban('Aberto', 'EmAndamento', aberto, RESPONSAVEL)).toBe('iniciar');
    expect(transicaoKanban('Aberto', 'EmImpedimento', aberto, RESPONSAVEL)).toBe('impedimento');
    expect(transicaoKanban('Aberto', 'Concluido', aberto, RESPONSAVEL)).toBeNull();

    const andamento = resumo({ status: 'EmAndamento', iniciadoEm: '2026-12-01T10:00:00Z' });
    expect(transicaoKanban('EmAndamento', 'Concluido', andamento, RESPONSAVEL)).toBe('finalizar');
    expect(transicaoKanban('EmAndamento', 'EmImpedimento', andamento, RESPONSAVEL)).toBe('impedimento');
    expect(transicaoKanban('EmAndamento', 'Aberto', andamento, RESPONSAVEL)).toBeNull();

    const impedidoAntesIniciar = resumo({ status: 'EmImpedimento', iniciadoEm: null });
    expect(transicaoKanban('EmImpedimento', 'Aberto', impedidoAntesIniciar, RESPONSAVEL)).toBe('retomar');
    expect(transicaoKanban('EmImpedimento', 'EmAndamento', impedidoAntesIniciar, RESPONSAVEL)).toBeNull();

    const impedidoDepoisIniciar = resumo({ status: 'EmImpedimento', iniciadoEm: '2026-12-01T10:00:00Z' });
    expect(transicaoKanban('EmImpedimento', 'EmAndamento', impedidoDepoisIniciar, RESPONSAVEL)).toBe('retomar');
    expect(transicaoKanban('EmImpedimento', 'Aberto', impedidoDepoisIniciar, RESPONSAVEL)).toBeNull();
  });

  it('permite à gestora apenas reabrir (Concluído → Em andamento) e bloqueia outro funcionário', () => {
    const concluido = resumo({ status: 'Concluido', iniciadoEm: '2026-12-01T10:00:00Z' });
    expect(transicaoKanban('Concluido', 'EmAndamento', concluido, GESTORA)).toBe('reabrir');
    expect(transicaoKanban('Aberto', 'EmAndamento', resumo(), GESTORA)).toBeNull();
    expect(transicaoKanban('Aberto', 'EmAndamento', resumo(), OUTRO)).toBeNull();

    expect(podeArrastarNoKanban(concluido, GESTORA)).toBe(true);
    expect(podeArrastarNoKanban(resumo({ status: 'Aberto' }), GESTORA)).toBe(false);
    expect(podeArrastarNoKanban(concluido, RESPONSAVEL)).toBe(false);
    expect(podeArrastarNoKanban(resumo({ status: 'Aberto' }), RESPONSAVEL)).toBe(true);
  });

  it('agrupa tickets nas 4 colunas ignorando cancelados', () => {
    const grupos = agruparPorColuna([
      resumo({ id: '1', status: 'Aberto' }),
      resumo({ id: '2', status: 'EmImpedimento' }),
      resumo({ id: '3', status: 'Cancelado' }),
      resumo({ id: '4', status: 'Concluido' }),
    ]);
    expect(grupos.Aberto.map((t) => t.id)).toEqual(['1']);
    expect(grupos.EmAndamento).toEqual([]);
    expect(grupos.EmImpedimento.map((t) => t.id)).toEqual(['2']);
    expect(grupos.Concluido.map((t) => t.id)).toEqual(['4']);
  });
});

describe('regras do Calendário', () => {
  it('gera grade mensal completa de segunda a domingo com marcação de hoje', () => {
    // Dezembro de 2026: 1º cai numa terça-feira (dia 30/11 entra como segunda) e 31 cai numa quinta (3/1 entra como domingo).
    const hoje = new Date(2026, 11, 15);
    const grade = gerarGradeMensal(2026, 11, hoje);
    expect(grade.length % 7).toBe(0);
    expect(grade[0].chave).toBe('2026-11-30');
    expect(grade[0].doMesAtual).toBe(false);
    expect(grade.at(-1)?.chave).toBe('2027-01-03');
    expect(grade.find((c) => c.ehHoje)?.chave).toBe('2026-12-15');
  });

  it('gera grade semanal de 7 dias começando na segunda-feira', () => {
    const quarta = new Date(2026, 11, 16);
    const semana = gerarGradeSemanal(quarta, quarta);
    expect(semana).toHaveLength(7);
    expect(semana[0].chave).toBe('2026-12-14');
    expect(semana[6].chave).toBe('2026-12-20');
    expect(semana.find((c) => c.ehHoje)?.chave).toBe('2026-12-16');
  });

  it('agrupa tickets com prazo pelo dia local em ordem crescente e ignora sem prazo', () => {
    const d1 = new Date(2026, 11, 10, 17, 0).toISOString();
    const d2 = new Date(2026, 11, 10, 9, 0).toISOString();
    const chave = chaveDataLocal(new Date(2026, 11, 10));

    const agrupado = agruparTicketsPorDia([
      resumo({ id: 'tarde', prazo: d1 }),
      resumo({ id: 'sem-prazo', prazo: null }),
      resumo({ id: 'manha', prazo: d2 }),
    ]);

    expect(Object.keys(agrupado)).toEqual([chave]);
    expect(agrupado[chave].map((t) => t.id)).toEqual(['manha', 'tarde']);
  });
});
