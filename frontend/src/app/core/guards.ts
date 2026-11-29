import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Exige sessão; sem ela, vai para o login guardando o destino. */
export const autenticadoGuard: CanActivateFn = (_rota, estado) => {
  const auth = inject(AuthService);
  return auth.autenticado() ? true : inject(Router).createUrlTree(['/entrar'], { queryParams: { retorno: estado.url } });
};

/** Com senha provisória, o usuário só acessa a troca de senha. */
export const senhaDefinitivaGuard: CanActivateFn = () => {
  const usuario = inject(AuthService).usuario();
  return usuario?.deveTrocarSenha ? inject(Router).createUrlTree(['/trocar-senha']) : true;
};

/** Telas exclusivas da gestora. A API também barra (403); isto só evita mostrar a tela. */
export const gestoraGuard: CanActivateFn = () =>
  inject(AuthService).ehGestora() ? true : inject(Router).createUrlTree(['/']);

/** Login só para quem ainda não entrou. */
export const visitanteGuard: CanActivateFn = () =>
  inject(AuthService).autenticado() ? inject(Router).createUrlTree(['/']) : true;
