import { DiaSemana, FilialDetalhe } from '../admin/admin.modelos';
import { Usuario } from '../core/modelos';
import { StatusTicket, TicketResumo } from './tickets.modelos';

export type ColunaKanban = Exclude<StatusTicket, 'Cancelado'>;

export const COLUNAS_KANBAN: readonly ColunaKanban[] = ['Aberto', 'EmAndamento', 'EmImpedimento', 'Concluido'];

export type TransicaoKanban = 'iniciar' | 'impedimento' | 'retomar' | 'finalizar' | 'reabrir';

/**
 * Resolve qual comando de domínio corresponde a mover um cartão no Kanban de `origem` para `destino`.
 * Retorna `null` quando a movimentação não é permitida (espelho das regras do domínio; a API valida de novo).
 */
export function transicaoKanban(
  origem: ColunaKanban,
  destino: ColunaKanban,
  ticket: Pick<TicketResumo, 'responsavelId' | 'iniciadoEm'>,
  usuario: Pick<Usuario, 'id' | 'papel'>,
): TransicaoKanban | null {
  if (origem === destino) {
    return null;
  }

  const ehResponsavel = ticket.responsavelId === usuario.id;
  const ehGestora = usuario.papel === 'Gestora';

  if (ehResponsavel) {
    if (origem === 'Aberto' && destino === 'EmAndamento') return 'iniciar';
    if ((origem === 'Aberto' || origem === 'EmAndamento') && destino === 'EmImpedimento') return 'impedimento';
    if (origem === 'EmImpedimento' && destino === 'Aberto' && !ticket.iniciadoEm) return 'retomar';
    if (origem === 'EmImpedimento' && destino === 'EmAndamento' && Boolean(ticket.iniciadoEm)) return 'retomar';
    if (origem === 'EmAndamento' && destino === 'Concluido') return 'finalizar';
  }

  if (ehGestora && origem === 'Concluido' && destino === 'EmAndamento') {
    return 'reabrir';
  }

  return null;
}

/** Indica se o cartão pode ser arrastado para pelo menos uma outra coluna pelo usuário logado. */
export function podeArrastarNoKanban(
  ticket: Pick<TicketResumo, 'status' | 'responsavelId' | 'iniciadoEm'>,
  usuario: Pick<Usuario, 'id' | 'papel'>,
): boolean {
  if (ticket.status === 'Cancelado') {
    return false;
  }
  const origem = ticket.status;
  return COLUNAS_KANBAN.some((destino) => transicaoKanban(origem, destino, ticket, usuario) !== null);
}

/** Agrupa tickets nas 4 colunas do Kanban preservando a ordem vinda da API. */
export function agruparPorColuna(tickets: readonly TicketResumo[]): Record<ColunaKanban, TicketResumo[]> {
  const mapa: Record<ColunaKanban, TicketResumo[]> = {
    Aberto: [],
    EmAndamento: [],
    EmImpedimento: [],
    Concluido: [],
  };
  for (const t of tickets) {
    if (t.status !== 'Cancelado') {
      mapa[t.status].push(t);
    }
  }
  return mapa;
}

// ---------- Calendário ----------

export interface CelulaCalendario {
  chave: string;
  data: Date;
  dia: number;
  /** Índice na semana começando na segunda-feira (0 = Seg ... 6 = Dom). */
  diaSemanaIndice: number;
  doMesAtual: boolean;
  ehHoje: boolean;
}

export interface ConfiguracaoExpedienteCalendario {
  diasUteisSemana: ReadonlySet<number>;
  feriadosPorChave: Readonly<Record<string, string>>;
}

export interface ClassificacaoDiaCalendario {
  diaUtil: boolean;
  feriado: string | null;
}

export const CABECALHO_SEMANA: readonly string[] = ['Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb', 'Dom'];

const INDICE_POR_DIA_SEMANA: Record<DiaSemana, number> = {
  Monday: 0,
  Tuesday: 1,
  Wednesday: 2,
  Thursday: 3,
  Friday: 4,
  Saturday: 5,
  Sunday: 6,
};

/** Padrão comercial (Seg–Sex) usado quando não há uma filial específica filtrada. */
export const EXPEDIENTE_PADRAO_CALENDARIO: ConfiguracaoExpedienteCalendario = {
  diasUteisSemana: new Set([0, 1, 2, 3, 4]),
  feriadosPorChave: {},
};

/** Constrói a configuração de dias úteis e feriados a partir do detalhe de uma filial. */
export function configuracaoDeFilial(
  filial: Pick<FilialDetalhe, 'expedientes' | 'datasSemExpediente'> | null,
): ConfiguracaoExpedienteCalendario {
  if (!filial) {
    return EXPEDIENTE_PADRAO_CALENDARIO;
  }
  const diasUteisSemana = new Set(filial.expedientes.map((e) => INDICE_POR_DIA_SEMANA[e.dia]));
  const feriadosPorChave: Record<string, string> = {};
  for (const d of filial.datasSemExpediente) {
    feriadosPorChave[d.data] = d.descricao;
  }
  return { diasUteisSemana, feriadosPorChave };
}

