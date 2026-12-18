import { describe, expect, it } from 'vitest';
import { formatarSeloNaoLidas, tempoRelativoCurto } from './notificacoes.regras';

describe('regras da central de notificações', () => {
  it('formata o selo do sininho com teto 9+', () => {
    expect(formatarSeloNaoLidas(0)).toBe('');
    expect(formatarSeloNaoLidas(-2)).toBe('');
    expect(formatarSeloNaoLidas(4)).toBe('4');
    expect(formatarSeloNaoLidas(9)).toBe('9');
    expect(formatarSeloNaoLidas(12)).toBe('9+');
  });

  it('formata tempo relativo curto em português', () => {
    const ref = new Date('2026-12-17T15:00:00Z');
    expect(tempoRelativoCurto('2026-12-17T14:59:40Z', ref)).toBe('agora');
    expect(tempoRelativoCurto('2026-12-17T14:45:00Z', ref)).toBe('há 15 min');
    expect(tempoRelativoCurto('2026-12-17T12:00:00Z', ref)).toBe('há 3 h');
    expect(tempoRelativoCurto('2026-12-15T15:00:00Z', ref)).toBe('há 2 d');
  });
});
