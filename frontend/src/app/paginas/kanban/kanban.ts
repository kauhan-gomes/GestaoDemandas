import { CdkDrag, CdkDragDrop, CdkDragPlaceholder, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { debounceTime, firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { Usuario } from '../../core/modelos';
import { RelogioService } from '../../core/relogio.service';
import { TempoRealService } from '../../core/tempo-real.service';
import { formatarDuracaoMinutos } from '../../dashboard/dashboard.regras';
import { DadosDialogoMotivo, DialogoMotivo } from '../../tickets/dialogo-motivo';
import {
  PRIORIDADES,
  Prioridade,
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  TicketResumo,
} from '../../tickets/tickets.modelos';
import { calcularMinutosExecucaoAoVivo, FILTRO_VAZIO } from '../../tickets/tickets.regras';
import { FilialResumo, TicketsService } from '../../tickets/tickets.service';
import {
  agruparPorColuna,
  COLUNAS_KANBAN,
  ColunaKanban,
  podeArrastarNoKanban,
  transicaoKanban,
} from '../../tickets/visualizacoes.regras';

/** Quadro Kanban com arrastar e soltar respeitando transições e permissões do domínio. */
@Component({
  selector: 'app-kanban',
  imports: [
    DatePipe,
    RouterLink,
    CdkDropListGroup,
    CdkDropList,
    CdkDrag,
    CdkDragPlaceholder,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatProgressBarModule,
    MatSelectModule,
  ],
  templateUrl: './kanban.html',
  styleUrl: './kanban.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Kanban implements OnInit {
  private readonly ticketsApi = inject(TicketsService);
  private readonly auth = inject(AuthService);
  private readonly dialogo = inject(MatDialog);
  private readonly avisos = inject(MatSnackBar);
  private readonly tempoReal = inject(TempoRealService);
  private readonly relogio = inject(RelogioService);
  private readonly destroyRef = inject(DestroyRef);

  readonly ehGestora = this.auth.ehGestora;
  readonly colunas = COLUNAS_KANBAN;
  readonly prioridades = PRIORIDADES;
  readonly rotuloStatus = ROTULO_STATUS;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly formatarDuracao = formatarDuracaoMinutos;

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

  readonly porColuna = computed(() => agruparPorColuna(this.itens()));

  /** Predicados pré-construídos por coluna para evitar recriar funções a cada detecção de mudança. */
  readonly predicadoPorColuna: Record<ColunaKanban, (drag: CdkDrag<TicketResumo>) => boolean> = {
    Aberto: (drag) => this.permiteEntrada('Aberto', drag),
    EmAndamento: (drag) => this.permiteEntrada('EmAndamento', drag),
    EmImpedimento: (drag) => this.permiteEntrada('EmImpedimento', drag),
    Concluido: (drag) => this.permiteEntrada('Concluido', drag),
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

  podeArrastar(ticket: TicketResumo): boolean {
    const u = this.auth.usuario();
    return Boolean(u && podeArrastarNoKanban(ticket, u));
  }

  minutosAoVivo(ticket: TicketResumo): number | null {
    return calcularMinutosExecucaoAoVivo(ticket, this.relogio.agoraMs());
  }

  mudarFilial(id: string | null): void {
    this.filtroFilial.set(id);
    void this.carregar();
  }

  mudarResponsavel(id: string | null): void {
    this.filtroResponsavel.set(id);
    void this.carregar();
  }

  mudarPrioridade(lista: Prioridade[]): void {
    this.filtroPrioridade.set(lista);
    void this.carregar();
  }

  mudarAtrasados(valor: boolean): void {
    this.filtroAtrasados.set(valor);
    void this.carregar();
  }

  async aoSoltar(destino: ColunaKanban, evento: CdkDragDrop<TicketResumo[]>): Promise<void> {
    const ticket = evento.item.data as TicketResumo | undefined;
    const usuario = this.auth.usuario();
    if (!ticket || !usuario || ticket.status === 'Cancelado') {
      return;
    }

    const origem = ticket.status;
    if (origem === destino) {
      return;
    }

    const acao = transicaoKanban(origem, destino, ticket, usuario);
    if (!acao) {
      return;
    }

    let motivo: string | null = null;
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
      motivo = (await firstValueFrom(this.dialogo.open(DialogoMotivo, { data: dados }).afterClosed())) ?? null;
      if (!motivo) {
        return;
      }
    }

    this.ocupadoId.set(ticket.id);
    try {
      switch (acao) {
        case 'iniciar':
          await this.ticketsApi.iniciar(ticket.id);
          this.avisos.open(`${ticket.codigo} iniciado.`, 'OK', { duration: 4000 });
          break;
        case 'impedimento':
          await this.ticketsApi.sinalizarImpedimento(ticket.id, motivo!);
          this.avisos.open(`Impedimento registrado em ${ticket.codigo}.`, 'OK', { duration: 4000 });
          break;
        case 'retomar':
          await this.ticketsApi.retomar(ticket.id);
          this.avisos.open(`${ticket.codigo} retomado.`, 'OK', { duration: 4000 });
          break;
        case 'finalizar':
          await this.ticketsApi.finalizar(ticket.id, motivo!);
          this.avisos.open(`${ticket.codigo} finalizado.`, 'OK', { duration: 4000 });
          break;
        case 'reabrir':
          await this.ticketsApi.reabrir(ticket.id, motivo!);
          this.avisos.open(`${ticket.codigo} reaberto.`, 'OK', { duration: 4000 });
          break;
      }
    } catch {
      // Erro exibido pelo interceptor; recarrega para refletir o estado real do servidor.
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

  private permiteEntrada(destino: ColunaKanban, drag: CdkDrag<TicketResumo>): boolean {
    const ticket = drag.data;
    const usuario = this.auth.usuario();
    if (!ticket || !usuario || ticket.status === 'Cancelado') {
      return false;
    }
    if (ticket.status === destino) {
      return true;
    }
    return transicaoKanban(ticket.status, destino, ticket, usuario) !== null;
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
