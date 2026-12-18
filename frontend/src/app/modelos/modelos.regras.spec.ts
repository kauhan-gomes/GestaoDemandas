import { describe, expect, it } from 'vitest';
import { descreverPrazo, descreverRegra, hojeIsoLocal, montarConfiguracao, ValoresFormularioModelo } from './modelos.regras';

const BASE: ValoresFormularioModelo = {
  titulo: '  Fechar caixa  ',
  descricao: '   ',
  prioridade: 'Alta',
  frequencia: 'Diaria',
  diaSemana: 'Monday',
  diaMes: 15,
  somenteDiasUteis: true,
  tipoPrazo: 'FimDoExpediente',
  prazoDias: 2,
  prazoHora: '17:00:00',
  prazoEmDiasUteis: true,
  dataInicio: '2026-12-01',
  dataFim: '',
};

describe('regras de modelos recorrentes', () => {
  it('limpa campos condicionais não aplicáveis na frequência diária com prazo não relativo', () => {
    const cfg = montarConfiguracao(BASE);
    expect(cfg).toEqual({
      titulo: 'Fechar caixa',
      descricao: null,
      prioridade: 'Alta',
      frequencia: 'Diaria',
      diaSemana: null,
      diaMes: null,
      somenteDiasUteis: true,
      tipoPrazo: 'FimDoExpediente',
      prazoDias: null,
      prazoHora: null,
      prazoEmDiasUteis: false,
      dataInicio: '2026-12-01',
      dataFim: null,
      checklist: [],
      tempoEstimadoMinutos: null,
    });
  });

  it('preserva checklist e tempo estimado configurados no modelo recorrente', () => {
    const cfg = montarConfiguracao({ ...BASE, checklist: ['Abrir PDV', 'Conferir troco'], tempoEstimadoMinutos: 45 });
    expect(cfg.checklist).toEqual(['Abrir PDV', 'Conferir troco']);
    expect(cfg.tempoEstimadoMinutos).toBe(45);
  });

  it('preserva diaSemana na semanal e campos de prazo no relativo', () => {
    const cfg = montarConfiguracao({
      ...BASE,
      frequencia: 'Semanal',
      diaSemana: 'Saturday',
      tipoPrazo: 'Relativo',
      prazoDias: 3,
      prazoHora: '12:00:00',
      prazoEmDiasUteis: true,
      dataFim: '2026-12-31',
    });
    expect(cfg.diaSemana).toBe('Saturday');
    expect(cfg.diaMes).toBeNull();
    expect(cfg.prazoDias).toBe(3);
    expect(cfg.prazoHora).toBe('12:00');
    expect(cfg.prazoEmDiasUteis).toBe(true);
    expect(cfg.dataFim).toBe('2026-12-31');
  });

  it('preserva diaMes na mensal e zera diaSemana', () => {
    const cfg = montarConfiguracao({ ...BASE, frequencia: 'Mensal', diaMes: 31 });
    expect(cfg.diaMes).toBe(31);
    expect(cfg.diaSemana).toBeNull();
  });

  it('descreve regras de recorrência em português', () => {
    expect(descreverRegra({ frequencia: 'Diaria', diaSemana: null, diaMes: null, somenteDiasUteis: true })).toBe(
      'Diária (somente dias úteis)',
    );
    expect(descreverRegra({ frequencia: 'Semanal', diaSemana: 'Saturday', diaMes: null, somenteDiasUteis: false })).toBe(
      'Semanal · Sábado',
    );
    expect(descreverRegra({ frequencia: 'Mensal', diaSemana: null, diaMes: 10, somenteDiasUteis: true })).toBe(
      'Mensal · Dia 10 (ajustada para dia útil)',
    );
  });

  it('descreve regras de prazo em português', () => {
    expect(descreverPrazo({ tipoPrazo: 'Indefinido', prazoDias: null, prazoHora: null, prazoEmDiasUteis: false })).toBe(
      'Indefinido',
    );
    expect(descreverPrazo({ tipoPrazo: 'FimDoExpediente', prazoDias: null, prazoHora: null, prazoEmDiasUteis: false })).toBe(
      'Fim do expediente',
    );
    expect(descreverPrazo({ tipoPrazo: 'FimDoPeriodo', prazoDias: null, prazoHora: null, prazoEmDiasUteis: false })).toBe(
      'Fim do período',
    );
    expect(descreverPrazo({ tipoPrazo: 'Relativo', prazoDias: 1, prazoHora: '17:30:00', prazoEmDiasUteis: true })).toBe(
      '1 dia útil às 17:30',
    );
    expect(descreverPrazo({ tipoPrazo: 'Relativo', prazoDias: 3, prazoHora: '18:00', prazoEmDiasUteis: false })).toBe(
      '3 dias corridos às 18:00',
    );
  });

  it('formata data local em yyyy-MM-dd', () => {
    expect(hojeIsoLocal(new Date(2026, 11, 5, 9, 0))).toBe('2026-12-05');
  });
});
