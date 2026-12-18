import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorIntl, MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { debounceTime, firstValueFrom } from 'rxjs';
import { PaginadorPtBr } from '../../core/paginador-pt';
import { RelogioService } from '../../core/relogio.service';
import { TempoRealService } from '../../core/tempo-real.service';
import { formatarDuracaoMinutos } from '../../dashboard/dashboard.regras';
import { DadosDialogoMotivo, DialogoMotivo } from '../../tickets/dialogo-motivo';
import {
  Pagina,
  ROTULO_PERIODICIDADE,
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  TicketResumo,
} from '../../tickets/tickets.modelos';
import { calcularMinutosExecucaoAoVivo } from '../../tickets/tickets.regras';
import { TicketsService } from '../../tickets/tickets.service';

const PAGINA_VAZIA: Pagina<TicketResumo> = { itens: [], pagina: 1, tamanhoPagina: 20, total: 0, totalPaginas: 0 };

/** Fila de trabalho do usuário: pendentes ordenados por atraso, prioridade e prazo, com ações rápidas. */
@Component({
  selector: 'app-minha-fila',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatPaginatorModule,
    MatProgressBarModule,
  ],
  templateUrl: './minha-fila.html',
  styleUrl: './minha-fila.scss',
  providers: [{ provide: MatPaginatorIntl, useClass: PaginadorPtBr }],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MinhaFila implements OnInit {
  private readonly tickets = inject(TicketsService);
  private readonly dialogo = inject(MatDialog);
  private readonly avisos = inject(MatSnackBar);
  private readonly tempoReal = inject(TempoRealService);
  private readonly relogio = inject(RelogioService);
  private readonly destroyRef = inject(DestroyRef);

  readonly rotuloStatus = ROTULO_STATUS;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly rotuloPeriodicidade = ROTULO_PERIODICIDADE;
  readonly formatarDuracao = formatarDuracaoMinutos;

  readonly pagina = signal<Pagina<TicketResumo>>(PAGINA_VAZIA);
  readonly carregando = signal(false);
  readonly ocupadoId = signal<string | null>(null);
  readonly paginaAtual = signal(1);
  readonly tamanhoPagina = signal(20);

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

  mudarPagina(evento: PageEvent): void {
    this.paginaAtual.set(evento.pageIndex + 1);
    this.tamanhoPagina.set(evento.pageSize);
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

  minutosAoVivo(ticket: TicketResumo): number | null {
    return calcularMinutosExecucaoAoVivo(ticket, this.relogio.agoraMs());
  }

  async finalizar(ticket: TicketResumo): Promise<void> {
    const dados: DadosDialogoMotivo = {
      titulo: `Finalizar ticket · ${ticket.codigo}`,
      descricao: 'Descreva o que foi feito para concluir esta demanda.',
      rotuloCampo: 'O que foi feito',
      placeholder: 'Ex.: Caixa conferido, divergência ajustada e comprovante anexado na pasta da filial.',
      rotuloConfirmar: 'Concluir ticket',
      maxLength: 4000,
      linhas: 5,
      erroObrigatorio: 'Descreva o que foi feito.',
    };
    const resolucao = await firstValueFrom(this.dialogo.open(DialogoMotivo, { data: dados }).afterClosed());
    if (!resolucao) {
      return;
    }
    await this.executar(
      ticket.id,
      () => this.tickets.finalizar(ticket.id, resolucao),
      `${ticket.codigo} finalizado.`,
    );
  }

  async sinalizarImpedimento(ticket: TicketResumo): Promise<void> {
    const dados: DadosDialogoMotivo = {
      titulo: `Sinalizar impedimento · ${ticket.codigo}`,
      descricao: 'Explique o que está impedindo o andamento deste ticket.',
      rotuloConfirmar: 'Registrar impedimento',
    };
    const motivo = await firstValueFrom(this.dialogo.open(DialogoMotivo, { data: dados }).afterClosed());
    if (!motivo) {
      return;
    }
    await this.executar(
      ticket.id,
      () => this.tickets.sinalizarImpedimento(ticket.id, motivo),
      `Impedimento registrado em ${ticket.codigo}.`,
    );
  }

  private async executar(id: string, acao: () => Promise<unknown>, mensagem: string): Promise<void> {
    if (this.ocupadoId()) {
      return;
    }
    this.ocupadoId.set(id);
    try {
      await acao();
      this.avisos.open(mensagem, 'OK', { duration: 4000 });
      await this.carregar();
    } catch {
      // Erro exibido pelo interceptor; recarrega para refletir o estado atual.
      await this.carregar();
    } finally {
      this.ocupadoId.set(null);
    }
  }
}
