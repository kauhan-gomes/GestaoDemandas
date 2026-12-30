import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { KuiBadge, KuiCard, KuiGrid, KuiIcon } from '@kauhan/ui';
import { AuthService } from '../../core/auth.service';
import { rotuloDoPapel } from '../../core/navegacao';

/** Página inicial: resumo da conta autenticada e atalhos diretos para as áreas de trabalho (@kauhan/ui). */
@Component({
  selector: 'app-inicio',
  imports: [RouterLink, KuiBadge, KuiCard, KuiGrid, KuiIcon],
  template: `
    @if (usuario(); as u) {
      <header class="cabecalho-inicio">
        <kui-badge tone="primary" size="sm">{{ papel() }}</kui-badge>
        <h1 class="titulo" data-testid="saudacao">Olá, {{ u.nome }}</h1>
        <p class="subtitulo">{{ u.email }}</p>
      </header>

      <section aria-label="Acesso rápido">
        <kui-grid autoFitMinWidth="290px" gap="md">
          <a class="link-atalho" routerLink="/dashboard">
            <kui-card variant="elevated" padding="md" interactive>
              <div class="atalho-corpo">
                <span class="icone icone-primario" aria-hidden="true"><kui-icon name="dashboard" [size]="20" /></span>
                <div>
                  <h2>Dashboard</h2>
                  <p>Indicadores de status, atrasos, % no prazo, tempos de execução e impedimentos.</p>
                </div>
                <span class="seta" aria-hidden="true"><kui-icon name="chevron-right" [size]="18" /></span>
              </div>
            </kui-card>
          </a>

          @if (u.papel === 'Funcionario') {
            <a class="link-atalho" routerLink="/minha-fila">
              <kui-card variant="elevated" padding="md" interactive>
                <div class="atalho-corpo">
                  <span class="icone icone-info" aria-hidden="true"><kui-icon name="inbox" [size]="20" /></span>
                  <div>
                    <h2>Minha fila</h2>
                    <p>Acompanhe seus tickets pendentes por prioridade e prazo, com ações rápidas.</p>
                  </div>
                  <span class="seta" aria-hidden="true"><kui-icon name="chevron-right" [size]="18" /></span>
                </div>
              </kui-card>
            </a>
          }

          <a class="link-atalho" routerLink="/tickets">
            <kui-card variant="elevated" padding="md" interactive>
              <div class="atalho-corpo">
                <span class="icone icone-primario" aria-hidden="true"><kui-icon name="ticket" [size]="20" /></span>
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
                <span class="seta" aria-hidden="true"><kui-icon name="chevron-right" [size]="18" /></span>
              </div>
            </kui-card>
          </a>

          <a class="link-atalho" routerLink="/kanban">
            <kui-card variant="elevated" padding="md" interactive>
              <div class="atalho-corpo">
                <span class="icone icone-info" aria-hidden="true"><kui-icon name="kanban" [size]="20" /></span>
                <div>
                  <h2>Kanban</h2>
                  <p>Visualize o andamento por coluna e mova cartões entre os status.</p>
                </div>
                <span class="seta" aria-hidden="true"><kui-icon name="chevron-right" [size]="18" /></span>
              </div>
            </kui-card>
          </a>

          <a class="link-atalho" routerLink="/calendario">
            <kui-card variant="elevated" padding="md" interactive>
              <div class="atalho-corpo">
                <span class="icone icone-sucesso" aria-hidden="true"><kui-icon name="calendar" [size]="20" /></span>
                <div>
                  <h2>Calendário</h2>
                  <p>Acompanhe prazos por mês ou semana e consulte demandas sem prazo.</p>
                </div>
                <span class="seta" aria-hidden="true"><kui-icon name="chevron-right" [size]="18" /></span>
              </div>
            </kui-card>
          </a>

          @if (u.papel === 'Gestora') {
            <a class="link-atalho" routerLink="/modelos">
              <kui-card variant="elevated" padding="md" interactive>
                <div class="atalho-corpo">
                  <span class="icone icone-info" aria-hidden="true"><kui-icon name="repeat" [size]="20" /></span>
                  <div>
                    <h2>Modelos recorrentes</h2>
                    <p>Automatize demandas diárias, semanais e mensais com prévia das gerações.</p>
                  </div>
                  <span class="seta" aria-hidden="true"><kui-icon name="chevron-right" [size]="18" /></span>
                </div>
              </kui-card>
            </a>

            <a class="link-atalho" routerLink="/filiais">
              <kui-card variant="elevated" padding="md" interactive>
                <div class="atalho-corpo">
                  <span class="icone icone-sucesso" aria-hidden="true"><kui-icon name="building" [size]="20" /></span>
                  <div>
                    <h2>Filiais</h2>
                    <p>Configure unidades, horários de expediente (incluindo sábado) e feriados.</p>
                  </div>
                  <span class="seta" aria-hidden="true"><kui-icon name="chevron-right" [size]="18" /></span>
                </div>
              </kui-card>
            </a>

            <a class="link-atalho" routerLink="/usuarios">
              <kui-card variant="elevated" padding="md" interactive>
                <div class="atalho-corpo">
                  <span class="icone icone-aviso" aria-hidden="true"><kui-icon name="users" [size]="20" /></span>
                  <div>
                    <h2>Usuários</h2>
                    <p>Cadastre funcionários, ajuste filiais, ative contas ou redefina senhas.</p>
                  </div>
                  <span class="seta" aria-hidden="true"><kui-icon name="chevron-right" [size]="18" /></span>
                </div>
              </kui-card>
            </a>
          }
        </kui-grid>
      </section>
    }
  `,
  styles: `
    .cabecalho-inicio {
      margin-bottom: 24px;
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: 6px;
    }

    .link-atalho {
      text-decoration: none;
      color: inherit;
      display: block;
    }

    .atalho-corpo {
      display: grid;
      grid-template-columns: auto 1fr auto;
      align-items: center;
      gap: 14px;

      h2 {
        margin: 0 0 4px;
        font-size: 1rem;
        font-weight: 600;
        letter-spacing: -0.015em;
        color: var(--kui-text-primary);
      }

      p {
        margin: 0;
        font-size: 0.85rem;
        color: var(--kui-text-secondary);
        line-height: 1.45;
      }
    }

    .icone {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 44px;
      height: 44px;
      border-radius: 12px;
      font-size: 1.25rem;
      font-weight: 600;
    }

    .icone-primario {
      background: var(--kui-primary-soft);
      color: var(--kui-primary-text);
    }

    .icone-info {
      background: var(--kui-info-soft);
      color: var(--kui-info-text);
    }

    .icone-sucesso {
      background: var(--kui-success-soft);
      color: var(--kui-success-text);
    }

    .icone-aviso {
      background: var(--kui-warning-soft);
      color: var(--kui-warning-text);
    }

    .seta {
      font-size: 1.35rem;
      color: var(--kui-text-secondary);
      transition:
        transform 180ms var(--kui-ease-out),
        color 180ms ease;
    }

    @media (hover: hover) and (pointer: fine) {
      .link-atalho:hover .seta {
        transform: translateX(3px);
        color: var(--kui-primary-text);
      }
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
