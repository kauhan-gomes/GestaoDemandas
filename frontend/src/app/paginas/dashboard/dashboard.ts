import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  buildKuiCsv,
  downloadKuiCsv,
  KuiBarChart,
  KuiButton,
  KuiCard,
  KuiChartDatum,
  KuiDonutChart,
  KuiFormField,
  KuiIcon,
  KuiInput,
  KuiOptionPill,
  KuiProgressBar,
  KuiSegmentedControl,
  KuiStatCard,
  KuiToastService,
} from '@kauhan/ui';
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
import { hojeIsoLocal } from '../../modelos/modelos.regras';
import { FilialResumo, TicketsService } from '../../tickets/tickets.service';

type AtalhoPeriodo = '7d' | '30d' | 'tudo' | 'personalizado';

/** Painel BI (@kauhan/ui KuiStatCard, KuiDonutChart, KuiBarChart): status, atrasos, SLA e impedimentos. */
@Component({
  selector: 'app-dashboard',
  imports: [
    KuiBarChart,
    KuiButton,
    KuiCard,
    KuiDonutChart,
    KuiFormField,
    KuiIcon,
    KuiInput,
    KuiProgressBar,
    KuiSegmentedControl,
    KuiStatCard,
  ],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dashboard implements OnInit {
  private readonly dashboardApi = inject(DashboardService);
  private readonly ticketsApi = inject(TicketsService);
  private readonly auth = inject(AuthService);
  private readonly avisos = inject(KuiToastService);
  private readonly tempoReal = inject(TempoRealService);
  private readonly destroyRef = inject(DestroyRef);

  readonly ehGestora = this.auth.ehGestora;
  readonly formatarDuracao = formatarDuracaoMinutos;
  readonly percentualBarra = calcularPercentualBarra;

  readonly opcoesPeriodo: readonly KuiOptionPill[] = [
    { value: '7d', label: '7 dias' },
    { value: '30d', label: '30 dias' },
    { value: 'tudo', label: 'Tudo' },
  ];

  readonly resumo = signal<DashboardResumo | null>(null);
  readonly filiais = signal<FilialResumo[]>([]);
  readonly funcionarios = signal<Usuario[]>([]);
  readonly carregando = signal(false);

  readonly atalho = signal<AtalhoPeriodo>('tudo');
  readonly de = signal<string | null>(null);
  readonly ate = signal<string | null>(null);
  readonly filialId = signal<string | null>(null);
  readonly responsavelId = signal<string | null>(null);

  readonly dadosDonutStatus = computed<readonly KuiChartDatum[]>(() => {
    const r = this.resumo();
    if (!r) return [];
    return calcularSegmentosDonut(r).map((s) => ({
      key: s.chave,
      label: s.rotulo,
      value: s.quantidade,
      color: s.cor,
    }));
  });

  readonly dadosBarrasMotivos = computed<readonly KuiChartDatum[]>(() =>
    (this.resumo()?.topMotivosImpedimento ?? []).map((m, i) => ({
      key: `motivo-${i}`,
      label: m.motivo,
      value: m.quantidade,
      color: 'var(--kui-warning)',
    })),
  );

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

  aplicarAtalho(tipo: string): void {
    if (tipo !== '7d' && tipo !== '30d' && tipo !== 'tudo') return;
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

  mudarDe(evento: Event): void {
    const valor = (evento.target as HTMLInputElement).value;
    this.atalho.set('personalizado');
    this.de.set(valor || null);
    void this.carregar();
  }

  mudarAte(evento: Event): void {
    const valor = (evento.target as HTMLInputElement).value;
    this.atalho.set('personalizado');
    this.ate.set(valor || null);
    void this.carregar();
  }

  mudarFilial(evento: Event): void {
    const id = (evento.target as HTMLSelectElement).value;
    this.filialId.set(id || null);
    void this.carregar();
  }

  mudarResponsavel(evento: Event): void {
    const id = (evento.target as HTMLSelectElement).value;
    this.responsavelId.set(id || null);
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

    downloadKuiCsv(`dashboard-${hojeIsoLocal()}.csv`, buildKuiCsv(['Indicador', 'Valor'], linhas));
    this.avisos.success('Relatório do Dashboard exportado em CSV.');
  }

  detalheTotal(r: DashboardResumo): string {
    const conc = `${r.concluidos} ${r.concluidos === 1 ? 'concluído' : 'concluídos'}`;
    const ativosNum = r.abertos + r.emAndamento;
    const ativos = `${ativosNum} ${ativosNum === 1 ? 'ativo' : 'ativos'}`;
    return `${conc} · ${ativos}`;
  }

  detalheNoPrazo(r: DashboardResumo): string {
    return r.concluidosComPrazo > 0
      ? `${r.concluidosNoPrazo} de ${r.concluidosComPrazo} com prazo`
      : 'Nenhum concluído com prazo';
  }

  detalheEstimado(r: DashboardResumo): string {
    return (r.tempoEstimadoTotalMinutos ?? 0) > 0
      ? `Carga prevista: ${this.formatarDuracao(r.tempoEstimadoTotalMinutos ?? 0)}`
      : `Corrido médio: ${this.formatarDuracao(r.tempoMedioCorridoMinutos)}`;
  }

  detalheTempoUtil(r: DashboardResumo): string {
    return r.tempoMedioCorridoMinutos !== null
      ? `Expediente menos pausas e impedimentos · Corrido: ${this.formatarDuracao(r.tempoMedioCorridoMinutos)}`
      : 'Expediente menos pausas e impedimentos';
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
