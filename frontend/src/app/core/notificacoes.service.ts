import { HttpClient, HttpContext } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService, SILENCIAR_ERRO } from './auth.service';
import { formatarSeloNaoLidas, Notificacao, ResumoNotificacoes } from './notificacoes.regras';

/** Estado reativo da central de notificações (sininho da barra superior). */
@Injectable({ providedIn: 'root' })
export class NotificacoesService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  readonly naoLidas = signal(0);
  readonly itens = signal<Notificacao[]>([]);
  readonly carregando = signal(false);
  readonly selo = computed(() => formatarSeloNaoLidas(this.naoLidas()));

  private temporizador: ReturnType<typeof setInterval> | null = null;

  iniciarMonitoramento(): void {
    this.pararMonitoramento();
    void this.atualizar();
    this.temporizador = setInterval(() => {
      if (this.auth.autenticado()) {
        void this.atualizar();
      }
    }, 45_000);
  }

  pararMonitoramento(): void {
    if (this.temporizador !== null) {
      clearInterval(this.temporizador);
      this.temporizador = null;
    }
  }

  async atualizar(): Promise<void> {
    if (!this.auth.autenticado() || this.auth.usuario()?.deveTrocarSenha) {
      this.limpar();
      return;
    }

    this.carregando.set(true);
    try {
      const context = new HttpContext().set(SILENCIAR_ERRO, true);
      const resumo = await firstValueFrom(this.http.get<ResumoNotificacoes>('/api/notificacoes', { context }));
      this.naoLidas.set(resumo.naoLidas);
      this.itens.set(resumo.itens);
    } catch {
      // Silencioso em verificações de segundo plano.
    } finally {
      this.carregando.set(false);
    }
  }

  async marcarComoLida(id: string): Promise<void> {
    const alvo = this.itens().find((n) => n.id === id);
    if (!alvo || alvo.lidaEm) return;

    const agoraIso = new Date().toISOString();
    this.itens.update((lista) => lista.map((n) => (n.id === id ? { ...n, lidaEm: agoraIso } : n)));
    this.naoLidas.update((atual) => Math.max(0, atual - 1));

    try {
      const context = new HttpContext().set(SILENCIAR_ERRO, true);
      await firstValueFrom(this.http.post<void>(`/api/notificacoes/${encodeURIComponent(id)}/ler`, {}, { context }));
    } catch {
      void this.atualizar();
    }
  }

  async marcarTodasComoLidas(): Promise<void> {
    if (this.naoLidas() === 0) return;

    const agoraIso = new Date().toISOString();
    this.itens.update((lista) => lista.map((n) => (n.lidaEm ? n : { ...n, lidaEm: agoraIso })));
    this.naoLidas.set(0);

    try {
      await firstValueFrom(this.http.post<void>('/api/notificacoes/ler-todas', {}));
    } catch {
      void this.atualizar();
    }
  }

  limpar(): void {
    this.naoLidas.set(0);
    this.itens.set([]);
  }
}
