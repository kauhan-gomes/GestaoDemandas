import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {
  KuiAppShell,
  KuiIcon,
  KuiIconButton,
  KuiNotificationItem,
  KuiNotificationPopover,
  KuiSidebar,
  KuiTopNav,
} from '@kauhan/ui';
import { AuthService } from '../core/auth.service';
import { itensPara, rotuloDoPapel } from '../core/navegacao';
import { tempoRelativoCurto } from '../core/notificacoes.regras';
import { NotificacoesService } from '../core/notificacoes.service';
import { TemaService } from '../core/tema.service';
import { TempoRealService } from '../core/tempo-real.service';
import { Marca } from './marca';

/** Estrutura das telas autenticadas usando KuiAppShell + KuiSidebar + KuiTopNav + KuiNotificationPopover (@kauhan/ui). */
@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    KuiAppShell,
    KuiSidebar,
    KuiTopNav,
    KuiIcon,
    KuiIconButton,
    KuiNotificationPopover,
    Marca,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Shell implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly tema = inject(TemaService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly tempoReal = inject(TempoRealService);
  readonly centralNotificacoes = inject(NotificacoesService);

  readonly usuario = this.auth.usuario;
  readonly escuro = this.tema.escuro;
  readonly menuMobileAberto = signal(false);
  readonly barraRecolhida = signal(false);
  readonly notificacoesAbertas = signal(false);

  readonly itens = computed(() => {
    const usuario = this.usuario();
    return usuario ? itensPara(usuario.papel) : [];
  });
  readonly papel = computed(() => {
    const usuario = this.usuario();
    return usuario ? rotuloDoPapel(usuario.papel) : '';
  });

  readonly itensPopover = computed<readonly KuiNotificationItem[]>(() =>
    this.centralNotificacoes.itens().map((n) => ({
      id: n.id,
      title: n.titulo,
      message: n.mensagem,
      time: tempoRelativoCurto(n.criadaEm),
      unread: !n.lidaEm,
    })),
  );

  alternarTema(): void {
    this.tema.alternar();
  }

  ngOnInit(): void {
    this.centralNotificacoes.iniciarMonitoramento();
    void this.tempoReal.iniciar();
    this.destroyRef.onDestroy(() => {
      this.centralNotificacoes.pararMonitoramento();
      void this.tempoReal.parar();
    });
  }

  aoAlternarNotificacoes(aberto: boolean): void {
    if (aberto) {
      void this.centralNotificacoes.atualizar();
    }
  }

  async abrirNotificacaoPopover(item: KuiNotificationItem): Promise<void> {
    const original = this.centralNotificacoes.itens().find((n) => n.id === item.id);
    await this.centralNotificacoes.marcarComoLida(item.id);
    this.notificacoesAbertas.set(false);
    if (original?.ticketId) {
      await this.router.navigate(['/tickets', original.ticketId]);
    }
  }

  marcarTodasLidas(): void {
    void this.centralNotificacoes.marcarTodasComoLidas();
  }

  fecharMenuMobile(): void {
    if (this.menuMobileAberto()) {
      this.menuMobileAberto.set(false);
    }
  }

  sair(): Promise<void> {
    this.centralNotificacoes.pararMonitoramento();
    this.centralNotificacoes.limpar();
    void this.tempoReal.parar();
    return this.auth.sair();
  }
}
