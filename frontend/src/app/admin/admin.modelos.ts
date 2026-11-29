import { Papel } from '../core/modelos';

export type DiaSemana = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday';

export interface Expediente {
  dia: DiaSemana;
  inicio: string;
  fim: string;
}

export interface DataSemExpediente {
  data: string;
  descricao: string;
}

export interface FilialResumo {
  id: string;
  nome: string;
  fusoHorario: string;
  ativa: boolean;
}

export interface FilialDetalhe extends FilialResumo {
  expedientes: Expediente[];
  datasSemExpediente: DataSemExpediente[];
}

export interface NovaFilial {
  nome: string;
  fusoHorario: string | null;
  expedientes: Expediente[];
}

export interface NovoUsuario {
  nome: string;
  email: string;
  papel: Papel;
  filialId: string | null;
  senhaInicial: string;
}

export interface AlteracaoUsuario {
  nome: string;
  filialId: string | null;
}

export const DIAS_SEMANA: readonly DiaSemana[] = [
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
  'Sunday',
];

export const ROTULO_DIA: Record<DiaSemana, string> = {
  Monday: 'Segunda-feira',
  Tuesday: 'Terça-feira',
  Wednesday: 'Quarta-feira',
  Thursday: 'Quinta-feira',
  Friday: 'Sexta-feira',
  Saturday: 'Sábado',
  Sunday: 'Domingo',
};

export const ROTULO_DIA_CURTO: Record<DiaSemana, string> = {
  Monday: 'Seg',
  Tuesday: 'Ter',
  Wednesday: 'Qua',
  Thursday: 'Qui',
  Friday: 'Sex',
  Saturday: 'Sáb',
  Sunday: 'Dom',
};

export const FUSOS_COMUNS: readonly { id: string; rotulo: string }[] = [
  { id: 'America/Sao_Paulo', rotulo: 'Brasília / São Paulo (UTC-3)' },
  { id: 'America/Manaus', rotulo: 'Manaus / Amazonas (UTC-4)' },
  { id: 'America/Cuiaba', rotulo: 'Cuiabá / Mato Grosso (UTC-4)' },
  { id: 'America/Rio_Branco', rotulo: 'Rio Branco / Acre (UTC-5)' },
  { id: 'America/Noronha', rotulo: 'Fernando de Noronha (UTC-2)' },
];
