import { Params } from '@angular/router';
import { Usuario } from '../core/modelos';
import { formatarDuracaoMinutos } from '../dashboard/dashboard.regras';
import {
  CargaUsuario,
  PERIODICIDADES,
  Periodicidade,
  PRIORIDADES,
  Prioridade,
  ROTULO_CAMPO,
  ROTULO_PERIODICIDADE,
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  STATUS,
  StatusTicket,
  Ticket,
} from './tickets.modelos';

export type AcaoTicket =
  | 'iniciar'
  | 'pausar'
  | 'retomarPausa'
  | 'impedimento'
  | 'retomar'
  | 'finalizar'
  | 'ajustarHorarios'
  | 'editar'
  | 'reatribuir'
  | 'cancelar'
  | 'reabrir';

/**
 * Ações que a tela oferece para o usuário neste ticket. Espelha as regras do domínio só para
 * mostrar os botões certos — a API valida tudo de novo (permissão, status e ordem).
 */
export function acoesDisponiveis(
  ticket: Pick<Ticket, 'status' | 'responsavelId' | 'iniciadoEm'> & { emPausa?: boolean },
  usuario: Pick<Usuario, 'id' | 'papel'>,
): AcaoTicket[] {
  const acoes: AcaoTicket[] = [];
  const ehResponsavel = ticket.responsavelId === usuario.id;
  const ehGestora = usuario.papel === 'Gestora';
  const s = ticket.status;

  if (ehResponsavel) {
    if (s === 'Aberto') acoes.push('iniciar');
    if (s === 'EmAndamento') {
      acoes.push(ticket.emPausa ? 'retomarPausa' : 'pausar');
      acoes.push('finalizar');
    }
    if (s === 'Aberto' || s === 'EmAndamento') acoes.push('impedimento');
    if (s === 'EmImpedimento') acoes.push('retomar');
    if (ticket.iniciadoEm && (s === 'EmAndamento' || s === 'EmImpedimento' || s === 'Concluido')) acoes.push('ajustarHorarios');
  }

  if (ehGestora) {
    if (s === 'Aberto' || s === 'EmAndamento' || s === 'EmImpedimento') {
      acoes.push('editar', 'reatribuir', 'cancelar');
    }
    if (s === 'Concluido') acoes.push('reabrir');
  }

  return acoes;
}

/** Filtros da lista de tickets (refletidos na URL para recarregar/compartilhar). */
export interface FiltroLista {
  busca: string;
  status: StatusTicket[];
  prioridade: Prioridade[];
  periodicidade: Periodicidade[];
  filialId: string | null;
  responsavelId: string | null;
  de: string | null;
  ate: string | null;
  atrasados: boolean;
  pagina: number;
  tamanhoPagina: number;
}

export const FILTRO_VAZIO: FiltroLista = {
  busca: '',
  status: [],
  prioridade: [],
  periodicidade: [],
  filialId: null,
  responsavelId: null,
  de: null,
  ate: null,
  atrasados: false,
  pagina: 1,
  tamanhoPagina: 20,
};

const TAMANHOS_PAGINA = [10, 20, 50, 100];

/** Lê os filtros da URL aceitando só valores conhecidos (entrada da URL não é confiável). */
export function filtroDaUrl(params: Params): FiltroLista {
  const lista = (chave: string): string[] => {
    const valor = params[chave];
    return valor === undefined ? [] : Array.isArray(valor) ? valor : [valor];
  };
  const uuid = (valor: unknown): string | null =>
    typeof valor === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(valor) ? valor : null;
  const data = (valor: unknown): string | null => (typeof valor === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(valor) ? valor : null);
  const pagina = Number.parseInt(String(params['pagina'] ?? '1'), 10);
  const tamanho = Number.parseInt(String(params['tamanhoPagina'] ?? '20'), 10);

  return {
    busca: typeof params['busca'] === 'string' ? params['busca'].slice(0, 100) : '',
    status: lista('status').filter((s): s is StatusTicket => (STATUS as readonly string[]).includes(s)),
    prioridade: lista('prioridade').filter((p): p is Prioridade => (PRIORIDADES as readonly string[]).includes(p)),
    periodicidade: lista('periodicidade').filter((p): p is Periodicidade => (PERIODICIDADES as readonly string[]).includes(p)),
    filialId: uuid(params['filialId']),
    responsavelId: uuid(params['responsavelId']),
    de: data(params['de']),
    ate: data(params['ate']),
    atrasados: params['atrasados'] === 'true',
    pagina: Number.isFinite(pagina) && pagina >= 1 ? pagina : 1,
    tamanhoPagina: TAMANHOS_PAGINA.includes(tamanho) ? tamanho : 20,
  };
}

/** Grava na URL só o que difere do padrão (URL curta e legível). */
export function filtroParaUrl(filtro: FiltroLista): Params {
  return {
    busca: filtro.busca.trim() || null,
    status: filtro.status.length ? filtro.status : null,
    prioridade: filtro.prioridade.length ? filtro.prioridade : null,
    periodicidade: filtro.periodicidade.length ? filtro.periodicidade : null,
    filialId: filtro.filialId,
    responsavelId: filtro.responsavelId,
    de: filtro.de,
    ate: filtro.ate,
    atrasados: filtro.atrasados ? 'true' : null,
    pagina: filtro.pagina > 1 ? filtro.pagina : null,
    tamanhoPagina: filtro.tamanhoPagina !== 20 ? filtro.tamanhoPagina : null,
  };
}

/**
 * Converte o filtro em parâmetros da API. As datas do período são dias inteiros no fuso do navegador:
 * "de" = início do dia, "até" = fim do dia.
 */
