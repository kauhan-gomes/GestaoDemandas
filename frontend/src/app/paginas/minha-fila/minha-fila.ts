import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import {
  formatKuiDurationMinutes,
  KuiBadge,
  KuiButton,
  KuiCard,
  KuiEmptyState,
  KuiIcon,
  KuiLiveTimerBadge,
  KuiPaginator,
  KuiProgressBar,
  KuiToastService,
} from '@kauhan/ui';
import { debounceTime } from 'rxjs';
import { TempoRealService } from '../../core/tempo-real.service';
import { DadosDialogoMotivo, DialogoMotivo } from '../../tickets/dialogo-motivo';
import {
  Pagina,
  ROTULO_PERIODICIDADE,
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  TicketResumo,
} from '../../tickets/tickets.modelos';
import { TicketsService } from '../../tickets/tickets.service';
import { prioridadeParaTomKui, statusParaTomKui } from '../../tickets/tons-kui';

const PAGINA_VAZIA: Pagina<TicketResumo> = { itens: [], pagina: 1, tamanhoPagina: 20, total: 0, totalPaginas: 0 };

/** Fila de trabalho do usuário (@kauhan/ui): pendentes ordenados por atraso, prioridade e prazo. */
@Component({
  selector: 'app-minha-fila',
  imports: [
    DatePipe,
    RouterLink,
    KuiBadge,
    KuiButton,
    KuiCard,
    KuiEmptyState,
    KuiIcon,
    KuiLiveTimerBadge,
    KuiPaginator,
    KuiProgressBar,
    DialogoMotivo,
  ],
  templateUrl: './minha-fila.html',
  styleUrl: './minha-fila.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MinhaFila implements OnInit {
  private readonly tickets = inject(TicketsService);
  private readonly avisos = inject(KuiToastService);
  private readonly tempoReal = inject(TempoRealService);
  private readonly destroyRef = inject(DestroyRef);

  readonly rotuloStatus = ROTULO_STATUS;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly rotuloPeriodicidade = ROTULO_PERIODICIDADE;
  readonly tomStatus = statusParaTomKui;
  readonly tomPrioridade = prioridadeParaTomKui;
  readonly formatarDuracao = formatKuiDurationMinutes;

  readonly pagina = signal<Pagina<TicketResumo>>(PAGINA_VAZIA);
  readonly carregando = signal(false);
  readonly ocupadoId = signal<string | null>(null);
  readonly paginaAtual = signal(1);
  readonly tamanhoPagina = signal(20);

  readonly modalMotivoAberto = signal(false);
  readonly dadosMotivo = signal<DadosDialogoMotivo | null>(null);
  private acaoPendenteMotivo: ((motivo: string) => Promise<void>) | null = null;

  readonly atrasadosNaPagina = computed(() => this.pagina().itens.filter((t) => t.atrasado).length);

  ngOnInit(): void {
    void this.carregar();
    this.tempoReal.ticketsAlterados$
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (!this.ocupadoId()) {
          void this.carregar();
        }
      });
  }

  async carregar(): Promise<void> {
    this.carregando.set(true);
    try {
      this.pagina.set(await this.tickets.minhaFila(this.paginaAtual(), this.tamanhoPagina()));
    } finally {
      this.carregando.set(false);
    }
  }

  mudarPagina(novaPagina: number): void {
    this.paginaAtual.set(novaPagina);
    void this.carregar();
  }

  async iniciar(ticket: TicketResumo): Promise<void> {
    await this.executar(ticket.id, () => this.tickets.iniciar(ticket.id), `${ticket.codigo} iniciado.`);
  }

  async retomar(ticket: TicketResumo): Promise<void> {
    await this.executar(ticket.id, () => this.tickets.retomar(ticket.id), `${ticket.codigo} retomado.`);
  }

  async pausar(ticket: TicketResumo): Promise<void> {
    await this.executar(ticket.id, () => this.tickets.pausar(ticket.id), `Execução de ${ticket.codigo} pausada.`);
  }

  async retomarPausa(ticket: TicketResumo): Promise<void> {
    await this.executar(ticket.id, () => this.tickets.retomarPausa(ticket.id), `Execução de ${ticket.codigo} retomada.`);
  }

  finalizar(ticket: TicketResumo): void {
    this.dadosMotivo.set({
      titulo: `Finalizar ticket · ${ticket.codigo}`,
      descricao: 'Descreva o que foi feito para concluir esta demanda.',
      rotuloCampo: 'O que foi feito',
      placeholder: 'Ex.: Caixa conferido, divergência ajustada e comprovante anexado na pasta da filial.',
      rotuloConfirmar: 'Concluir ticket',
      maxLength: 4000,
      linhas: 5,
      erroObrigatorio: 'Descreva o que foi feito.',
    });
    this.acaoPendenteMotivo = (resolucao) =>
      this.executar(ticket.id, () => this.tickets.finalizar(ticket.id, resolucao), `${ticket.codigo} finalizado.`);
    this.modalMotivoAberto.set(true);
  }

  sinalizarImpedimento(ticket: TicketResumo): void {
    this.dadosMotivo.set({
      titulo: `Sinalizar impedimento · ${ticket.codigo}`,
      descricao: 'Explique o que está impedindo o andamento deste ticket.',
      rotuloConfirmar: 'Registrar impedimento',
    });
    this.acaoPendenteMotivo = (motivo) =>
      this.executar(
        ticket.id,
        () => this.tickets.sinalizarImpedimento(ticket.id, motivo),
        `Impedimento registrado em ${ticket.codigo}.`,
      );
    this.modalMotivoAberto.set(true);
  }

  aoConfirmarMotivo(texto: string): void {
    const fn = this.acaoPendenteMotivo;
    this.acaoPendenteMotivo = null;
    if (fn) {
      void fn(texto);
    }
  }

  private async executar(id: string, acao: () => Promise<unknown>, mensagem: string): Promise<void> {
    if (this.ocupadoId()) {
      return;
    }
    this.ocupadoId.set(id);
    try {
      await acao();
      this.avisos.success(mensagem);
      await this.carregar();
    } catch {
      await this.carregar();
    } finally {
      this.ocupadoId.set(null);
    }
  }
}