/**
 * Combina o expediente de várias filiais ativas (usado na visão "Todas as filiais"):
 * - 0 filiais → padrão Seg–Sex;
 * - 1 filial → expediente e feriados exatos daquela filial;
 * - 2+ filiais → união dos dias úteis da semana e interseção dos feriados comuns a todas.
 */
export function combinarExpedientesFiliais(
  filiais: readonly Pick<FilialDetalhe, 'expedientes' | 'datasSemExpediente'>[],
): ConfiguracaoExpedienteCalendario {
  if (filiais.length === 0) {
    return EXPEDIENTE_PADRAO_CALENDARIO;
  }
  if (filiais.length === 1) {
    return configuracaoDeFilial(filiais[0]);
  }

  const diasUteisSemana = new Set<number>();
  for (const f of filiais) {
    for (const e of f.expedientes) {
      diasUteisSemana.add(INDICE_POR_DIA_SEMANA[e.dia]);
    }
  }

  const feriadosComuns: Record<string, string> = {};
  const primeira = filiais[0];
  for (const d of primeira.datasSemExpediente) {
    const todasTem = filiais.every((f) => f.datasSemExpediente.some((x) => x.data === d.data));
    if (todasTem) {
      feriadosComuns[d.data] = d.descricao;
    }
  }

  return { diasUteisSemana, feriadosPorChave: feriadosComuns };
}

/** Classifica um dia do calendário como útil, não útil ou feriado segundo o expediente ativo. */
export function classificarDiaCalendario(
  celula: Pick<CelulaCalendario, 'chave' | 'diaSemanaIndice'>,
  config: ConfiguracaoExpedienteCalendario,
): ClassificacaoDiaCalendario {
  const feriado = config.feriadosPorChave[celula.chave] ?? null;
  if (feriado !== null) {
    return { diaUtil: false, feriado };
  }
  return {
    diaUtil: config.diasUteisSemana.has(celula.diaSemanaIndice),
    feriado: null,
  };
}

/** Chave yyyy-MM-dd na data local do navegador. */
export function chaveDataLocal(data: Date): string {
  const p = (n: number) => String(n).padStart(2, '0');
  return `${data.getFullYear()}-${p(data.getMonth() + 1)}-${p(data.getDate())}`;
}

/** Índice do dia na semana começando na segunda-feira (0 = Seg ... 6 = Dom). */
function indiceSegunda(data: Date): number {
  return (data.getDay() + 6) % 7;
}

/** Gera a grade mensal (semanas inteiras de segunda a domingo) para o mês informado (mesZero: 0..11). */
export function gerarGradeMensal(ano: number, mesZero: number, hoje = new Date()): CelulaCalendario[] {
  const chaveHoje = chaveDataLocal(hoje);
  const primeiro = new Date(ano, mesZero, 1);
  const ultimo = new Date(ano, mesZero + 1, 0);

  const inicio = new Date(primeiro);
  inicio.setDate(primeiro.getDate() - indiceSegunda(primeiro));

  const fim = new Date(ultimo);
  fim.setDate(ultimo.getDate() + (6 - indiceSegunda(ultimo)));

  const celulas: CelulaCalendario[] = [];
  const cursor = new Date(inicio);
  while (cursor <= fim) {
    const copia = new Date(cursor);
    const chave = chaveDataLocal(copia);
    celulas.push({
      chave,
      data: copia,
      dia: copia.getDate(),
      diaSemanaIndice: indiceSegunda(copia),
      doMesAtual: copia.getMonth() === mesZero,
      ehHoje: chave === chaveHoje,
    });
    cursor.setDate(cursor.getDate() + 1);
  }
  return celulas;
}

/** Gera os 7 dias (segunda a domingo) da semana que contém `referencia`. */
export function gerarGradeSemanal(referencia: Date, hoje = new Date()): CelulaCalendario[] {
  const chaveHoje = chaveDataLocal(hoje);
  const inicio = new Date(referencia.getFullYear(), referencia.getMonth(), referencia.getDate());
  inicio.setDate(inicio.getDate() - indiceSegunda(inicio));

  const celulas: CelulaCalendario[] = [];
  for (let i = 0; i < 7; i++) {
    const copia = new Date(inicio);
    copia.setDate(inicio.getDate() + i);
    const chave = chaveDataLocal(copia);
    celulas.push({
      chave,
      data: copia,
      dia: copia.getDate(),
      diaSemanaIndice: indiceSegunda(copia),
      doMesAtual: true,
      ehHoje: chave === chaveHoje,
    });
  }
  return celulas;
}

/** Agrupa tickets com prazo pela chave yyyy-MM-dd local do prazo, em ordem cronológica dentro de cada dia. */
export function agruparTicketsPorDia(tickets: readonly TicketResumo[]): Record<string, TicketResumo[]> {
  const mapa: Record<string, TicketResumo[]> = {};
  const comPrazo = tickets
    .filter((t) => t.prazo !== null)
    .slice()
    .sort((a, b) => new Date(a.prazo!).getTime() - new Date(b.prazo!).getTime());

  for (const t of comPrazo) {
    const chave = chaveDataLocal(new Date(t.prazo!));
    (mapa[chave] ??= []).push(t);
  }
  return mapa;
}
