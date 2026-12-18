import { DiaSemana } from '../admin/admin.modelos';
import { Prioridade } from '../tickets/tickets.modelos';

export type Frequencia = 'Diaria' | 'Semanal' | 'Mensal';
export type TipoPrazo = 'Indefinido' | 'FimDoExpediente' | 'FimDoPeriodo' | 'Relativo';

export interface ConfiguracaoModelo {
  titulo: string;
  descricao: string | null;
  prioridade: Prioridade;
  frequencia: Frequencia;
  diaSemana: DiaSemana | null;
  diaMes: number | null;
  somenteDiasUteis: boolean;
  tipoPrazo: TipoPrazo;
  prazoDias: number | null;
  prazoHora: string | null;
  prazoEmDiasUteis: boolean;
  dataInicio: string;
  dataFim: string | null;
  checklist?: string[];
  tempoEstimadoMinutos?: number | null;
}

export interface CriarModelo extends ConfiguracaoModelo {
  responsavelId: string;
}

export interface ModeloRecorrente extends ConfiguracaoModelo {
  id: string;
  ativo: boolean;
  filialId: string;
  filialNome: string;
  responsavelId: string;
  responsavelNome: string;
  criadoEm: string;
}

export interface PreviaGeracao {
  chavePeriodo: string;
  dataGeracao: string;
  instanteGeracao: string;
  prazo: string | null;
}

export interface ResultadoGeracao {
  modelosAvaliados: number;
  ticketsGerados: number;
  modelosIgnorados: number;
  avisos: string[];
}

export const FREQUENCIAS: readonly Frequencia[] = ['Diaria', 'Semanal', 'Mensal'];
export const TIPOS_PRAZO: readonly TipoPrazo[] = ['Indefinido', 'FimDoExpediente', 'FimDoPeriodo', 'Relativo'];

export const ROTULO_FREQUENCIA: Record<Frequencia, string> = {
  Diaria: 'Diária',
  Semanal: 'Semanal',
  Mensal: 'Mensal',
};

export const ROTULO_TIPO_PRAZO: Record<TipoPrazo, string> = {
  Indefinido: 'Sem prazo (indefinido)',
  FimDoExpediente: 'Fim do expediente do dia',
  FimDoPeriodo: 'Fim do período',
  Relativo: 'Relativo (N dias após geração)',
};
