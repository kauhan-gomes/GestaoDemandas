import { KuiIconName } from '@kauhan/ui';
import { Papel } from './modelos';

export interface ItemNavegacao {
  rota: string;
  rotulo: string;
  icone: KuiIconName;
  /** Papéis que veem o item; vazio = todos os autenticados. */
  papeis: readonly Papel[];
}

/**
 * Itens do menu lateral. Só entram itens de telas que existem e respeitam o papel autenticado.
 */
export const ITENS_NAVEGACAO: readonly ItemNavegacao[] = [
  { rota: '/', rotulo: 'Início', icone: 'home', papeis: [] },
  { rota: '/dashboard', rotulo: 'Dashboard', icone: 'dashboard', papeis: [] },
  { rota: '/minha-fila', rotulo: 'Minha fila', icone: 'inbox', papeis: ['Funcionario'] },
  { rota: '/tickets', rotulo: 'Tickets', icone: 'ticket', papeis: [] },
  { rota: '/kanban', rotulo: 'Kanban', icone: 'kanban', papeis: [] },
  { rota: '/calendario', rotulo: 'Calendário', icone: 'calendar', papeis: [] },
  { rota: '/modelos', rotulo: 'Modelos', icone: 'repeat', papeis: ['Gestora'] },
  { rota: '/filiais', rotulo: 'Filiais', icone: 'building', papeis: ['Gestora'] },
  { rota: '/usuarios', rotulo: 'Usuários', icone: 'users', papeis: ['Gestora'] },
];

export function itensPara(papel: Papel, itens: readonly ItemNavegacao[] = ITENS_NAVEGACAO): ItemNavegacao[] {
  return itens.filter((i) => i.papeis.length === 0 || i.papeis.includes(papel));
}

export function rotuloDoPapel(papel: Papel): string {
  return papel === 'Gestora' ? 'Gestora' : 'Funcionário';
}
