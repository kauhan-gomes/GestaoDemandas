import { FormControl, FormGroup } from '@angular/forms';
import { describe, expect, it } from 'vitest';
import { camposIguais, problemasDaSenha, senhaForte } from './senha';
import { itensPara, ItemNavegacao, rotuloDoPapel } from './navegacao';

describe('política de senha', () => {
  it.each([
    ['curta', ['tamanho', 'maiuscula', 'numero']],
    ['abcdefghij', ['maiuscula', 'numero']],
    ['ABCDEFGHIJ1', ['minuscula']],
    ['Abcdefghij1', []],
  ])('"%s" → %j', (senha, esperado) => {
    expect(problemasDaSenha(senha).map((p) => p.chave)).toEqual(esperado);
  });

  it('o validador acusa senha fraca e aceita senha forte', () => {
    expect(senhaForte(new FormControl('fraca'))).toHaveProperty('senhaFraca');
    expect(senhaForte(new FormControl('Senha-Forte-123'))).toBeNull();
  });

  it('confirmação precisa ser igual à nova senha', () => {
    const grupo = new FormGroup(
      { nova: new FormControl('Senha-Forte-123'), confirmacao: new FormControl('Outra-Senha-123') },
      { validators: camposIguais('nova', 'confirmacao') },
    );
    expect(grupo.errors).toEqual({ naoConferem: true });

    grupo.controls.confirmacao.setValue('Senha-Forte-123');
    expect(grupo.errors).toBeNull();
  });
});

describe('navegação por papel', () => {
  const itens: ItemNavegacao[] = [
    { rota: '/', rotulo: 'Início', icone: 'home', papeis: [] },
    { rota: '/filiais', rotulo: 'Filiais', icone: 'building', papeis: ['Gestora'] },
    { rota: '/fila', rotulo: 'Minha fila', icone: 'inbox', papeis: ['Funcionario', 'Gestora'] },
  ];

  it('a gestora vê tudo', () => {
    expect(itensPara('Gestora', itens).map((i) => i.rotulo)).toEqual(['Início', 'Filiais', 'Minha fila']);
  });

  it('o funcionário não vê itens só da gestora', () => {
    expect(itensPara('Funcionario', itens).map((i) => i.rotulo)).toEqual(['Início', 'Minha fila']);
  });

  it('rótulo do papel em português', () => {
    expect(rotuloDoPapel('Funcionario')).toBe('Funcionário');
    expect(rotuloDoPapel('Gestora')).toBe('Gestora');
  });
});
