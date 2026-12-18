import { BreakpointObserver, Breakpoints } from '@angular/cdk/layout';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { itensPara, rotuloDoPapel } from '../core/navegacao';
import { ICONE_NOTIFICACAO, Notificacao, tempoRelativoCurto } from '../core/notificacoes.regras';
import { NotificacoesService } from '../core/notificacoes.service';
import { TemaService } from '../core/tema.service';
import { TempoRealService } from '../core/tempo-real.service';
import { Marca } from './marca';

/** Estrutura das telas autenticadas: barra superior fixa + menu lateral filtrado pelo papel. */
@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatSidenavModule,
    MatToolbarModule,
    MatTooltipModule,
    MatListModule,
    MatMenuModule,
    MatIconModule,
    MatButtonModule,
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
  readonly iconeNotificacao = ICONE_NOTIFICACAO;
  readonly tempoRelativo = tempoRelativoCurto;

  readonly usuario = this.auth.usuario;
  readonly escuro = this.tema.escuro;
  readonly itens = computed(() => {
    const usuario = this.usuario();
    return usuario ? itensPara(usuario.papel) : [];
  });
  readonly papel = computed(() => {
    const usuario = this.usuario();
    return usuario ? rotuloDoPapel(usuario.papel) : '';
  });

  readonly telaPequena = toSignal(
    inject(BreakpointObserver)
      .observe([Breakpoints.XSmall, Breakpoints.Small])
      .pipe(map((r) => r.matches)),
    { initialValue: false },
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

  abrirMenuNotificacoes(): void {
    void this.centralNotificacoes.atualizar();
  }

  async abrirNotificacao(n: Notificacao): Promise<void> {
    await this.centralNotificacoes.marcarComoLida(n.id);
    if (n.ticketId) {
      await this.router.navigate(['/tickets', n.ticketId]);
    }
  }

  marcarTodasLidas(evento: Event): void {
    evento.stopPropagation();
    void this.centralNotificacoes.marcarTodasComoLidas();
  }

  sair(): Promise<void> {
    this.centralNotificacoes.pararMonitoramento();
    this.centralNotificacoes.limpar();
    void this.tempoReal.parar();
    return this.auth.sair();
  }
}
