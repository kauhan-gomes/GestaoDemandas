import { describe, expect, it } from 'vitest';
import { gerarCsv, sanitizarCelulaCsv } from './exportacao';

describe('exportação CSV segura (Excel PT-BR + AppSec)', () => {
  it('neutraliza payloads de CSV Formula Injection (=, +, -, @, tab, cr)', () => {
    expect(sanitizarCelulaCsv('=CMD|\' /C calc\'!A0')).toBe('\'=CMD|\' /C calc\'!A0');
    expect(sanitizarCelulaCsv('+SUM(A1:A5)')).toBe('\'+SUM(A1:A5)');
    expect(sanitizarCelulaCsv('-1+1')).toBe('\'-1+1');
    expect(sanitizarCelulaCsv('@IMPORTXML("http://x")')).toBe('"\'@IMPORTXML(""http://x"")"');
    expect(sanitizarCelulaCsv('   =1+1')).toBe('\'   =1+1');
  });

  it('mantém números negativos legítimos sem prefixo extra', () => {
    expect(sanitizarCelulaCsv(-42)).toBe('-42');
    expect(sanitizarCelulaCsv('-15,5')).toBe('-15,5');
  });

  it('escapa ponto-e-vírgula, aspas duplas e quebras de linha e adiciona BOM UTF-8', () => {
    const csv = gerarCsv(
      ['Código', 'Título', 'Observação'],
      [['TK-000001', 'Caixa; Filial "Centro"', 'Linha 1\nLinha 2']],
    );

    expect(csv.startsWith('\uFEFF')).toBe(true);
    expect(csv).toBe('\uFEFFCódigo;Título;Observação\r\nTK-000001;"Caixa; Filial ""Centro""";"Linha 1\nLinha 2"\r\n');
  });
});
