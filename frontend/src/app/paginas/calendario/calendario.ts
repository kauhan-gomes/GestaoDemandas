import { formatDate } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import {
  KuiBadge,
  KuiBadgeTone,
  KuiButton,
  KuiCalendarCell,
  KuiCalendarEvent,
  KuiCalendarView,
  KuiCard,
  KuiCheckbox,
  KuiFormField,
  KuiIcon,
  KuiIconButton,
  KuiInput,
  KuiOptionPill,
  KuiProgressBar,
  KuiSegmentedControl,
} from '@kauhan/ui';
import { debounceTime } from 'rxjs';
import { FilialDetalhe } from '../../admin/admin.modelos';
import { FiliaisService } from '../../admin/filiais.service';
import { AuthService } from '../../core/auth.service';
import { Usuario } from '../../core/modelos';
import { TempoRealService } from '../../core/tempo-real.service';
import {
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  StatusTicket,
  TicketResumo,
} from '../../tickets/tickets.modelos';
import { FILTRO_VAZIO } from '../../tickets/tickets.regras';
import { FilialResumo, TicketsService } from '../../tickets/tickets.service';
import { prioridadeParaTomKui } from '../../tickets/tons-kui';
import {
  CABECALHO_SEMANA,
  CelulaCalendario,
  classificarDiaCalendario,
  combinarExpedientesFiliais,
  ConfiguracaoExpedienteCalendario,
  configuracaoDeFilial,
  EXPEDIENTE_PADRAO_CALENDARIO,
  gerarGradeMensal,
  gerarGradeSemanal,
} from '../../tickets/visualizacoes.regras';

type ModoCalendario = 'mes' | 'semana';

const MESES_PT = [
  'Janeiro',
  'Fevereiro',
  'Março',
  'Abril',
  'Maio',
  'Junho',
  'Julho',
  'Agosto',
  'Setembro',
  'Outubro',
  'Novembro',
  'Dezembro',
];

function tomEventoCalendario(t: TicketResumo): KuiBadgeTone {
  if (t.atrasado) return 'danger';
  if (t.status === 'Concluido') return 'success';
  if (t.status === 'EmImpedimento') return 'warning';
  if (t.status === 'EmAndamento') return 'primary';
  return 'neutral';
}

