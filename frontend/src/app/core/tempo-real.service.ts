import { inject, Injectable, signal } from '@angular/core';
import type { HubConnection } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { AuthService } from './auth.service';
import { NotificacoesService } from './notificacoes.service';

export interface EventoTicketTempoReal {
  ticketId: string;
}

/**
 * Conexão SignalR sob demanda (carregada em chunk lazy para não pesar na tela de login).
 * Notifica telas abertas (Kanban, Minha Fila, Lista, Calendário, Dashboard, Detalhe e Sininho) em tempo real.
 */
@Injectable({ providedIn: 'root' })
export class TempoRealService {
  private readonly auth = inject(AuthService);
  private readonly notificacoes = inject(NotificacoesService);

  private conexao: HubConnection | null = null;
  private iniciando = false;

  private readonly ticketsSubject = new Subject<EventoTicketTempoReal>();
  readonly ticketsAlterados$ = this.ticketsSubject.asObservable();
  readonly conectado = signal(false);

  async iniciar(): Promise<void> {
    if (this.conexao || this.iniciando || !this.auth.autenticado() || this.auth.usuario()?.deveTrocarSenha) {
      return;
    }

    this.iniciando = true;
    try {
      const { HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr');
      if (!this.auth.autenticado()) {
        return;
      }

      const hub = new HubConnectionBuilder()
        .withUrl('/hubs/demandas', {
          accessTokenFactory: async () => {
            const atual = this.auth.token();
            if (atual) return atual;
            const renovou = await this.auth.renovar();
            return renovou ? (this.auth.token() ?? '') : '';
          },
        })
        .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
        .configureLogging(LogLevel.None)
        .build();

      hub.on('ticketAlterado', (payload: EventoTicketTempoReal) => {
        if (payload?.ticketId) {
          this.ticketsSubject.next(payload);
        }
      });

      hub.on('notificacoesAtualizadas', () => {
        void this.notificacoes.atualizar();
      });

      hub.onreconnected(() => {
        this.conectado.set(true);
        void this.notificacoes.atualizar();
        this.ticketsSubject.next({ ticketId: '*' });
      });

      hub.onreconnecting(() => this.conectado.set(false));
      hub.onclose(() => this.conectado.set(false));

      await hub.start();
      this.conexao = hub;
      this.conectado.set(true);
    } catch {
      this.conectado.set(false);
    } finally {
      this.iniciando = false;
    }
  }

  async parar(): Promise<void> {
    const atual = this.conexao;
    this.conexao = null;
    this.conectado.set(false);
    if (atual) {
      try {
        await atual.stop();
      } catch {
        // Ignora erro ao encerrar sessão.
      }
    }
  }
}
