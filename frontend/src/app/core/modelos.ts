/** Contratos da API (espelham os DTOs do backend). */

export type Papel = 'Gestora' | 'Funcionario';

export interface Usuario {
  id: string;
  nome: string;
  email: string;
  papel: Papel;
  filialId: string | null;
  ativo: boolean;
  deveTrocarSenha: boolean;
}

/** Resposta de login/renovação. O refresh token NUNCA vem no corpo: fica em cookie HttpOnly. */
export interface Sessao {
  tokenAcesso: string;
  tokenAcessoExpiraEm: string;
  usuario: Usuario;
}

/** ProblemDetails (RFC 9457) devolvido pela API em erros. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}
