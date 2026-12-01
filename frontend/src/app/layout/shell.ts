import { BreakpointObserver, Breakpoints } from '@angular/cdk/layout';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { itensPara, rotuloDoPapel } from '../core/navegacao';
import { TemaService } from '../core/tema.service';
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
    MatIconModule,
    MatButtonModule,
    Marca,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Shell {
  private readonly auth = inject(AuthService);
  private readonly tema = inject(TemaService);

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

  sair(): Promise<void> {
    return this.auth.sair();
  }
}
