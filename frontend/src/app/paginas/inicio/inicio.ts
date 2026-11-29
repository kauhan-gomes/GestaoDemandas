import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { AuthService } from '../../core/auth.service';
import { rotuloDoPapel } from '../../core/navegacao';

/** Página inicial: dados reais do usuário logado (as telas de trabalho chegam nas próximas etapas). */
@Component({
  selector: 'app-inicio',
  imports: [MatCardModule],
  template: `
    @if (usuario(); as u) {
      <h1 class="titulo" data-testid="saudacao">Olá, {{ u.nome }}</h1>
      <mat-card appearance="outlined">
        <mat-card-content>
          <dl>
            <dt>Perfil</dt>
            <dd>{{ papel() }}</dd>
            <dt>E-mail</dt>
            <dd>{{ u.email }}</dd>
          </dl>
        </mat-card-content>
      </mat-card>
    }
  `,
  styles: `
    .titulo {
      font: var(--mat-sys-headline-small);
      margin: 0 0 16px;
    }
    dl {
      display: grid;
      grid-template-columns: max-content 1fr;
      gap: 8px 24px;
      margin: 0;
    }
    dt {
      color: var(--mat-sys-on-surface-variant);
    }
    dd {
      margin: 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Inicio {
  readonly usuario = inject(AuthService).usuario;
  readonly papel = computed(() => {
    const u = this.usuario();
    return u ? rotuloDoPapel(u.papel) : '';
  });
}
