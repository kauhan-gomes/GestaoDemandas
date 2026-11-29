import { Routes } from '@angular/router';
import { autenticadoGuard, gestoraGuard, senhaDefinitivaGuard, visitanteGuard } from './core/guards';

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
        path: 'dashboard',
        title: 'Dashboard · Gestão de Demandas',
        loadComponent: () => import('./paginas/dashboard/dashboard').then((m) => m.Dashboard),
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
      {
        path: 'kanban',
        title: 'Kanban · Gestão de Demandas',
        loadComponent: () => import('./paginas/kanban/kanban').then((m) => m.Kanban),
      },
      {
        path: 'calendario',
        title: 'Calendário · Gestão de Demandas',
        loadComponent: () => import('./paginas/calendario/calendario').then((m) => m.Calendario),
      },
      {
        path: 'modelos',
        title: 'Modelos recorrentes · Gestão de Demandas',
        canActivate: [gestoraGuard],
        loadComponent: () => import('./paginas/modelos-recorrentes/modelos-recorrentes').then((m) => m.ModelosRecorrentes),
      },
      {
        path: 'filiais',
        title: 'Filiais · Gestão de Demandas',
        canActivate: [gestoraGuard],
        loadComponent: () => import('./paginas/filiais/filiais').then((m) => m.Filiais),
      },
      {
        path: 'usuarios',
        title: 'Usuários · Gestão de Demandas',
        canActivate: [gestoraGuard],
        loadComponent: () => import('./paginas/usuarios/usuarios').then((m) => m.Usuarios),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
