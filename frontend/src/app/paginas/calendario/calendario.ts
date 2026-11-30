import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { FilialDetalhe } from '../../admin/admin.modelos';
import { FiliaisService } from '../../admin/filiais.service';
import { AuthService } from '../../core/auth.service';
import { Usuario } from '../../core/modelos';
import {
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  StatusTicket,
  TicketResumo,
} from '../../tickets/tickets.modelos';
import { FILTRO_VAZIO } from '../../tickets/tickets.regras';
import { FilialResumo, TicketsService } from '../../tickets/tickets.service';
import {
  agruparTicketsPorDia,
  CABECALHO_SEMANA,
  CelulaCalendario,
  classificarDiaCalendario,
  configuracaoDeFilial,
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

/** Visão de calendário (mensal/semanal) dos tickets com prazo + painel lateral dos tickets sem prazo. */
@Component({
  selector: 'app-calendario',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatProgressBarModule,
    MatSelectModule,
  ],
  templateUrl: './calendario.html',
  styleUrl: './calendario.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Calendario implements OnInit {
  private readonly ticketsApi = inject(TicketsService);
  private readonly filiaisApi = inject(FiliaisService);
  private readonly auth = inject(AuthService);

  readonly ehGestora = this.auth.ehGestora;
  readonly cabecalhoSemana = CABECALHO_SEMANA;
  readonly rotuloStatus = ROTULO_STATUS;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;

  readonly modo = signal<ModoCalendario>('mes');
  readonly referencia = signal<Date>(new Date());
  readonly filiais = signal<FilialResumo[]>([]);
  readonly funcionarios = signal<Usuario[]>([]);
  readonly filialExpediente = signal<FilialDetalhe | null>(null);

  readonly filtroFilial = signal<string | null>(null);
  readonly filtroResponsavel = signal<string | null>(null);
  readonly incluirConcluidos = signal(false);

  readonly ticketsComPrazo = signal<TicketResumo[]>([]);
  readonly ticketsSemPrazo = signal<TicketResumo[]>([]);
  readonly carregando = signal(false);

  readonly configExpediente = computed(() => configuracaoDeFilial(this.filialExpediente()));

  readonly celulas = computed<CelulaCalendario[]>(() => {
    const ref = this.referencia();
    return this.modo() === 'mes' ? gerarGradeMensal(ref.getFullYear(), ref.getMonth()) : gerarGradeSemanal(ref);
  });

  readonly celulasClassificadas = computed(() => {
    const config = this.configExpediente();
    return this.celulas().map((c) => ({ ...c, ...classificarDiaCalendario(c, config) }));
  });

  readonly porDia = computed(() => agruparTicketsPorDia(this.ticketsComPrazo()));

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
    }
    void this.carregar();
  }

  mudarModo(modo: ModoCalendario): void {
    if (this.modo() === modo) return;
    this.modo.set(modo);
    void this.carregar();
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

  ehDiaUtilNaSemana(indice: number): boolean {
    return this.configExpediente().diasUteisSemana.has(indice);
  }

  mudarFilial(id: string | null): void {
    this.filtroFilial.set(id);
    void this.atualizarExpedienteFilial();
    void this.carregar();
  }

  mudarResponsavel(id: string | null): void {
    this.filtroResponsavel.set(id);
    void this.atualizarExpedienteFilial();
    void this.carregar();
  }

  mudarIncluirConcluidos(valor: boolean): void {
    this.incluirConcluidos.set(valor);
    void this.carregar();
  }

  ticketsDoDia(chave: string): TicketResumo[] {
    return this.porDia()[chave] ?? [];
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

  private async atualizarExpedienteFilial(): Promise<void> {
    if (!this.ehGestora()) {
      return;
    }
    const respId = this.filtroResponsavel();
    const filialDoResp = respId ? (this.funcionarios().find((u) => u.id === respId)?.filialId ?? null) : null;
    const filialId = this.filtroFilial() ?? filialDoResp;

    const seq = ++this.expedienteSeq;
    if (!filialId) {
      this.filialExpediente.set(null);
      return;
    }

    const emCache = this.filiaisCache.get(filialId);
    if (emCache) {
      this.filialExpediente.set(emCache);
      return;
    }

    try {
      const detalhe = await this.filiaisApi.obter(filialId);
      this.filiaisCache.set(filialId, detalhe);
      if (seq === this.expedienteSeq) {
        this.filialExpediente.set(detalhe);
      }
    } catch {
      if (seq === this.expedienteSeq) {
        this.filialExpediente.set(null);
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
