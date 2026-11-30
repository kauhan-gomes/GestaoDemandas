import { describe, expect, it } from 'vitest';
import { lerPreferenciaTema, proximoTema, resolverTemaEfetivo } from './tema.regras';

describe('regras de tema (claro/escuro)', () => {
  it('interpreta apenas claro e escuro como preferências explícitas', () => {
    expect(lerPreferenciaTema('escuro')).toBe('escuro');
    expect(lerPreferenciaTema('claro')).toBe('claro');
    expect(lerPreferenciaTema(null)).toBe('sistema');
    expect(lerPreferenciaTema('')).toBe('sistema');
    expect(lerPreferenciaTema('invalido')).toBe('sistema');
  });

  it('acompanha o sistema operacional quando a preferência é sistema', () => {
    expect(resolverTemaEfetivo('sistema', true)).toBe('escuro');
    expect(resolverTemaEfetivo('sistema', false)).toBe('claro');
  });

  it('respeita preferência explícita independentemente do sistema', () => {
    expect(resolverTemaEfetivo('escuro', false)).toBe('escuro');
    expect(resolverTemaEfetivo('claro', true)).toBe('claro');
  });

  it('alterna para o tema oposto ao atualmente visível', () => {
    expect(proximoTema('claro')).toBe('escuro');
    expect(proximoTema('escuro')).toBe('claro');
  });
});
