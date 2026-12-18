import { DatePipe, formatDate } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatDividerModule } from '@angular/material/divider';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { debounceTime, firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { mensagemDeErro } from '../../core/erros';
import { RelogioService } from '../../core/relogio.service';
import { TempoRealService } from '../../core/tempo-real.service';
import { formatarDuracaoMinutos } from '../../dashboard/dashboard.regras';
import {
  DadosDialogoHorarios,
  DialogoHorarios,
  ResultadoDialogoHorarios,
} from '../../tickets/dialogo-horarios';
import { DadosDialogoMotivo, DialogoMotivo } from '../../tickets/dialogo-motivo';
import { DadosDialogoReatribuir, DialogoReatribuir } from '../../tickets/dialogo-reatribuir';
import {
  DadosDialogoTicket,
  DialogoTicket,
  ResponsavelOpcao,
  ResultadoDialogoTicket,
} from '../../tickets/dialogo-ticket';
import {
  EventoTicket,
  ItemChecklist,
  ROTULO_EVENTO,
  ROTULO_PERIODICIDADE,
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  Ticket,
} from '../../tickets/tickets.modelos';
import {
  AcaoTicket,
  acoesDisponiveis,
  calcularMinutosExecucaoAoVivo,
  descreverMudancas,
  formatarCargaResponsavel,
} from '../../tickets/tickets.regras';
import { EdicaoTicket, FilialResumo, TicketsService } from '../../tickets/tickets.service';
import { Usuario } from '../../core/modelos';

interface EventoExibido {
  evento: EventoTicket;
  rotulo: string;
  mudancas: string[];
}

function comentarioNaoVazio(control: AbstractControl<string>): ValidationErrors | null {
  return (control.value ?? '').trim().length > 0 ? null : { required: true };
}

/** Detalhe completo de um ticket: estado, ações permitidas (com If-Match), relato de conclusão, comentários, impedimentos e histórico. */
@Component({
  selector: 'app-ticket-detalhe',
  imports: [
    DatePipe,
    RouterLink,
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatDividerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
  ],
  templateUrl: './ticket-detalhe.html',
  styleUrl: './ticket-detalhe.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TicketDetalhe {
  private readonly tickets = inject(TicketsService);
  private readonly auth = inject(AuthService);
  private readonly dialogo = inject(MatDialog);
  private readonly avisos = inject(MatSnackBar);
  private readonly tempoReal = inject(TempoRealService);
  private readonly relogio = inject(RelogioService);
  private readonly destroyRef = inject(DestroyRef);

  readonly id = input.required<string>();

  readonly rotuloStatus = ROTULO_STATUS;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly rotuloPeriodicidade = ROTULO_PERIODICIDADE;
  readonly formatarDuracao = formatarDuracaoMinutos;

  readonly ticket = signal<Ticket | null>(null);
  readonly historico = signal<EventoTicket[]>([]);
  readonly nomesAuxiliares = signal<Record<string, string>>({});
  private filiaisCache: FilialResumo[] = [];
  private usuariosCache: Usuario[] = [];
  readonly carregando = signal(false);
  readonly executando = signal(false);
  readonly enviandoComentario = signal(false);
  readonly atualizandoChecklist = signal(false);
  readonly naoEncontrado = signal(false);
  readonly erroCarregamento = signal<string | null>(null);

  readonly comentario = new FormControl('', {
    nonNullable: true,
    validators: [comentarioNaoVazio, Validators.maxLength(2000)],
  });
  readonly formComentario = new FormGroup({ texto: this.comentario });
  readonly novoItemChecklist = new FormControl('', {
    nonNullable: true,
    validators: [comentarioNaoVazio, Validators.maxLength(200)],
  });
  readonly formChecklist = new FormGroup({ titulo: this.novoItemChecklist });

  readonly usuarioAtualId = computed(() => this.auth.usuario()?.id ?? null);
  readonly podeComentar = computed(() => {
    const t = this.ticket();
    return Boolean(t && t.status !== 'Cancelado');
  });
  readonly podeMarcarChecklist = computed(() => {
    const t = this.ticket();
    const u = this.auth.usuario();
    if (!t || !u || t.status === 'Concluido' || t.status === 'Cancelado') return false;
    return u.papel === 'Gestora' || u.id === t.responsavelId;
  });
  readonly podeGerenciarChecklist = computed(() => {
    const t = this.ticket();
    return Boolean(t && this.auth.ehGestora() && t.status !== 'Concluido' && t.status !== 'Cancelado');
  });
  readonly checklistConcluidos = computed(() => (this.ticket()?.checklist ?? []).filter((i) => i.concluido).length);
  readonly progressoChecklist = computed(() => {
    const total = this.ticket()?.checklist?.length ?? 0;
    return total === 0 ? 0 : Math.round((this.checklistConcluidos() / total) * 100);
  });

  readonly acoes = computed<readonly AcaoTicket[]>(() => {
    const t = this.ticket();
    const u = this.auth.usuario();
    return t && u ? acoesDisponiveis(t, u) : [];
  });

  readonly minutosExecucaoAtiva = computed<number | null>(() => {
    const t = this.ticket();
    return t ? calcularMinutosExecucaoAoVivo(t, this.relogio.agoraMs()) : null;
  });

  readonly eventos = computed<EventoExibido[]>(() => {
    const t = this.ticket();
    const nomes: Record<string, string> = {
      ...this.nomesAuxiliares(),
      ...(t ? { [t.filialId]: t.filialNome, [t.responsavelId]: t.responsavelNome } : {}),
    };
    const formatarData = (iso: string) => {
      const data = new Date(iso);
      return Number.isNaN(data.getTime()) ? iso : formatDate(data, 'dd/MM/yyyy HH:mm', 'pt-BR');
    };
    return this.historico().map((evento) => ({
      evento,
      rotulo: ROTULO_EVENTO[evento.tipo] ?? evento.tipo,
      mudancas: descreverMudancas(evento.antes, evento.depois, formatarData, nomes),
    }));
  });

  private chamada = 0;
  private nomesCarregados = false;

  constructor() {
    effect(() => {
      const ticketId = this.id();
      void this.carregar(ticketId);
    });

    this.tempoReal.ticketsAlterados$
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe((ev) => {
        const atualId = this.id();
        if (
          (ev.ticketId === atualId || ev.ticketId === '*') &&
          !this.executando() &&
          !this.enviandoComentario() &&
          !this.atualizandoChecklist()
        ) {
          void this.recarregarSilencioso(atualId);
        }
      });
  }

  temAcao(acao: AcaoTicket): boolean {
    return this.acoes().includes(acao);
  }

  async recarregar(): Promise<void> {
    await this.carregar(this.id());
  }

  private async recarregarSilencioso(ticketId: string): Promise<void> {
    try {
      const [ticket, historico] = await Promise.all([this.tickets.obter(ticketId, true), this.tickets.historico(ticketId)]);
      if (this.id() === ticketId) {
        this.ticket.set(ticket);
        this.historico.set(historico);
      }
    } catch {
      // Silencioso em atualizações em segundo plano.
    }
  }

  async iniciar(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    await this.executar(() => this.tickets.iniciar(t.id, t.versao), 'Execução iniciada.');
  }

  async finalizar(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    const resolucao = await this.pedirMotivo({
      titulo: `Finalizar ticket · ${t.codigo}`,
      descricao: 'Descreva o que foi feito para concluir esta demanda.',
      rotuloCampo: 'O que foi feito',
      placeholder: 'Ex.: Caixa conferido, divergência ajustada e comprovante arquivado.',
      valorInicial: t.resolucao ?? '',
      rotuloConfirmar: 'Concluir ticket',
      maxLength: 4000,
      linhas: 5,
      erroObrigatorio: 'Descreva o que foi feito.',
    });
    if (!resolucao) return;
    await this.executar(() => this.tickets.finalizar(t.id, resolucao, t.versao), 'Ticket finalizado.');
  }

  async enviarComentario(): Promise<void> {
    const t = this.ticket();
    this.comentario.markAsTouched();
    if (!t || this.comentario.invalid || this.enviandoComentario()) {
      return;
    }
    const texto = this.comentario.value.trim();
    this.enviandoComentario.set(true);
    try {
      const atualizado = await this.tickets.comentar(t.id, texto);
      this.ticket.set(atualizado);
      this.comentario.reset('');
      this.avisos.open('Comentário registrado.', 'OK', { duration: 3500 });
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.enviandoComentario.set(false);
    }
  }

  aoPressionarTeclaComentario(evento: KeyboardEvent): void {
    if ((evento.ctrlKey || evento.metaKey) && evento.key === 'Enter') {
      evento.preventDefault();
      void this.enviarComentario();
    }
  }

  async adicionarSubtarefa(): Promise<void> {
    const t = this.ticket();
    this.novoItemChecklist.markAsTouched();
    if (!t || this.novoItemChecklist.invalid || this.atualizandoChecklist()) return;
    const titulo = this.novoItemChecklist.value.trim();
    this.atualizandoChecklist.set(true);
    try {
      const atualizado = await this.tickets.adicionarItemChecklist(t.id, titulo);
      this.ticket.set(atualizado);
      this.novoItemChecklist.reset('');
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.atualizandoChecklist.set(false);
    }
  }

  async alternarSubtarefa(item: ItemChecklist, concluido: boolean): Promise<void> {
    const t = this.ticket();
    if (!t || this.atualizandoChecklist()) return;
    this.atualizandoChecklist.set(true);
    try {
      const atualizado = await this.tickets.alternarItemChecklist(t.id, item.id, concluido);
      this.ticket.set(atualizado);
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.atualizandoChecklist.set(false);
    }
  }

  async removerSubtarefa(item: ItemChecklist): Promise<void> {
    const t = this.ticket();
    if (!t || this.atualizandoChecklist()) return;
    this.atualizandoChecklist.set(true);
    try {
      const atualizado = await this.tickets.removerItemChecklist(t.id, item.id);
      this.ticket.set(atualizado);
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.atualizandoChecklist.set(false);
    }
  }

  async retomar(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    await this.executar(() => this.tickets.retomar(t.id, t.versao), 'Execução retomada.');
  }

  async pausar(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    await this.executar(() => this.tickets.pausar(t.id, t.versao), 'Execução pausada.');
  }

  async retomarPausa(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    await this.executar(() => this.tickets.retomarPausa(t.id, t.versao), 'Foco retomado.');
  }

  async sinalizarImpedimento(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    const motivo = await this.pedirMotivo({
      titulo: `Sinalizar impedimento · ${t.codigo}`,
      descricao: 'Informe o motivo que está impedindo a execução deste ticket.',
      rotuloConfirmar: 'Registrar impedimento',
    });
    if (!motivo) return;
    await this.executar(() => this.tickets.sinalizarImpedimento(t.id, motivo, t.versao), 'Impedimento registrado.');
  }

  async ajustarHorarios(): Promise<void> {
    const t = this.ticket();
    if (!t?.iniciadoEm) return;
    const dados: DadosDialogoHorarios = {
      iniciadoEm: t.iniciadoEm,
      finalizadoEm: t.finalizadoEm,
      concluido: t.status === 'Concluido',
    };
    const resultado = await firstValueFrom(
      this.dialogo.open<DialogoHorarios, DadosDialogoHorarios, ResultadoDialogoHorarios | null>(DialogoHorarios, {
        data: dados,
      }).afterClosed(),
    );
    if (!resultado) return;
    await this.executar(
      () => this.tickets.ajustarHorarios(t.id, resultado.inicio, resultado.fim, resultado.motivo, t.versao),
      'Horários ajustados.',
    );
  }

  async editar(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    const resultado = await firstValueFrom(
      this.dialogo
        .open<DialogoTicket, DadosDialogoTicket, ResultadoDialogoTicket | null>(DialogoTicket, {
          data: { ticket: t },
        })
        .afterClosed(),
    );
    if (!resultado) return;
    await this.executar(() => this.tickets.editar(t.id, resultado as EdicaoTicket, t.versao), 'Ticket atualizado.');
  }

  async reatribuir(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    if (!this.nomesCarregados) {
      await this.carregarNomesAuxiliares();
    }
    const cargas = await this.tickets.listarCargaUsuarios().catch(() => []);
    const mapaCarga = new Map(cargas.map((c) => [c.usuarioId, c]));
    const filiaisAtivas = new Map(this.filiaisCache.filter((f) => f.ativa).map((f) => [f.id, f.nome]));
    const opcoes: ResponsavelOpcao[] = this.usuariosCache
      .filter((u) => u.papel === 'Funcionario' && u.ativo && u.id !== t.responsavelId && u.filialId && filiaisAtivas.has(u.filialId))
      .map((u) => ({
        id: u.id,
        nome: u.nome,
        filialNome: filiaisAtivas.get(u.filialId!)!,
        resumoCarga: formatarCargaResponsavel(mapaCarga.get(u.id)),
      }));

    const novoResponsavelId = await firstValueFrom(
      this.dialogo
        .open<DialogoReatribuir, DadosDialogoReatribuir, string | null>(DialogoReatribuir, {
          data: { codigo: t.codigo, responsavelAtualNome: t.responsavelNome, opcoes },
        })
        .afterClosed(),
    );
    if (!novoResponsavelId) return;
    await this.executar(() => this.tickets.reatribuir(t.id, novoResponsavelId, t.versao), 'Ticket reatribuído.');
  }

  async cancelar(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    const motivo = await this.pedirMotivo({
      titulo: `Cancelar ticket · ${t.codigo}`,
      descricao: 'Tickets cancelados não podem ser reabertos. Informe o motivo do cancelamento.',
      rotuloConfirmar: 'Confirmar cancelamento',
    });
    if (!motivo) return;
    await this.executar(() => this.tickets.cancelar(t.id, motivo, t.versao), 'Ticket cancelado.');
  }

  async reabrir(): Promise<void> {
    const t = this.ticket();
    if (!t) return;
    const motivo = await this.pedirMotivo({
      titulo: `Reabrir ticket · ${t.codigo}`,
      descricao: 'O ticket voltará para "Em andamento". Informe o motivo da reabertura.',
      rotuloConfirmar: 'Confirmar reabertura',
    });
    if (!motivo) return;
    await this.executar(() => this.tickets.reabrir(t.id, motivo, t.versao), 'Ticket reaberto.');
  }

  private pedirMotivo(dados: DadosDialogoMotivo): Promise<string | null | undefined> {
    return firstValueFrom(this.dialogo.open<DialogoMotivo, DadosDialogoMotivo, string | null>(DialogoMotivo, { data: dados }).afterClosed());
  }

  private async executar(acao: () => Promise<Ticket>, mensagem: string): Promise<void> {
    const atual = this.ticket();
    if (!atual || this.executando()) {
      return;
    }
    this.executando.set(true);
    try {
      const atualizado = await acao();
      this.ticket.set(atualizado);
      this.historico.set(await this.tickets.historico(atualizado.id));
      this.avisos.open(mensagem, 'OK', { duration: 4000 });
    } catch (erro: unknown) {
      if (erro instanceof HttpErrorResponse && erro.status === 409) {
        await this.carregar(atual.id);
      }
    } finally {
      this.executando.set(false);
    }
  }

  private async carregar(ticketId: string): Promise<void> {
    const numero = ++this.chamada;
    this.carregando.set(true);
    this.naoEncontrado.set(false);
    this.erroCarregamento.set(null);
    this.comentario.reset('');

    if (this.auth.ehGestora() && !this.nomesCarregados) {
      void this.carregarNomesAuxiliares();
    }

    try {
      const ticket = await this.tickets.obter(ticketId, true);
      if (numero !== this.chamada) return;
      this.ticket.set(ticket);
      const historico = await this.tickets.historico(ticketId);
      if (numero !== this.chamada) return;
      this.historico.set(historico);
    } catch (erro: unknown) {
      if (numero !== this.chamada) return;
      this.ticket.set(null);
      this.historico.set([]);
      if (erro instanceof HttpErrorResponse && erro.status === 404) {
        this.naoEncontrado.set(true);
      } else if (erro instanceof HttpErrorResponse) {
        this.erroCarregamento.set(mensagemDeErro(erro.status, erro.error));
      } else {
        this.erroCarregamento.set('Não foi possível carregar o ticket.');
      }
    } finally {
      if (numero === this.chamada) {
        this.carregando.set(false);
      }
    }
  }

  private async carregarNomesAuxiliares(): Promise<void> {
    this.nomesCarregados = true;
    try {
      const [filiais, usuarios] = await Promise.all([this.tickets.listarFiliais(), this.tickets.listarUsuarios()]);
      this.filiaisCache = filiais;
      this.usuariosCache = usuarios;
      const mapa: Record<string, string> = {};
      for (const f of filiais) mapa[f.id] = f.nome;
      for (const u of usuarios) mapa[u.id] = u.nome;
      this.nomesAuxiliares.set(mapa);
    } catch {
      this.nomesCarregados = false;
    }
  }
}
