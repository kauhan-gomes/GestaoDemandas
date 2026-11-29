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
      {
        path: 'minha-fila',
        title: 'Minha fila · Gestão de Demandas',
        loadComponent: () => import('./paginas/minha-fila/minha-fila').then((m) => m.MinhaFila),
      },
      {
        path: 'tickets',
        title: 'Tickets · Gestão de Demandas',
        loadComponent: () => import('./paginas/tickets-lista/tickets-lista').then((m) => m.TicketsLista),
      },
      {
        path: 'tickets/:id',
        title: 'Ticket · Gestão de Demandas',
        loadComponent: () => import('./paginas/ticket-detalhe/ticket-detalhe').then((m) => m.TicketDetalhe),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
