import { Routes } from '@angular/router';
import { autenticadoGuard, senhaDefinitivaGuard, visitanteGuard } from './core/guards';

export const routes: Routes = [
  {
    path: 'entrar',
    title: 'Entrar · Gestão de Demandas',
    canActivate: [visitanteGuard],
    loadComponent: () => import('./paginas/entrar/entrar').then((m) => m.Entrar),
  },
  {
    path: 'trocar-senha',
    title: 'Trocar senha · Gestão de Demandas',
    canActivate: [autenticadoGuard],
    loadComponent: () => import('./paginas/trocar-senha/trocar-senha').then((m) => m.TrocarSenha),
  },
  {
    path: '',
    canActivate: [autenticadoGuard, senhaDefinitivaGuard],
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    children: [
      {
        path: '',
        title: 'Início · Gestão de Demandas',
        loadComponent: () => import('./paginas/inicio/inicio').then((m) => m.Inicio),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
