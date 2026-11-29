import { describe, expect, it } from 'vitest';
import { errosPorCampo, mensagemDeErro } from './erros';

describe('mensagemDeErro', () => {
  it('usa o detail da API para regra de negócio (422)', () => {
    expect(mensagemDeErro(422, { title: 'Regra de negócio violada.', detail: 'Só tickets abertos podem ser iniciados.' })).toBe(
      'Só tickets abertos podem ser iniciados.',
    );
  });

  it('pede para recarregar em conflito de versão (409)', () => {
    expect(mensagemDeErro(409, { title: 'Conflito.' })).toContain('Recarregue');
  });

  it('mostra o primeiro erro de campo num 400', () => {
    expect(mensagemDeErro(400, { title: 'Dados inválidos.', errors: { NovaSenha: ['A senha deve conter ao menos um número.'] } })).toBe(
      'A senha deve conter ao menos um número.',
    );
  });

  it('nunca expõe detalhes técnicos em erro 500', () => {
    expect(mensagemDeErro(500, { title: 'x', detail: 'NullReferenceException at ...' })).toBe(
      'Ocorreu um erro inesperado no servidor. Tente novamente em instantes.',
    );
  });

  it.each([
    [0, 'conexão'],
    [403, 'permissão'],
    [429, 'Aguarde'],
  ])('tem mensagem própria para status %i', (status, trecho) => {
    expect(mensagemDeErro(status, null)).toContain(trecho);
  });

  it('usa textos padrão quando o corpo não é ProblemDetails', () => {
    expect(mensagemDeErro(404, '<html>')).toBe('Registro não encontrado.');
    expect(mensagemDeErro(401, undefined)).toBe('Sua sessão expirou. Entre novamente.');
  });
});

describe('errosPorCampo', () => {
  it('normaliza as chaves para camelCase', () => {
    expect(errosPorCampo({ errors: { NovaSenha: ['curta'], email: ['inválido'] } })).toEqual({
      novaSenha: ['curta'],
      email: ['inválido'],
    });
  });

  it('retorna vazio quando não há erros por campo', () => {
    expect(errosPorCampo({ title: 'Conflito.' })).toEqual({});
    expect(errosPorCampo(null)).toEqual({});
  });
});
