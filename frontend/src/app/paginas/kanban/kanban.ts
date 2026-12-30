import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import {
  formatKuiDurationMinutes,
  KuiBadge,
  KuiButton,
  KuiCard,
  KuiCheckbox,
  KuiFormField,
  KuiIcon,
  KuiInput,
  KuiKanbanBoard,
  KuiKanbanCard,
  KuiKanbanColumn,
  KuiKanbanDropEvent,
  KuiLiveTimerBadge,
  KuiMultiSelect,
  KuiProgressBar,
  KuiSelectOption,
  KuiToastService,
} from '@kauhan/ui';
import { debounceTime } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { Usuario } from '../../core/modelos';
import { TempoRealService } from '../../core/tempo-real.service';
import { DadosDialogoMotivo, DialogoMotivo } from '../../tickets/dialogo-motivo';
import {
  PRIORIDADES,
  Prioridade,
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  TicketResumo,
} from '../../tickets/tickets.modelos';
import { FILTRO_VAZIO } from '../../tickets/tickets.regras';
import { FilialResumo, TicketsService } from '../../tickets/tickets.service';
import { prioridadeParaTomKui } from '../../tickets/tons-kui';
import {
  COLUNAS_KANBAN,
  ColunaKanban,
  podeArrastarNoKanban,
  transicaoKanban,
} from '../../tickets/visualizacoes.regras';

const COR_PONTO_COLUNA: Record<ColunaKanban, string> = {
  Aberto: '#64748b',
  EmAndamento: 'var(--kui-primary)',
  EmImpedimento: 'var(--kui-warning-text)',
  Concluido: 'var(--kui-success-text)',
};

