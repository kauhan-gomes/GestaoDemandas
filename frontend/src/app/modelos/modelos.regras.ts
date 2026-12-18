import { DiaSemana, ROTULO_DIA } from '../admin/admin.modelos';
import { normalizarHora } from '../admin/admin.regras';
import { Prioridade } from '../tickets/tickets.modelos';
import { ConfiguracaoModelo, Frequencia, ROTULO_FREQUENCIA, TipoPrazo } from './modelos.modelos';

export interface ValoresFormularioModelo {
  titulo: string;
  descricao: string;
  prioridade: Prioridade;
  frequencia: Frequencia;
  diaSemana: DiaSemana | null;
  diaMes: number | null;
  somenteDiasUteis: boolean;
  tipoPrazo: TipoPrazo;
  prazoDias: number | null;
  prazoHora: string;
  prazoEmDiasUteis: boolean;
  dataInicio: string;
  dataFim: string;
  checklist?: string[];
  tempoEstimadoMinutos?: number | null;
}

/** Data de hoje no fuso local formatada como yyyy-MM-dd (para <input type="date">). */
export function hojeIsoLocal(agora = new Date()): string {
  const p = (n: number) => String(n).padStart(2, '0');
  return `${agora.getFullYear()}-${p(agora.getMonth() + 1)}-${p(agora.getDate())}`;
}

/**
 * Monta o payload limpo de configuração de modelo, zerando campos condicionais que não se aplicam
 * à frequência ou ao tipo de prazo escolhidos (evita rejeição 422 por campos residuais).
 */
export function montarConfiguracao(valores: ValoresFormularioModelo): ConfiguracaoModelo {
  const relativo = valores.tipoPrazo === 'Relativo';
  return {
    titulo: valores.titulo.trim(),
    descricao: valores.descricao.trim() || null,
    prioridade: valores.prioridade,
    frequencia: valores.frequencia,
    diaSemana: valores.frequencia === 'Semanal' ? valores.diaSemana : null,
    diaMes: valores.frequencia === 'Mensal' ? valores.diaMes : null,
    somenteDiasUteis: valores.somenteDiasUteis,
    tipoPrazo: valores.tipoPrazo,
    prazoDias: relativo ? valores.prazoDias : null,
    prazoHora: relativo && valores.prazoHora ? normalizarHora(valores.prazoHora) : null,
    prazoEmDiasUteis: relativo ? valores.prazoEmDiasUteis : false,
    dataInicio: valores.dataInicio,
    dataFim: valores.dataFim.trim() || null,
    checklist: valores.checklist ?? [],
    tempoEstimadoMinutos:
      typeof valores.tempoEstimadoMinutos === 'number' && Number.isFinite(valores.tempoEstimadoMinutos) && valores.tempoEstimadoMinutos > 0
        ? Math.round(valores.tempoEstimadoMinutos)
        : null,
  };
}

/** Descrição legível da regra de recorrência para cartões e listas. */
export function descreverRegra(
  modelo: Pick<ConfiguracaoModelo, 'frequencia' | 'diaSemana' | 'diaMes' | 'somenteDiasUteis'>,
): string {
  const base = ROTULO_FREQUENCIA[modelo.frequencia];
  const detalhe =
    modelo.frequencia === 'Semanal' && modelo.diaSemana
      ? ` · ${ROTULO_DIA[modelo.diaSemana]}`
      : modelo.frequencia === 'Mensal' && modelo.diaMes
        ? ` · Dia ${modelo.diaMes}`
        : '';
  const diasUteis = modelo.somenteDiasUteis
    ? modelo.frequencia === 'Diaria'
      ? ' (somente dias úteis)'
      : ' (ajustada para dia útil)'
    : '';
  return `${base}${detalhe}${diasUteis}`;
}

/** Descrição legível da regra de prazo para cartões e listas. */
export function descreverPrazo(
  modelo: Pick<ConfiguracaoModelo, 'tipoPrazo' | 'prazoDias' | 'prazoHora' | 'prazoEmDiasUteis'>,
): string {
  switch (modelo.tipoPrazo) {
    case 'Indefinido':
      return 'Indefinido';
    case 'FimDoExpediente':
      return 'Fim do expediente';
    case 'FimDoPeriodo':
      return 'Fim do período';
    case 'Relativo': {
      const dias = modelo.prazoDias ?? 0;
      const tipoDia = modelo.prazoEmDiasUteis ? (dias === 1 ? 'dia útil' : 'dias úteis') : dias === 1 ? 'dia corrido' : 'dias corridos';
      const hora = modelo.prazoHora ? ` às ${normalizarHora(modelo.prazoHora)}` : '';
      return `${dias} ${tipoDia}${hora}`;
    }
  }
}
