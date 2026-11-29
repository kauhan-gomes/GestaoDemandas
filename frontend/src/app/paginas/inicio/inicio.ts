import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { rotuloDoPapel } from '../../core/navegacao';

/** Página inicial: resumo da conta autenticada e atalhos diretos para as áreas de trabalho. */
@Component({
  selector: 'app-inicio',
  imports: [MatCardModule, MatIconModule, RouterLink],
  template: `
    @if (usuario(); as u) {
      <header class="cabecalho">
        <p class="eyebrow">{{ papel() }}</p>
        <h1 class="titulo" data-testid="saudacao">Olá, {{ u.nome }}</h1>
        <p class="subtitulo">{{ u.email }}</p>
      </header>

      <section class="atalhos" aria-label="Acesso rápido">
        <a class="atalho" routerLink="/dashboard">
          <span class="icone icone-indigo"><mat-icon aria-hidden="true">analytics</mat-icon></span>
          <div>
            <h2>Dashboard</h2>
            <p>Indicadores de status, atrasos, % no prazo, tempos de execução e impedimentos.</p>
          </div>
          <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
        </a>

        @if (u.papel === 'Funcionario') {
          <a class="atalho" routerLink="/minha-fila">
            <span class="icone icone-azul"><mat-icon aria-hidden="true">inbox</mat-icon></span>
            <div>
              <h2>Minha fila</h2>
              <p>Acompanhe seus tickets pendentes por prioridade e prazo, com ações rápidas.</p>
            </div>
            <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
          </a>
        }

        <a class="atalho" routerLink="/tickets">
          <span class="icone icone-indigo"><mat-icon aria-hidden="true">confirmation_number</mat-icon></span>
          <div>
            <h2>Tickets</h2>
            <p>
              @if (u.papel === 'Gestora') {
                Consulte e filtre demandas de todas as filiais, status, prazos e responsáveis.
              } @else {
                Pesquise e filtre todo o histórico dos seus tickets, inclusive concluídos.
              }
            </p>
          </div>
          <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
        </a>

        <a class="atalho" routerLink="/kanban">
          <span class="icone icone-azul"><mat-icon aria-hidden="true">view_kanban</mat-icon></span>
          <div>
            <h2>Kanban</h2>
            <p>Visualize o andamento por coluna e mova cartões entre os status.</p>
          </div>
          <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
        </a>

        <a class="atalho" routerLink="/calendario">
          <span class="icone icone-verde"><mat-icon aria-hidden="true">calendar_month</mat-icon></span>
          <div>
            <h2>Calendário</h2>
            <p>Acompanhe prazos por mês ou semana e consulte demandas sem prazo.</p>
          </div>
          <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
        </a>

        @if (u.papel === 'Gestora') {
          <a class="atalho" routerLink="/modelos">
            <span class="icone icone-azul"><mat-icon aria-hidden="true">event_repeat</mat-icon></span>
            <div>
              <h2>Modelos recorrentes</h2>
              <p>Automatize demandas diárias, semanais e mensais com prévia das gerações.</p>
            </div>
            <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
          </a>

          <a class="atalho" routerLink="/filiais">
            <span class="icone icone-verde"><mat-icon aria-hidden="true">store</mat-icon></span>
            <div>
              <h2>Filiais</h2>
              <p>Configure unidades, horários de expediente (incluindo sábado) e feriados.</p>
            </div>
            <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
          </a>

          <a class="atalho" routerLink="/usuarios">
            <span class="icone icone-ambar"><mat-icon aria-hidden="true">group</mat-icon></span>
            <div>
              <h2>Usuários</h2>
              <p>Cadastre funcionários, ajuste filiais, ative contas ou redefina senhas.</p>
            </div>
            <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
          </a>
        }
      </section>
    }
  `,
  styles: `
    .cabecalho {
      margin-bottom: 24px;
    }
    .eyebrow {
      margin: 0 0 4px;
      font-size: 0.78rem;
      font-weight: 600;
      letter-spacing: 0.04em;
      text-transform: uppercase;
      color: var(--acento);
    }
    .titulo {
      font-size: 1.85rem;
      font-weight: 650;
      letter-spacing: -0.025em;
      line-height: 1.15;
      margin: 0;
      color: var(--texto-primario);
    }
    .subtitulo {
      margin: 6px 0 0;
      color: var(--texto-secundario);
      font-size: 0.92rem;
    }
    .atalhos {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(300px, 1fr));
      gap: 14px;
    }
    .atalho {
      display: grid;
      grid-template-columns: auto 1fr auto;
      align-items: center;
      gap: 14px;
      padding: 18px 20px;
      border-radius: 16px;
      background: var(--superficie-cartao);
      border: 1px solid var(--borda-sutil);
      box-shadow: var(--sombra-cartao);
      text-decoration: none;
      color: inherit;
      transition:
        transform 180ms var(--ease-out),
        box-shadow 180ms var(--ease-out),
        border-color 180ms ease;

      &:active {
        transform: scale(0.985);
      }

      h2 {
        margin: 0 0 4px;
        font-size: 1rem;
        font-weight: 600;
        letter-spacing: -0.015em;
      }

      p {
        margin: 0;
        font-size: 0.85rem;
        color: var(--texto-secundario);
        line-height: 1.45;
      }
    }
    @media (hover: hover) and (pointer: fine) {
      .atalho:hover {
        transform: translateY(-2px);
        box-shadow: var(--sombra-cartao-hover);
        border-color: var(--borda-forte);

        .seta {
          transform: translateX(3px);
          color: var(--acento);
        }
      }
    }
    .icone {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 44px;
      height: 44px;
      border-radius: 12px;

      mat-icon {
        font-size: 22px;
        width: 22px;
        height: 22px;
      }
    }
    .icone-azul {
      background: rgba(0, 113, 227, 0.11);
      color: #0071e3;
    }
    .icone-indigo {
      background: rgba(88, 86, 214, 0.11);
      color: #5856d6;
    }
    .icone-verde {
      background: rgba(31, 122, 56, 0.11);
      color: #1f7a38;
    }
    .icone-ambar {
      background: rgba(217, 119, 6, 0.12);
      color: #b25000;
    }
    .seta {
      color: var(--texto-secundario);
      transition:
        transform 180ms var(--ease-out),
        color 180ms ease;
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
