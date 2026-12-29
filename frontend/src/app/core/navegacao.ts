import { Papel } from './modelos';

export interface ItemNavegacao {
  rota: string;
  rotulo: string;
  icone: string;
  /** Papéis que veem o item; vazio = todos os autenticados. */
  papeis: readonly Papel[];
}

/**
 * Itens do menu lateral. Só entram itens de telas que existem e respeitam o papel autenticado.
 */
export const ITENS_NAVEGACAO: readonly ItemNavegacao[] = [
  { rota: '/', rotulo: 'Início', icone: '⌂', papeis: [] },
  { rota: '/dashboard', rotulo: 'Dashboard', icone: '◫', papeis: [] },
  { rota: '/minha-fila', rotulo: 'Minha fila', icone: '▣', papeis: ['Funcionario'] },
  { rota: '/tickets', rotulo: 'Tickets', icone: '▤', papeis: [] },
  { rota: '/kanban', rotulo: 'Kanban', icone: '▥', papeis: [] },
  { rota: '/calendario', rotulo: 'Calendário', icone: '▦', papeis: [] },
  { rota: '/modelos', rotulo: 'Modelos', icone: '↻', papeis: ['Gestora'] },
  { rota: '/filiais', rotulo: 'Filiais', icone: '◈', papeis: ['Gestora'] },
  { rota: '/usuarios', rotulo: 'Usuários', icone: '◉', papeis: ['Gestora'] },
];

export function itensPara(papel: Papel, itens: readonly ItemNavegacao[] = ITENS_NAVEGACAO): ItemNavegacao[] {
  return itens.filter((i) => i.papeis.length === 0 || i.papeis.includes(papel));
}

export function rotuloDoPapel(papel: Papel): string {
  return papel === 'Gestora' ? 'Gestora' : 'Funcionário';
}
