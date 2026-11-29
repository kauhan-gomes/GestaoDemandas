import { describe, expect, it } from 'vitest';
import {
  expedientesParaGrade,
  gradeExpedientePadrao,
  gradeParaExpedientes,
  normalizarHora,
  resumirExpediente,
  validarGradeExpediente,
} from './admin.regras';

describe('regras de expediente da filial', () => {
  it('normaliza hora com segundos para HH:mm', () => {
    expect(normalizarHora('08:00:00')).toBe('08:00');
    expect(normalizarHora(' 12:30 ')).toBe('12:30');
  });

  it('monta grade padrão com ou sem sábado', () => {
    const semSabado = gradeExpedientePadrao(false);
    expect(semSabado).toHaveLength(7);
    expect(gradeParaExpedientes(semSabado).map((e) => e.dia)).toEqual([
      'Monday',
      'Tuesday',
      'Wednesday',
      'Thursday',
      'Friday',
    ]);

    const comSabado = gradeExpedientePadrao(true);
    const ativos = gradeParaExpedientes(comSabado);
    expect(ativos).toHaveLength(6);
    expect(ativos.find((e) => e.dia === 'Saturday')).toEqual({ dia: 'Saturday', inicio: '08:00', fim: '12:00' });
  });

  it('converte resposta da API em grade de 7 dias mantendo horários normalizados', () => {
    const grade = expedientesParaGrade([
      { dia: 'Monday', inicio: '09:00:00', fim: '17:30:00' },
      { dia: 'Saturday', inicio: '08:00:00', fim: '12:00:00' },
    ]);
    expect(grade.find((l) => l.dia === 'Monday')).toEqual({
      dia: 'Monday',
      ativo: true,
      inicio: '09:00',
      fim: '17:30',
    });
    expect(grade.find((l) => l.dia === 'Tuesday')?.ativo).toBe(false);
    expect(grade.find((l) => l.dia === 'Saturday')?.ativo).toBe(true);
  });

  it('valida grade: exige pelo menos um dia ativo e início menor que fim', () => {
    const vazia = gradeExpedientePadrao(false).map((l) => ({ ...l, ativo: false }));
    expect(validarGradeExpediente(vazia)).toBe('Selecione pelo menos um dia de expediente.');

    const invertida = gradeExpedientePadrao(false).map((l) =>
      l.dia === 'Wednesday' ? { ...l, inicio: '18:00', fim: '08:00' } : l,
    );
    expect(validarGradeExpediente(invertida)).toContain('Qua');

    expect(validarGradeExpediente(gradeExpedientePadrao(true))).toBeNull();
  });

  it('resume os dias de expediente em português na ordem da semana', () => {
    expect(
      resumirExpediente([
        { dia: 'Saturday', inicio: '08:00', fim: '12:00' },
        { dia: 'Monday', inicio: '08:00', fim: '18:00' },
      ]),
    ).toBe('Seg, Sáb');
    expect(resumirExpediente([])).toBe('Sem expediente');
  });
});
