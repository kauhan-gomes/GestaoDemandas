import { Papel } from './modelos';

export interface ItemNavegacao {
  rota: string;
  rotulo: string;
  icone: string;
  /** Papéis que veem o item; vazio = todos os autenticados. */
  papeis: readonly Papel[];
}

/**
 * Itens do menu lateral. Cada etapa acrescenta as suas telas aqui
 * (só entram itens de telas que já existem — nada de link para página vazia).
 */
export const ITENS_NAVEGACAO: readonly ItemNavegacao[] = [
  { rota: '/', rotulo: 'Início', icone: 'home', papeis: [] },
  { rota: '/dashboard', rotulo: 'Dashboard', icone: 'analytics', papeis: [] },
  { rota: '/minha-fila', rotulo: 'Minha fila', icone: 'inbox', papeis: ['Funcionario'] },
  { rota: '/tickets', rotulo: 'Tickets', icone: 'confirmation_number', papeis: [] },
  { rota: '/kanban', rotulo: 'Kanban', icone: 'view_kanban', papeis: [] },
  { rota: '/calendario', rotulo: 'Calendário', icone: 'calendar_month', papeis: [] },
  { rota: '/modelos', rotulo: 'Modelos', icone: 'event_repeat', papeis: ['Gestora'] },
  { rota: '/filiais', rotulo: 'Filiais', icone: 'store', papeis: ['Gestora'] },
  { rota: '/usuarios', rotulo: 'Usuários', icone: 'group', papeis: ['Gestora'] },
];

export function itensPara(papel: Papel, itens: readonly ItemNavegacao[] = ITENS_NAVEGACAO): ItemNavegacao[] {
  return itens.filter((i) => i.papeis.length === 0 || i.papeis.includes(papel));
}

export function rotuloDoPapel(papel: Papel): string {
  return papel === 'Gestora' ? 'Gestora' : 'Funcionário';
}
