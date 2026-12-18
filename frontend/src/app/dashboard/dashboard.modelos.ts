export interface MotivoImpedimentoResumo {
  motivo: string;
  quantidade: number;
}

export interface ResumoPorGrupo {
  id: string;
  nome: string;
  total: number;
  concluidos: number;
  atrasados: number;
  emImpedimento: number;
  emAndamento?: number;
  minutosEstimadosPendentes?: number;
}

export interface DashboardResumo {
  total: number;
  abertos: number;
  emAndamento: number;
  emImpedimento: number;
  concluidos: number;
  cancelados: number;
  atrasados: number;
  concluidosComPrazo: number;
  concluidosNoPrazo: number;
  percentualNoPrazo: number | null;
  tempoMedioCorridoMinutos: number | null;
  tempoMedioUtilLiquidoMinutos: number | null;
  tempoEstimadoTotalMinutos?: number;
  tempoMedioEstimadoMinutos?: number | null;
  topMotivosImpedimento: MotivoImpedimentoResumo[];
  porFilial: ResumoPorGrupo[];
  porResponsavel: ResumoPorGrupo[];
}

export interface FiltroDashboard {
  de: string | null;
  ate: string | null;
  filialId: string | null;
  responsavelId: string | null;
}
