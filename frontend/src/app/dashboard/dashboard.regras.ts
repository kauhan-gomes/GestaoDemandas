import { hojeIsoLocal } from '../modelos/modelos.regras';
import { DashboardResumo } from './dashboard.modelos';

export interface SegmentoDonut {
  chave: string;
  rotulo: string;
  quantidade: number;
  percentual: number;
  cor: string;
  dashArray: string;
  dashOffset: number;
}

export const CIRCUNFERENCIA_DONUT = 2 * Math.PI * 42;

/** Formata duração em minutos (ex.: 45 -> "45 min", 135 -> "2h 15min", 1500 -> "1d 1h"). */
export function formatarDuracaoMinutos(minutos: number | null): string {
  if (minutos === null || !Number.isFinite(minutos)) {
    return '—';
  }
  const arredondado = Math.max(0, Math.round(minutos));
  if (arredondado < 60) {
    return `${arredondado} min`;
  }
  const dias = Math.floor(arredondado / 1440);
  const horasRestantes = Math.floor((arredondado % 1440) / 60);
  const minsRestantes = arredondado % 60;
  if (dias > 0) {
    return horasRestantes > 0 ? `${dias}d ${horasRestantes}h` : `${dias}d`;
  }
  return minsRestantes > 0 ? `${horasRestantes}h ${String(minsRestantes).padStart(2, '0')}min` : `${horasRestantes}h`;
}

/** Calcula os segmentos do gráfico de rosca SVG para a distribuição por status. */
export function calcularSegmentosDonut(
  dados: Pick<DashboardResumo, 'total' | 'abertos' | 'emAndamento' | 'emImpedimento' | 'concluidos' | 'cancelados'>,
): SegmentoDonut[] {
  const itens = [
    { chave: 'Aberto', rotulo: 'Abertos', quantidade: dados.abertos, cor: '#64748b' },
    { chave: 'EmAndamento', rotulo: 'Em andamento', quantidade: dados.emAndamento, cor: 'var(--kui-primary)' },
    { chave: 'EmImpedimento', rotulo: 'Em impedimento', quantidade: dados.emImpedimento, cor: '#d97706' },
    { chave: 'Concluido', rotulo: 'Concluídos', quantidade: dados.concluidos, cor: '#1f7a38' },
    { chave: 'Cancelado', rotulo: 'Cancelados', quantidade: dados.cancelados, cor: '#a1a1aa' },
  ];

  const total = dados.total;
  let acumulado = 0;

  return itens.map((item) => {
    const fracao = total > 0 ? item.quantidade / total : 0;
    const comprimento = fracao * CIRCUNFERENCIA_DONUT;
    const offset = acumulado === 0 ? 0 : -acumulado;
    acumulado += comprimento;
    return {
      ...item,
      percentual: total > 0 ? Math.round(fracao * 1000) / 10 : 0,
      dashArray: `${comprimento} ${CIRCUNFERENCIA_DONUT - comprimento}`,
      dashOffset: offset,
    };
  });
}

/** Percentual para barras horizontais proporcionais (0..100). */
export function calcularPercentualBarra(valor: number, maximo: number): number {
  if (maximo <= 0 || valor <= 0) {
    return 0;
  }
  return Math.min(100, Math.round((valor / maximo) * 100));
}

/** Intervalo [de, ate] dos últimos N dias até hoje (no fuso local). */
export function intervaloUltimosDias(dias: number, agora = new Date()): { de: string; ate: string } {
  const inicio = new Date(agora.getFullYear(), agora.getMonth(), agora.getDate() - Math.max(0, dias - 1));
  return { de: hojeIsoLocal(inicio), ate: hojeIsoLocal(agora) };
}
