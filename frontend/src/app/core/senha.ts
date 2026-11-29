import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** Mesma política do backend (Identity): ao menos 10 caracteres, com maiúscula, minúscula e número. */
export const TAMANHO_MINIMO_SENHA = 10;

export interface ProblemaSenha {
  chave: 'tamanho' | 'maiuscula' | 'minuscula' | 'numero';
  mensagem: string;
}

export function problemasDaSenha(senha: string): ProblemaSenha[] {
  const problemas: ProblemaSenha[] = [];
  if (senha.length < TAMANHO_MINIMO_SENHA) {
    problemas.push({ chave: 'tamanho', mensagem: `Ao menos ${TAMANHO_MINIMO_SENHA} caracteres` });
  }
  if (!/[A-Z]/.test(senha)) {
    problemas.push({ chave: 'maiuscula', mensagem: 'Uma letra maiúscula' });
  }
  if (!/[a-z]/.test(senha)) {
    problemas.push({ chave: 'minuscula', mensagem: 'Uma letra minúscula' });
  }
  if (!/\d/.test(senha)) {
    problemas.push({ chave: 'numero', mensagem: 'Um número' });
  }
  return problemas;
}

/** Lista completa de requisitos da política de senha (derivada da mesma regra). */
export const REQUISITOS_SENHA: readonly ProblemaSenha[] = problemasDaSenha('');

/** Validador de formulário com a política de senha (a API valida de novo; isto é só para orientar o usuário). */
export const senhaForte: ValidatorFn = (controle: AbstractControl): ValidationErrors | null => {
  const problemas = problemasDaSenha(String(controle.value ?? ''));
  return problemas.length === 0 ? null : { senhaFraca: problemas };
};

/** Validador de grupo: o campo de confirmação precisa ser igual ao da nova senha. */
export function camposIguais(campo: string, confirmacao: string): ValidatorFn {
  return (grupo: AbstractControl): ValidationErrors | null => {
    const a = grupo.get(campo)?.value;
    const b = grupo.get(confirmacao)?.value;
    return a && b && a !== b ? { naoConferem: true } : null;
  };
}
