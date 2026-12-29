import { KuiBadgeTone } from '@kauhan/ui';
import { Prioridade, StatusTicket } from './tickets.modelos';

/** Mapeamento semântico único (DRY) de StatusTicket para tons de KuiBadge (@kauhan/ui). */
export function statusParaTomKui(status: StatusTicket): KuiBadgeTone {
  switch (status) {
    case 'Aberto':
      return 'neutral';
    case 'EmAndamento':
      return 'primary';
    case 'EmImpedimento':
      return 'warning';
    case 'Concluido':
      return 'success';
    case 'Cancelado':
      return 'neutral';
  }
}

/** Mapeamento semântico único (DRY) de Prioridade para tons de KuiBadge (@kauhan/ui). */
export function prioridadeParaTomKui(prioridade: Prioridade): KuiBadgeTone {
  switch (prioridade) {
    case 'Urgente':
      return 'danger';
    case 'Alta':
      return 'warning';
    case 'Media':
      return 'info';
    case 'Baixa':
      return 'neutral';
  }
}
