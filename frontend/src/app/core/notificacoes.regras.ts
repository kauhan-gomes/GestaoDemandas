export type TipoNotificacao =
  | 'TicketAtribuido'
  | 'ImpedimentoSinalizado'
  | 'TicketFinalizado'
  | 'NovoComentario'
  | 'TicketReaberto'
  | 'TicketCancelado';

export interface Notificacao {
  id: string;
  tipo: TipoNotificacao;
  titulo: string;
  mensagem: string;
  ticketId: string | null;
  criadaEm: string;
  lidaEm: string | null;
}

export interface ResumoNotificacoes {
  naoLidas: number;
  itens: Notificacao[];
}

export const ICONE_NOTIFICACAO: Record<TipoNotificacao, string> = {
  TicketAtribuido: 'assignment_ind',
  ImpedimentoSinalizado: 'pause_circle',
  TicketFinalizado: 'check_circle',
  NovoComentario: 'chat_bubble',
  TicketReaberto: 'replay',
  TicketCancelado: 'cancel',
};

/** Formata o contador de não lidas para o selo do sininho ("9+" acima de 9, string vazia quando zero). */
export function formatarSeloNaoLidas(naoLidas: number): string {
  if (naoLidas <= 0) return '';
  return naoLidas > 9 ? '9+' : String(naoLidas);
}

/** Formata tempo decorrido amigável ("agora", "há 5 min", "há 2 h", "há 3 d"). */
export function tempoRelativoCurto(iso: string, agora = new Date()): string {
  const data = new Date(iso);
  if (Number.isNaN(data.getTime())) return '';
  const diffSeg = Math.max(0, Math.floor((agora.getTime() - data.getTime()) / 1000));
  if (diffSeg < 60) return 'agora';
  const diffMin = Math.floor(diffSeg / 60);
  if (diffMin < 60) return `há ${diffMin} min`;
  const diffHoras = Math.floor(diffMin / 60);
  if (diffHoras < 24) return `há ${diffHoras} h`;
  const diffDias = Math.floor(diffHoras / 24);
  return `há ${diffDias} d`;
}
