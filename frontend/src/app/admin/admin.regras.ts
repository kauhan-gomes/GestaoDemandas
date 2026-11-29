import { DIAS_SEMANA, DiaSemana, Expediente, ROTULO_DIA_CURTO } from './admin.modelos';

export interface LinhaExpediente {
  dia: DiaSemana;
  ativo: boolean;
  inicio: string;
  fim: string;
}

/** Reduz "08:00:00" para "08:00" (formato esperado pelo <input type="time">). */
export function normalizarHora(hora: string): string {
  const limpa = hora.trim();
  return limpa.length >= 5 ? limpa.slice(0, 5) : limpa;
}

/** Expediente padrão brasileiro: seg–sex 08:00–18:00, opcionalmente com sábado 08:00–12:00. */
export function gradeExpedientePadrao(comSabado = false): LinhaExpediente[] {
  return DIAS_SEMANA.map((dia) => {
    if (dia === 'Saturday') {
      return { dia, ativo: comSabado, inicio: '08:00', fim: '12:00' };
    }
    if (dia === 'Sunday') {
      return { dia, ativo: false, inicio: '08:00', fim: '12:00' };
    }
    return { dia, ativo: true, inicio: '08:00', fim: '18:00' };
  });
}

/** Converte os expedientes vindos da API na grade completa dos 7 dias da semana. */
export function expedientesParaGrade(expedientes: readonly Expediente[]): LinhaExpediente[] {
  const mapa = new Map<DiaSemana, Expediente>();
  for (const exp of expedientes) {
    mapa.set(exp.dia, exp);
  }
  return DIAS_SEMANA.map((dia) => {
    const encontrado = mapa.get(dia);
    if (encontrado) {
      return { dia, ativo: true, inicio: normalizarHora(encontrado.inicio), fim: normalizarHora(encontrado.fim) };
    }
    const padraoFim = dia === 'Saturday' || dia === 'Sunday' ? '12:00' : '18:00';
    return { dia, ativo: false, inicio: '08:00', fim: padraoFim };
  });
}

/** Extrai apenas os dias ativos para envio à API. */
export function gradeParaExpedientes(grade: readonly LinhaExpediente[]): Expediente[] {
  return grade
    .filter((l) => l.ativo)
    .map((l) => ({
      dia: l.dia,
      inicio: normalizarHora(l.inicio),
      fim: normalizarHora(l.fim),
    }));
}

/** Valida a grade antes de enviar: pelo menos 1 dia ativo e início < fim em cada dia ativo. */
export function validarGradeExpediente(grade: readonly LinhaExpediente[]): string | null {
  const ativos = grade.filter((l) => l.ativo);
  if (ativos.length === 0) {
    return 'Selecione pelo menos um dia de expediente.';
  }
  for (const linha of ativos) {
    if (!/^\d{2}:\d{2}$/.test(linha.inicio) || !/^\d{2}:\d{2}$/.test(linha.fim)) {
      return `Informe horários válidos para ${ROTULO_DIA_CURTO[linha.dia]}.`;
    }
    if (linha.inicio >= linha.fim) {
      return `O horário de término deve ser maior que o de início em ${ROTULO_DIA_CURTO[linha.dia]}.`;
    }
  }
  return null;
}

/** Resumo legível para cartões/listas (ex.: "Seg, Ter, Qua, Qui, Sex, Sáb"). */
export function resumirExpediente(expedientes: readonly Expediente[]): string {
  const ativos = DIAS_SEMANA.filter((d) => expedientes.some((e) => e.dia === d));
  if (ativos.length === 0) {
    return 'Sem expediente';
  }
  return ativos.map((d) => ROTULO_DIA_CURTO[d]).join(', ');
}