/** Quadro Kanban (@kauhan/ui KuiKanbanBoard) respeitando transições e permissões do domínio. */
@Component({
  selector: 'app-kanban',
  imports: [
    DatePipe,
    RouterLink,
    KuiBadge,
    KuiButton,
    KuiCard,
    KuiCheckbox,
    KuiFormField,
    KuiIcon,
    KuiInput,
    KuiKanbanBoard,
    KuiLiveTimerBadge,
    KuiMultiSelect,
    KuiProgressBar,
    DialogoMotivo,
  ],
  templateUrl: './kanban.html',
  styleUrl: './kanban.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Kanban implements OnInit {
  private readonly ticketsApi = inject(TicketsService);
  private readonly auth = inject(AuthService);
  private readonly avisos = inject(KuiToastService);
  private readonly tempoReal = inject(TempoRealService);
  private readonly destroyRef = inject(DestroyRef);

  readonly ehGestora = this.auth.ehGestora;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly tomPrioridade = prioridadeParaTomKui;
  readonly formatarDuracao = formatKuiDurationMinutes;

  readonly opcoesPrioridade: readonly KuiSelectOption[] = PRIORIDADES.map((p) => ({
    value: p,
    label: ROTULO_PRIORIDADE[p],
  }));

  readonly colunasKui: readonly KuiKanbanColumn[] = COLUNAS_KANBAN.map((col) => ({
    id: col,
    label: ROTULO_STATUS[col],
    dotColor: COR_PONTO_COLUNA[col],
  }));

  readonly itens = signal<TicketResumo[]>([]);
  readonly total = signal(0);
  readonly filiais = signal<FilialResumo[]>([]);
  readonly funcionarios = signal<Usuario[]>([]);

  readonly filtroFilial = signal<string | null>(null);
  readonly filtroResponsavel = signal<string | null>(null);
  readonly filtroPrioridade = signal<Prioridade[]>([]);
  readonly filtroAtrasados = signal(false);

  readonly carregando = signal(false);
  readonly ocupadoId = signal<string | null>(null);

  readonly modalMotivoAberto = signal(false);
  readonly dadosMotivo = signal<DadosDialogoMotivo | null>(null);
  private acaoPendenteMotivo: ((motivo: string) => Promise<void>) | null = null;

  readonly cartoesKanban = computed<readonly KuiKanbanCard[]>(() => {
    const ocupado = this.ocupadoId();
    return this.itens().map((t) => ({
      id: t.id,
      columnId: t.status,
      code: t.codigo,
      title: t.titulo,
      badgeText: ROTULO_PRIORIDADE[t.prioridade],
      badgeTone: prioridadeParaTomKui(t.prioridade),
      alertText: t.atrasado ? 'Atrasado' : undefined,
      draggable: this.podeArrastar(t),
      disabled: ocupado === t.id,
      data: t,
    }));
  });

  readonly predicadoSoltura = (card: KuiKanbanCard, targetColumnId: string): boolean => {
    const ticket = card.data as TicketResumo | undefined;
    const usuario = this.auth.usuario();
    if (!ticket || !usuario || ticket.status === 'Cancelado') {
      return false;
    }
    return transicaoKanban(ticket.status, targetColumnId as ColunaKanban, ticket, usuario) !== null;
  };

  private chamada = 0;

  ngOnInit(): void {
    if (this.ehGestora()) {
      void this.carregarOpcoes();
    }
    void this.carregar();
    this.tempoReal.ticketsAlterados$
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (!this.ocupadoId()) {
          void this.carregar();
        }
      });
  }

  ticketDoCartao(card: KuiKanbanCard): TicketResumo {
    return card.data as TicketResumo;
  }

  podeArrastar(ticket: TicketResumo): boolean {
    const u = this.auth.usuario();
    return Boolean(u && podeArrastarNoKanban(ticket, u));
  }

  mudarFilial(evento: Event): void {
    const id = (evento.target as HTMLSelectElement).value;
    this.filtroFilial.set(id || null);
    void this.carregar();
  }

  mudarResponsavel(evento: Event): void {
    const id = (evento.target as HTMLSelectElement).value;
    this.filtroResponsavel.set(id || null);
    void this.carregar();
  }

  mudarPrioridade(lista: readonly string[]): void {
    this.filtroPrioridade.set([...lista] as Prioridade[]);
    void this.carregar();
  }

  mudarAtrasados(valor: boolean): void {
    this.filtroAtrasados.set(valor);
    void this.carregar();
  }

  aoSoltarCartao(evento: KuiKanbanDropEvent): void {
    const ticket = evento.card.data as TicketResumo | undefined;
    const usuario = this.auth.usuario();
    const destino = evento.toColumnId as ColunaKanban;
    if (!ticket || !usuario || ticket.status === 'Cancelado' || ticket.status === destino) {
      return;
    }

    const acao = transicaoKanban(ticket.status, destino, ticket, usuario);
    if (!acao) {
      return;
    }

    if (acao === 'impedimento' || acao === 'reabrir' || acao === 'finalizar') {
      const dados: DadosDialogoMotivo =
        acao === 'impedimento'
          ? {
              titulo: `Sinalizar impedimento · ${ticket.codigo}`,
              descricao: 'Explique o que está impedindo o andamento deste ticket.',
              rotuloConfirmar: 'Registrar impedimento',
            }
          : acao === 'finalizar'
            ? {
                titulo: `Finalizar ticket · ${ticket.codigo}`,
                descricao: 'Descreva o que foi feito para concluir esta demanda.',
                rotuloCampo: 'O que foi feito',
                placeholder: 'Ex.: Demanda executada, conferida e registrada no sistema.',
                rotuloConfirmar: 'Concluir ticket',
                maxLength: 4000,
                linhas: 5,
                erroObrigatorio: 'Descreva o que foi feito.',
              }
            : {
                titulo: `Reabrir ticket · ${ticket.codigo}`,
                descricao: 'O ticket voltará para "Em andamento". Informe o motivo da reabertura.',
                rotuloConfirmar: 'Confirmar reabertura',
              };

      this.dadosMotivo.set(dados);
      this.acaoPendenteMotivo = (motivo) => this.executarTransicao(ticket, acao, motivo);
      this.modalMotivoAberto.set(true);
      return;
    }

    void this.executarTransicao(ticket, acao, null);
  }

  aoConfirmarMotivo(motivo: string): void {
    const fn = this.acaoPendenteMotivo;
    this.acaoPendenteMotivo = null;
    if (fn) {
      void fn(motivo);
    }
  }

  private async executarTransicao(
    ticket: TicketResumo,
    acao: 'iniciar' | 'impedimento' | 'retomar' | 'finalizar' | 'reabrir',
    motivo: string | null,
  ): Promise<void> {
    this.ocupadoId.set(ticket.id);
    try {
      switch (acao) {
        case 'iniciar':
          await this.ticketsApi.iniciar(ticket.id);
          this.avisos.success(`${ticket.codigo} iniciado.`);
          break;
        case 'impedimento':
          await this.ticketsApi.sinalizarImpedimento(ticket.id, motivo!);
          this.avisos.success(`Impedimento registrado em ${ticket.codigo}.`);
          break;
        case 'retomar':
          await this.ticketsApi.retomar(ticket.id);
          this.avisos.success(`${ticket.codigo} retomado.`);
          break;
        case 'finalizar':
          await this.ticketsApi.finalizar(ticket.id, motivo!);
          this.avisos.success(`${ticket.codigo} finalizado.`);
          break;
        case 'reabrir':
          await this.ticketsApi.reabrir(ticket.id, motivo!);
          this.avisos.success(`${ticket.codigo} reaberto.`);
          break;
      }
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.ocupadoId.set(null);
      await this.carregar();
    }
  }

  async carregar(): Promise<void> {
    const seq = ++this.chamada;
    this.carregando.set(true);
    try {
      const pagina = await this.ticketsApi.listar({
        ...FILTRO_VAZIO,
        status: [...COLUNAS_KANBAN],
        prioridade: this.filtroPrioridade(),
        filialId: this.filtroFilial(),
        responsavelId: this.filtroResponsavel(),
        atrasados: this.filtroAtrasados(),
        pagina: 1,
        tamanhoPagina: 100,
      });
      if (seq === this.chamada) {
        this.itens.set(pagina.itens);
        this.total.set(pagina.total);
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