export function filtroParaApi(filtro: FiltroLista): Record<string, string | string[]> {
  const params: Record<string, string | string[]> = {
    pagina: String(filtro.pagina),
    tamanhoPagina: String(filtro.tamanhoPagina),
  };
  if (filtro.busca.trim()) params['busca'] = filtro.busca.trim();
  if (filtro.status.length) params['status'] = filtro.status;
  if (filtro.prioridade.length) params['prioridade'] = filtro.prioridade;
  if (filtro.periodicidade.length) params['periodicidade'] = filtro.periodicidade;
  if (filtro.filialId) params['filialId'] = filtro.filialId;
  if (filtro.responsavelId) params['responsavelId'] = filtro.responsavelId;
  if (filtro.de) params['de'] = new Date(`${filtro.de}T00:00:00`).toISOString();
  if (filtro.ate) params['ate'] = new Date(`${filtro.ate}T23:59:59.999`).toISOString();
  if (filtro.atrasados) params['atrasados'] = 'true';
  return params;
}

/** Descreve uma mudança registrada no histórico ("Prioridade: Alta → Urgente"). */
export function descreverMudancas(
  antes: Record<string, string | null>,
  depois: Record<string, string | null>,
  formatarData: (iso: string) => string,
  nomes: Record<string, string> = {},
): string[] {
  const campos = Object.keys(depois).filter((c) => c in antes && antes[c] !== depois[c]);
  return campos.map((campo) => {
    const formatar = (valor: string | null): string => {
      if (valor === null || valor === '') return '—';
      if (campo === 'Status') return ROTULO_STATUS[valor as StatusTicket] ?? valor;
      if (campo === 'Prioridade') return ROTULO_PRIORIDADE[valor as Prioridade] ?? valor;
      if (campo === 'Periodicidade') return ROTULO_PERIODICIDADE[valor as Periodicidade] ?? valor;
      if (campo === 'Prazo' || campo === 'IniciadoEm' || campo === 'FinalizadoEm') return formatarData(valor);
      if (campo === 'ResponsavelId' || campo === 'FilialId') return nomes[valor] ?? 'outro';
      if (campo === 'TempoEstimadoMinutos') {
        const n = Number(valor);
        return Number.isFinite(n) ? formatarDuracaoMinutos(n) : valor;
      }
      if (campo === 'EmPausa') return valor === 'true' ? 'Em pausa' : 'Em execução';
      return valor;
    };
    return `${ROTULO_CAMPO[campo] ?? campo}: ${formatar(antes[campo])} → ${formatar(depois[campo])}`;
  });
}

/** Converte o valor de um <input type="datetime-local"> (hora local do navegador) em ISO 8601 com fuso. */
export function localParaIso(valor: string): string {
  return new Date(valor).toISOString();
}

/** Converte um instante ISO para o formato de <input type="datetime-local"> na hora local do navegador. */
export function isoParaLocal(iso: string): string {
  const d = new Date(iso);
  const p = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}

/**
 * Calcula os minutos ativos de execução de um ticket iniciado, descontando pausas/impedimentos
 * já encerrados e a pausa/impedimento atualmente aberto.
 */
export function calcularMinutosExecucaoAoVivo(
  ticket: {
    iniciadoEm: string | null;
    finalizadoEm?: string | null;
    minutosPausadosAcumulados?: number;
    pausaAtualInicioEm?: string | null;
  },
  agoraMs = Date.now(),
): number | null {
  if (!ticket.iniciadoEm) return null;
  const inicioMs = new Date(ticket.iniciadoEm).getTime();
  if (!Number.isFinite(inicioMs)) return null;
  const fimRefMs = ticket.finalizadoEm ? new Date(ticket.finalizadoEm).getTime() : agoraMs;
  if (!Number.isFinite(fimRefMs) || fimRefMs <= inicioMs) return 0;

  let pausaAbertaMs = 0;
  if (!ticket.finalizadoEm && ticket.pausaAtualInicioEm) {
    const pausaIniMs = new Date(ticket.pausaAtualInicioEm).getTime();
    if (Number.isFinite(pausaIniMs) && fimRefMs > pausaIniMs) {
      pausaAbertaMs = fimRefMs - Math.max(inicioMs, pausaIniMs);
    }
  }

  const totalBrutoMin = (fimRefMs - inicioMs - pausaAbertaMs) / 60_000;
  const descontado = totalBrutoMin - (ticket.minutosPausadosAcumulados ?? 0);
  return Math.max(0, Math.round(descontado));
}

/** Resumo curto da lotação de um funcionário para orientar a atribuição/reatribuição. */
export function formatarCargaResponsavel(carga?: CargaUsuario | null): string {
  if (!carga) return 'Livre';
  const partes: string[] = [];
  if (carga.emExecucao > 0) {
    partes.push(`${carga.emExecucao} em execução`);
  }
  if (carga.pausados > 0) {
    partes.push(`${carga.pausados} ${carga.pausados === 1 ? 'pausado' : 'pausados'}`);
  }
  if (carga.naFila > 0) {
    partes.push(`${carga.naFila} na fila`);
  }
  if (partes.length === 0) {
    return 'Livre';
  }
  if (carga.minutosEstimadosPendentes > 0) {
    partes.push(`${formatarDuracaoMinutos(carga.minutosEstimadosPendentes)} prev.`);
  }
  if (carga.atrasados > 0) {
    partes.push(`${carga.atrasados} ${carga.atrasados === 1 ? 'atrasado' : 'atrasados'}`);
  }
  return partes.join(' · ');
}
