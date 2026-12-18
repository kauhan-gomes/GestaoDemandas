/** Tipos e rótulos de tickets (espelham os DTOs da API). */

export type StatusTicket = 'Aberto' | 'EmAndamento' | 'EmImpedimento' | 'Concluido' | 'Cancelado';
export type Prioridade = 'Baixa' | 'Media' | 'Alta' | 'Urgente';
export type Periodicidade = 'Avulso' | 'Diario' | 'Semanal' | 'Mensal';
export type TipoEvento =
  | 'Criado'
  | 'Editado'
  | 'Reatribuido'
  | 'Iniciado'
  | 'ImpedimentoSinalizado'
  | 'Retomado'
  | 'Finalizado'
  | 'HorariosAjustados'
  | 'Cancelado'
  | 'Reaberto'
  | 'Pausado';

export interface PausaExecucao {
  inicioEm: string;
  fimEm: string | null;
  observacao: string | null;
}

export interface Impedimento {
  motivo: string;
  inicioEm: string;
  fimEm: string | null;
}

export interface ComentarioTicket {
  id: string;
  autorId: string;
  autorNome: string;
  texto: string;
  em: string;
}

export interface ItemChecklist {
  id: string;
  ordem: number;
  titulo: string;
  concluido: boolean;
  concluidoEm: string | null;
}

export interface Ticket {
  id: string;
  numero: number;
  codigo: string;
  titulo: string;
  descricao: string | null;
  status: StatusTicket;
  prioridade: Prioridade;
  periodicidade: Periodicidade;
  prazo: string | null;
  atrasado: boolean;
  filialId: string;
  filialNome: string;
  responsavelId: string;
  responsavelNome: string;
  iniciadoEm: string | null;
  finalizadoEm: string | null;
  resolucao: string | null;
  modeloRecorrenteId: string | null;
  criadoEm: string;
  versao: number;
  impedimentos: Impedimento[];
  comentarios: ComentarioTicket[];
  checklist: ItemChecklist[];
  emPausa?: boolean;
  tempoEstimadoMinutos?: number | null;
  minutosPausadosAcumulados?: number;
  pausaAtualInicioEm?: string | null;
  pausas?: PausaExecucao[];
}

export interface CargaUsuario {
  usuarioId: string;
  emExecucao: number;
  pausados: number;
  naFila: number;
  atrasados: number;
  minutosEstimadosPendentes: number;
}

export type TicketResumo = Omit<
  Ticket,
  'descricao' | 'resolucao' | 'modeloRecorrenteId' | 'versao' | 'impedimentos' | 'comentarios' | 'checklist' | 'pausas'
> & {
  checklistTotal?: number;
  checklistConcluidos?: number;
};

export interface Pagina<T> {
  itens: T[];
  pagina: number;
  tamanhoPagina: number;
  total: number;
  totalPaginas: number;
}

export interface EventoTicket {
  tipo: TipoEvento;
  em: string;
  autorId: string | null;
  autorNome: string;
  motivo: string | null;
  antes: Record<string, string | null>;
  depois: Record<string, string | null>;
}

export const STATUS: readonly StatusTicket[] = ['Aberto', 'EmAndamento', 'EmImpedimento', 'Concluido', 'Cancelado'];
export const PRIORIDADES: readonly Prioridade[] = ['Urgente', 'Alta', 'Media', 'Baixa'];
export const PERIODICIDADES: readonly Periodicidade[] = ['Avulso', 'Diario', 'Semanal', 'Mensal'];

export const ROTULO_STATUS: Record<StatusTicket, string> = {
  Aberto: 'Aberto',
  EmAndamento: 'Em andamento',
  EmImpedimento: 'Em impedimento',
  Concluido: 'Concluído',
  Cancelado: 'Cancelado',
};

export const ROTULO_PRIORIDADE: Record<Prioridade, string> = {
  Baixa: 'Baixa',
  Media: 'Média',
  Alta: 'Alta',
  Urgente: 'Urgente',
};

export const ROTULO_PERIODICIDADE: Record<Periodicidade, string> = {
  Avulso: 'Avulso',
  Diario: 'Diário',
  Semanal: 'Semanal',
  Mensal: 'Mensal',
};

export const ROTULO_EVENTO: Record<TipoEvento, string> = {
  Criado: 'Ticket criado',
  Editado: 'Dados editados',
  Reatribuido: 'Responsável alterado',
  Iniciado: 'Execução iniciada',
  ImpedimentoSinalizado: 'Impedimento sinalizado',
  Retomado: 'Execução retomada',
  Finalizado: 'Ticket finalizado',
  HorariosAjustados: 'Horários ajustados',
  Cancelado: 'Ticket cancelado',
  Reaberto: 'Ticket reaberto',
  Pausado: 'Execução pausada',
};

export const ROTULO_CAMPO: Record<string, string> = {
  Titulo: 'Título',
  Descricao: 'Descrição',
  Prioridade: 'Prioridade',
  Periodicidade: 'Periodicidade',
  Prazo: 'Prazo',
  Status: 'Status',
  ResponsavelId: 'Responsável',
  FilialId: 'Filial',
  IniciadoEm: 'Início',
  FinalizadoEm: 'Fim',
  Resolucao: 'O que foi feito',
  TempoEstimadoMinutos: 'Tempo estimado (min)',
  EmPausa: 'Pausa',
};
