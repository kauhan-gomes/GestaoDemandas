import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { debounceTime } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { baixarCsv, gerarCsv } from '../../core/exportacao';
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
import { hojeIsoLocal } from '../../modelos/modelos.regras';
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
  private readonly avisos = inject(MatSnackBar);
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

  imprimir(): void {
    window.print();
  }

  exportarCsv(): void {
    const r = this.resumo();
    if (!r) return;

    const linhas: (string | number | null | undefined)[][] = [
      ['Total de tickets', r.total],
      ['Abertos', r.abertos],
      ['Em andamento', r.emAndamento],
      ['Em impedimento', r.emImpedimento],
      ['Concluídos', r.concluidos],
      ['Cancelados', r.cancelados],
      ['Atrasados', r.atrasados],
      ['Entregas no prazo (%)', r.percentualNoPrazo !== null ? `${r.percentualNoPrazo}%` : '—'],
      ['Tempo médio estimado', this.formatarDuracao(r.tempoMedioEstimadoMinutos ?? null)],
      ['Carga estimada total', this.formatarDuracao(r.tempoEstimadoTotalMinutos ?? null)],
      ['Tempo médio corrido', this.formatarDuracao(r.tempoMedioCorridoMinutos)],
      ['Tempo útil líquido', this.formatarDuracao(r.tempoMedioUtilLiquidoMinutos)],
    ];

    if (r.topMotivosImpedimento.length > 0) {
      linhas.push([], ['Principais motivos de impedimento', 'Ocorrências']);
      for (const m of r.topMotivosImpedimento) {
        linhas.push([m.motivo, m.quantidade]);
      }
    }

    if (this.ehGestora() && r.porFilial.length > 0) {
      linhas.push([], ['Filial', 'Total', 'Concluídos', 'Em andamento', 'Atrasados', 'Em impedimento', 'Estimado pendente (min)']);
      for (const g of r.porFilial) {
        linhas.push([g.nome, g.total, g.concluidos, g.emAndamento ?? 0, g.atrasados, g.emImpedimento, g.minutosEstimadosPendentes ?? 0]);
      }
    }

    if (this.ehGestora() && r.porResponsavel.length > 0) {
      linhas.push([], ['Responsável', 'Total', 'Concluídos', 'Em andamento', 'Atrasados', 'Em impedimento', 'Estimado pendente (min)']);
      for (const g of r.porResponsavel) {
        linhas.push([g.nome, g.total, g.concluidos, g.emAndamento ?? 0, g.atrasados, g.emImpedimento, g.minutosEstimadosPendentes ?? 0]);
      }
    }

    baixarCsv(`dashboard-${hojeIsoLocal()}.csv`, gerarCsv(['Indicador', 'Valor'], linhas));
    this.avisos.open('Relatório do Dashboard exportado em CSV.', 'OK', { duration: 4000 });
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