/** Visão de calendário (@kauhan/ui KuiCalendarView) dos tickets com prazo + painel lateral sem prazo. */
@Component({
  selector: 'app-calendario',
  imports: [
    RouterLink,
    KuiBadge,
    KuiButton,
    KuiCalendarView,
    KuiCard,
    KuiCheckbox,
    KuiFormField,
    KuiIcon,
    KuiIconButton,
    KuiInput,
    KuiProgressBar,
    KuiSegmentedControl,
  ],
  templateUrl: './calendario.html',
  styleUrl: './calendario.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Calendario implements OnInit {
  private readonly ticketsApi = inject(TicketsService);
  private readonly filiaisApi = inject(FiliaisService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly tempoReal = inject(TempoRealService);
  private readonly destroyRef = inject(DestroyRef);

  readonly ehGestora = this.auth.ehGestora;
  readonly cabecalhoSemana = CABECALHO_SEMANA;
  readonly rotuloStatus = ROTULO_STATUS;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly tomPrioridade = prioridadeParaTomKui;

  readonly opcoesModo: readonly KuiOptionPill[] = [
    { value: 'mes', label: 'Mês' },
    { value: 'semana', label: 'Semana' },
  ];

  readonly modo = signal<ModoCalendario>('mes');
  readonly referencia = signal<Date>(new Date());
  readonly filiais = signal<FilialResumo[]>([]);
  readonly funcionarios = signal<Usuario[]>([]);
  readonly configExpediente = signal<ConfiguracaoExpedienteCalendario>(EXPEDIENTE_PADRAO_CALENDARIO);
  readonly rotuloExpediente = signal<string>('Padrão (Seg–Sex)');

  readonly filtroFilial = signal<string | null>(null);
  readonly filtroResponsavel = signal<string | null>(null);
  readonly incluirConcluidos = signal(false);

  readonly ticketsComPrazo = signal<TicketResumo[]>([]);
  readonly ticketsSemPrazo = signal<TicketResumo[]>([]);
  readonly carregando = signal(false);

  readonly celulas = computed<CelulaCalendario[]>(() => {
    const ref = this.referencia();
    return this.modo() === 'mes' ? gerarGradeMensal(ref.getFullYear(), ref.getMonth()) : gerarGradeSemanal(ref);
  });

  readonly celulasKui = computed<readonly KuiCalendarCell[]>(() => {
    const config = this.configExpediente();
    return this.celulas().map((c) => {
      const cls = classificarDiaCalendario(c, config);
      return {
        key: c.chave,
        date: c.data,
        day: c.dia,
        weekdayIndex: c.diaSemanaIndice,
        inCurrentMonth: c.doMesAtual,
        isToday: c.ehHoje,
        isBusinessDay: cls.diaUtil,
        holidayLabel: cls.feriado,
      };
    });
  });

  readonly eventosKui = computed<readonly KuiCalendarEvent[]>(() => {
    const lista: KuiCalendarEvent[] = [];
    for (const t of this.ticketsComPrazo()) {
      if (!t.prazo) continue;
      const d = new Date(t.prazo);
      const pad = (n: number) => String(n).padStart(2, '0');
      const dateKey = `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
      lista.push({
        id: t.codigo,
        dateKey,
        timeLabel: formatDate(d, 'HH:mm', 'pt-BR'),
        title: t.titulo,
        tooltip: `${t.codigo} · ${t.titulo}`,
        tone: tomEventoCalendario(t),
        data: t,
      });
    }
    return lista;
  });

  readonly tituloPeriodo = computed(() => {
    const ref = this.referencia();
    if (this.modo() === 'mes') {
      return `${MESES_PT[ref.getMonth()]} de ${ref.getFullYear()}`;
    }
    const lista = this.celulas();
    const primeiro = lista[0].data;
    const ultimo = lista[lista.length - 1].data;
    const fmt = (d: Date) => `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}`;
    return `${fmt(primeiro)} – ${fmt(ultimo)}/${ultimo.getFullYear()}`;
  });

  private chamada = 0;
  private expedienteSeq = 0;
  private readonly filiaisCache = new Map<string, FilialDetalhe>();

  ngOnInit(): void {
    if (this.ehGestora()) {
      void this.carregarOpcoes();
    } else {
      void this.carregarMinhaFilial();
    }
    void this.carregar();
    this.tempoReal.ticketsAlterados$
      .pipe(debounceTime(350), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        void this.carregar();
      });
  }

  mudarModo(valor: string): void {
    if ((valor === 'mes' || valor === 'semana') && this.modo() !== valor) {
      this.modo.set(valor);
      void this.carregar();
    }
  }

  abrirEvento(ev: KuiCalendarEvent): void {
    const t = ev.data as TicketResumo | undefined;
    if (t) {
      void this.router.navigate(['/tickets', t.id]);
    }
  }

  irParaHoje(): void {
    this.referencia.set(new Date());
    void this.carregar();
  }

  navegar(delta: -1 | 1): void {
    const atual = this.referencia();
    const proximo = new Date(atual);
    if (this.modo() === 'mes') {
      proximo.setDate(1);
      proximo.setMonth(proximo.getMonth() + delta);
    } else {
      proximo.setDate(proximo.getDate() + delta * 7);
    }
    this.referencia.set(proximo);
    void this.carregar();
  }

  mudarFilial(evento: Event): void {
    const id = (evento.target as HTMLSelectElement).value;
    this.filtroFilial.set(id || null);
    void this.atualizarExpedienteFilial();
    void this.carregar();
  }

  mudarResponsavel(evento: Event): void {
    const id = (evento.target as HTMLSelectElement).value;
    this.filtroResponsavel.set(id || null);
    void this.atualizarExpedienteFilial();
    void this.carregar();
  }

  mudarIncluirConcluidos(valor: boolean): void {
    this.incluirConcluidos.set(valor);
    void this.carregar();
  }

  async carregar(): Promise<void> {
    const seq = ++this.chamada;
    this.carregando.set(true);
    const grade = this.celulas();
    const de = grade[0].chave;
    const ate = grade[grade.length - 1].chave;
    const statusGrade: StatusTicket[] = this.incluirConcluidos()
      ? ['Aberto', 'EmAndamento', 'EmImpedimento', 'Concluido']
      : ['Aberto', 'EmAndamento', 'EmImpedimento'];

    try {
      const [paginaPeriodo, paginaAtivos] = await Promise.all([
        this.ticketsApi.listar({
          ...FILTRO_VAZIO,
          status: statusGrade,
          filialId: this.filtroFilial(),
          responsavelId: this.filtroResponsavel(),
          de,
          ate,
          pagina: 1,
          tamanhoPagina: 100,
        }),
        this.ticketsApi.listar({
          ...FILTRO_VAZIO,
          status: ['Aberto', 'EmAndamento', 'EmImpedimento'],
          filialId: this.filtroFilial(),
          responsavelId: this.filtroResponsavel(),
          pagina: 1,
          tamanhoPagina: 100,
        }),
      ]);
      if (seq === this.chamada) {
        this.ticketsComPrazo.set(paginaPeriodo.itens.filter((t) => t.prazo !== null));
        this.ticketsSemPrazo.set(paginaAtivos.itens.filter((t) => t.prazo === null));
      }
    } finally {
      if (seq === this.chamada) {
        this.carregando.set(false);
      }
    }
  }

  private async carregarMinhaFilial(): Promise<void> {
    try {
      const minha = await this.filiaisApi.obterMinha();
      this.configExpediente.set(configuracaoDeFilial(minha));
      this.rotuloExpediente.set(minha.nome);
    } catch {
      // Usuário sem filial vinculada mantém o padrão comercial (Seg–Sex).
    }
  }

  private async atualizarExpedienteFilial(): Promise<void> {
    if (!this.ehGestora()) {
      return;
    }
    const respId = this.filtroResponsavel();
    const filialDoResp = respId ? (this.funcionarios().find((u) => u.id === respId)?.filialId ?? null) : null;
    const filialId = this.filtroFilial() ?? filialDoResp;

    const seq = ++this.expedienteSeq;
    if (!filialId) {
      const ativas = this.filiais().filter((f) => f.ativa);
      if (ativas.length === 0) {
        this.configExpediente.set(EXPEDIENTE_PADRAO_CALENDARIO);
        this.rotuloExpediente.set('Padrão (Seg–Sex)');
        return;
      }
      try {
        const detalhes = await Promise.all(ativas.map((f) => this.obterFilialEmCache(f.id)));
        if (seq !== this.expedienteSeq) return;
        this.configExpediente.set(combinarExpedientesFiliais(detalhes));
        this.rotuloExpediente.set(detalhes.length === 1 ? detalhes[0].nome : 'Todas as filiais ativas');
      } catch {
        if (seq === this.expedienteSeq) {
          this.configExpediente.set(EXPEDIENTE_PADRAO_CALENDARIO);
          this.rotuloExpediente.set('Padrão (Seg–Sex)');
        }
      }
      return;
    }

    try {
      const detalhe = await this.obterFilialEmCache(filialId);
      if (seq === this.expedienteSeq) {
        this.configExpediente.set(configuracaoDeFilial(detalhe));
        this.rotuloExpediente.set(detalhe.nome);
      }
    } catch {
      if (seq === this.expedienteSeq) {
        this.configExpediente.set(EXPEDIENTE_PADRAO_CALENDARIO);
        this.rotuloExpediente.set('Padrão (Seg–Sex)');
      }
    }
  }

  private async obterFilialEmCache(id: string): Promise<FilialDetalhe> {
    const emCache = this.filiaisCache.get(id);
    if (emCache) {
      return emCache;
    }
    const detalhe = await this.filiaisApi.obter(id);
    this.filiaisCache.set(id, detalhe);
    return detalhe;
  }

  private async carregarOpcoes(): Promise<void> {
    try {
      const [filiais, usuarios] = await Promise.all([this.ticketsApi.listarFiliais(), this.ticketsApi.listarUsuarios()]);
      this.filiais.set(filiais);
      this.funcionarios.set(usuarios.filter((u) => u.papel === 'Funcionario'));
      await this.atualizarExpedienteFilial();
    } catch {
      // Filtros auxiliares são opcionais.
    }
  }
}
