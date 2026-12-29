import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { KuiToastService } from '@kauhan/ui';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { AuthService, REQUISICAO_DE_AUTENTICACAO, SILENCIAR_ERRO } from './auth.service';
import { mensagemDeErro } from './erros';

/** Só a própria API recebe o token (nunca domínios externos). */
function ehDaApi(req: HttpRequest<unknown>): boolean {
  return req.url.startsWith('/api/');
}

/**
 * Anexa o token de acesso às chamadas da API. Em 401, tenta UMA renovação (unificada no AuthService)
 * e refaz a requisição; se não der, encerra a sessão local e leva ao login.
 */
export const autenticacaoInterceptor: HttpInterceptorFn = (req, next) => {
  if (!ehDaApi(req) || req.context.get(REQUISICAO_DE_AUTENTICACAO)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const comToken = (token: string | null) =>
    token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

  return next(comToken(auth.token())).pipe(
    catchError((erro: unknown) => {
      if (!(erro instanceof HttpErrorResponse) || erro.status !== 401) {
        return throwError(() => erro);
      }

      return from(auth.renovar()).pipe(
        switchMap((renovou) => {
          if (renovou) {
            return next(comToken(auth.token()));
          }
          void auth.encerrarPorExpiracao();
          return throwError(() => erro);
        }),
      );
    }),
  );
};

/** Mostra um aviso amigável para erros da API, salvo quando o chamador pediu para tratar sozinho. */
export const avisoDeErroInterceptor: HttpInterceptorFn = (req, next) => {
  const avisos = inject(KuiToastService);

  return next(req).pipe(
    catchError((erro: unknown) => {
      if (
        erro instanceof HttpErrorResponse &&
        ehDaApi(req) &&
        !req.context.get(SILENCIAR_ERRO) &&
        erro.status !== 401
      ) {
        const msg = mensagemDeErro(erro.status, erro.error);
        if (erro.status === 409 || erro.status === 429) {
          avisos.warning(msg);
        } else {
          avisos.error(msg);
        }
      }
      return throwError(() => erro);
    }),
  );
};
