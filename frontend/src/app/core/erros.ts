import { ProblemDetails } from './modelos';

/**
 * Converte uma resposta de erro da API em mensagem para o usuário.
 * Usa o "detail" da API quando existe (mensagens de regra de negócio são seguras para exibir)
 * e textos fixos para os demais casos, sem expor detalhes técnicos.
 */
export function mensagemDeErro(status: number, corpo: unknown): string {
  const problema = ehProblemDetails(corpo) ? corpo : undefined;

  switch (status) {
    case 0:
      return 'Não foi possível falar com o servidor. Verifique sua conexão e tente novamente.';
    case 400:
      return primeiroErroDeCampo(problema) ?? problema?.detail ?? 'Há dados inválidos. Revise e tente novamente.';
    case 401:
      return problema?.detail ?? 'Sua sessão expirou. Entre novamente.';
    case 403:
      return 'Você não tem permissão para esta ação.';
    case 404:
      return problema?.detail ?? 'Registro não encontrado.';
    case 409:
      return 'Este registro foi alterado por outra pessoa. Recarregue a página e tente novamente.';
    case 422:
      return problema?.detail ?? 'A ação não é permitida no estado atual.';
    case 429:
      return 'Muitas tentativas em pouco tempo. Aguarde um minuto e tente novamente.';
    default:
      return status >= 500
        ? 'Ocorreu um erro inesperado no servidor. Tente novamente em instantes.'
        : 'Não foi possível concluir a ação.';
  }
}

/** Erros por campo de um 400 (ValidationProblemDetails), com chaves normalizadas para camelCase. */
export function errosPorCampo(corpo: unknown): Record<string, string[]> {
  if (!ehProblemDetails(corpo) || !corpo.errors) {
    return {};
  }

  return Object.fromEntries(
    Object.entries(corpo.errors).map(([campo, mensagens]) => [campo.charAt(0).toLowerCase() + campo.slice(1), mensagens]),
  );
}

function primeiroErroDeCampo(problema: ProblemDetails | undefined): string | undefined {
  const primeiro = problema?.errors ? Object.values(problema.errors).find((m) => m.length > 0) : undefined;
  return primeiro?.[0];
}

function ehProblemDetails(valor: unknown): valor is ProblemDetails {
  return typeof valor === 'object' && valor !== null && ('title' in valor || 'detail' in valor || 'errors' in valor);
}
