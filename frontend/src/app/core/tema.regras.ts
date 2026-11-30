/** Regras puras de resolução e alternância do tema (claro/escuro/sistema). */

export type PreferenciaTema = 'sistema' | 'claro' | 'escuro';
export type TemaEfetivo = 'claro' | 'escuro';

export const CHAVE_TEMA_STORAGE = 'gd_tema';

/** Interpreta o valor bruto salvo no navegador (ignora valores desconhecidos). */
export function lerPreferenciaTema(valor: string | null | undefined): PreferenciaTema {
  if (valor === 'claro' || valor === 'escuro') {
    return valor;
  }
  return 'sistema';
}

/** Resolve o tema visual efetivo combinando a preferência do usuário com o sistema operacional. */
export function resolverTemaEfetivo(preferencia: PreferenciaTema, sistemaEscuro: boolean): TemaEfetivo {
  if (preferencia === 'claro' || preferencia === 'escuro') {
    return preferencia;
  }
  return sistemaEscuro ? 'escuro' : 'claro';
}

/** Alterna em 1 clique para o oposto do tema atualmente visível. */
export function proximoTema(atual: TemaEfetivo): TemaEfetivo {
  return atual === 'escuro' ? 'claro' : 'escuro';
}
