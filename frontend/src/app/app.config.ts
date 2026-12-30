import { registerLocaleData } from '@angular/common';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import localePt from '@angular/common/locales/pt';
import {
  ApplicationConfig,
  inject,
  LOCALE_ID,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { AuthService } from './core/auth.service';
import { autenticacaoInterceptor, avisoDeErroInterceptor } from './core/interceptors';
import { TemaService } from './core/tema.service';

registerLocaleData(localePt);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withFetch(), withInterceptors([autenticacaoInterceptor, avisoDeErroInterceptor])),
    // Ao abrir o app: aplica o tema Corporate (@kauhan/ui claro/escuro) e restaura a sessão pelo cookie HttpOnly.
    provideAppInitializer(() => {
      inject(TemaService).inicializar();
      return inject(AuthService).restaurarSessao();
    }),
    { provide: LOCALE_ID, useValue: 'pt-BR' },
  ],
};
