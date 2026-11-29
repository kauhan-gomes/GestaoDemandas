import { describe, expect, it } from 'vitest';
import {
  calcularPercentualBarra,
  calcularSegmentosDonut,
  formatarDuracaoMinutos,
  intervaloUltimosDias,
} from './dashboard.regras';

describe('regras do Dashboard', () => {
  it('formata durações em minutos, horas e dias', () => {
    expect(formatarDuracaoMinutos(null)).toBe('—');
    expect(formatarDuracaoMinutos(0)).toBe('0 min');
    expect(formatarDuracaoMinutos(45.4)).toBe('45 min');
    expect(formatarDuracaoMinutos(60)).toBe('1h');
    expect(formatarDuracaoMinutos(210)).toBe('3h 30min');
    expect(formatarDuracaoMinutos(1440)).toBe('1d');
    expect(formatarDuracaoMinutos(1560)).toBe('1d 2h');
  });

  it('calcula segmentos do gráfico de rosca somando 100%', () => {
    const segmentos = calcularSegmentosDonut({
      total: 10,
      abertos: 2,
      emAndamento: 3,
      emImpedimento: 1,
      concluidos: 3,
      cancelados: 1,
    });
    expect(segmentos).toHaveLength(5);
    expect(segmentos.reduce((acc, s) => acc + s.percentual, 0)).toBe(100);
    expect(segmentos[0].dashOffset).toBe(0);
    expect(segmentos[1].dashOffset).toBeLessThan(0);
  });

  it('lida com total zero sem gerar NaN', () => {
    const segmentos = calcularSegmentosDonut({
      total: 0,
      abertos: 0,
      emAndamento: 0,
      emImpedimento: 0,
      concluidos: 0,
      cancelados: 0,
    });
    expect(segmentos.every((s) => s.percentual === 0)).toBe(true);
  });

  it('calcula percentual de barra com limites 0..100', () => {
    expect(calcularPercentualBarra(0, 10)).toBe(0);
    expect(calcularPercentualBarra(5, 0)).toBe(0);
    expect(calcularPercentualBarra(3, 4)).toBe(75);
    expect(calcularPercentualBarra(12, 10)).toBe(100);
  });

  it('gera intervalo dos últimos N dias no fuso local', () => {
    const ref = new Date(2026, 10, 29, 14, 0); // 29/11/2026
    expect(intervaloUltimosDias(7, ref)).toEqual({ de: '2026-11-23', ate: '2026-11-29' });
  });
});
