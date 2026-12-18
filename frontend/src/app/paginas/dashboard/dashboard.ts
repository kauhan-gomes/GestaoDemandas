import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { debounceTime } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { Usuario } from '../../core/modelos';
import { TempoRealService } from '../../core/tempo-real.service';
import { DashboardResumo } from '../../dashboard/dashboard.modelos';
import {
  calcularPercentualBarra,
  calcularSegmentosDonut,
  formatarDuracaoMinutos,
  intervaloUltimosDias,
} from '../../dashboard/dashboard.regras';
import { DashboardService } from '../../dashboard/dashboard.service';
import { FilialResumo, TicketsService } from '../../tickets/tickets.service';

type AtalhoPeriodo = '7d' | '30d' | 'tudo' | 'personalizado';

/** Painel de indicadores operacionais: status, atrasos, % no prazo, tempo corrido x útil líquido e quebras. */
@Component({
  selector: 'app-dashboard',
  imports: [
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
  ],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dashboard implements OnInit {
  private readonly dashboardApi = inject(DashboardService);
  private readonly ticketsApi = inject(TicketsService);
  private readonly auth = inject(AuthService);
  private readonly tempoReal = inject(TempoRealService);
  private readonly destroyRef = inject(DestroyRef);

  readonly ehGestora = this.auth.ehGestora;
  readonly formatarDuracao = formatarDuracaoMinutos;
  readonly percentualBarra = calcularPercentualBarra;

  readonly resumo = signal<DashboardResumo | null>(null);
  readonly filiais = signal<FilialResumo[]>([]);
  readonly funcionarios = signal<Usuario[]>([]);
  readonly carregando = signal(false);

  readonly atalho = signal<AtalhoPeriodo>('tudo');
  readonly de = signal<string | null>(null);
  readonly ate = signal<string | null>(null);
  readonly filialId = signal<string | null>(null);
  readonly responsavelId = signal<string | null>(null);

  readonly segmentosDonut = computed(() => {
    const r = this.resumo();
    return r ? calcularSegmentosDonut(r) : [];
  });

  readonly maxMotivo = computed(() => {
    const lista = this.resumo()?.topMotivosImpedimento ?? [];
    return lista.length > 0 ? lista[0].quantidade : 0;
  });

  private chamada = 0;

  ngOnInit(): void {
    if (this.ehGestora()) {
      void this.carregarOpcoes();
    }
    void this.carregar();
    this.tempoReal.ticketsAlterados$
      .pipe(debounceTime(450), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        void this.carregar();
      });
  }

  aplicarAtalho(tipo: '7d' | '30d' | 'tudo'): void {
    this.atalho.set(tipo);
    if (tipo === 'tudo') {
      this.de.set(null);
      this.ate.set(null);
    } else {
      const intervalo = intervaloUltimosDias(tipo === '7d' ? 7 : 30);
      this.de.set(intervalo.de);
      this.ate.set(intervalo.ate);
    }
    void this.carregar();
  }

  mudarDe(valor: string): void {
    this.atalho.set('personalizado');
    this.de.set(valor || null);
    void this.carregar();
  }

  mudarAte(valor: string): void {
    this.atalho.set('personalizado');
    this.ate.set(valor || null);
    void this.carregar();
  }

  mudarFilial(id: string | null): void {
    this.filialId.set(id);
    void this.carregar();
  }

  mudarResponsavel(id: string | null): void {
    this.responsavelId.set(id);
    void this.carregar();
  }

  async carregar(): Promise<void> {
    const seq = ++this.chamada;
    this.carregando.set(true);
    try {
      const dados = await this.dashboardApi.obter({
        de: this.de(),
        ate: this.ate(),
        filialId: this.filialId(),
        responsavelId: this.responsavelId(),
      });
      if (seq === this.chamada) {
        this.resumo.set(dados);
      }
    } finally {
      if (seq === this.chamada) {
        this.carregando.set(false);
      }
    }
  }

  private async carregarOpcoes(): Promise<void> {
    try {
      const [filiais, usuarios] = await Promise.all([this.ticketsApi.listarFiliais(), this.ticketsApi.listarUsuarios()]);
      this.filiais.set(filiais);
      this.funcionarios.set(usuarios.filter((u) => u.papel === 'Funcionario'));
    } catch {
      // Filtros auxiliares são opcionais.
    }
  }
}
