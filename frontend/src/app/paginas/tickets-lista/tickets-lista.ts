import { DatePipe, formatDate } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  buildKuiCsv,
  downloadKuiCsv,
  KuiBadge,
  KuiButton,
  KuiCard,
  KuiCheckbox,
  KuiEmptyState,
  KuiFormField,
  KuiIcon,
  KuiInput,
  KuiMultiSelect,
  KuiPaginator,
  KuiProgressBar,
  KuiSelectOption,
  KuiToastService,
} from '@kauhan/ui';
import { debounceTime, distinctUntilChanged } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { Usuario } from '../../core/modelos';
import { TempoRealService } from '../../core/tempo-real.service';
import { hojeIsoLocal } from '../../modelos/modelos.regras';
import { DialogoTicket, ResponsavelOpcao, ResultadoDialogoTicket } from '../../tickets/dialogo-ticket';
import {
  Pagina,
  PERIODICIDADES,
  Periodicidade,
  PRIORIDADES,
  Prioridade,
  ROTULO_PERIODICIDADE,
  ROTULO_PRIORIDADE,
  ROTULO_STATUS,
  STATUS,
  StatusTicket,
  TicketResumo,
} from '../../tickets/tickets.modelos';
import { FILTRO_VAZIO, filtroDaUrl, FiltroLista, filtroParaUrl, formatarCargaResponsavel } from '../../tickets/tickets.regras';
import { FilialResumo, NovoTicket, TicketsService } from '../../tickets/tickets.service';
import { prioridadeParaTomKui, statusParaTomKui } from '../../tickets/tons-kui';

const PAGINA_VAZIA: Pagina<TicketResumo> = { itens: [], pagina: 1, tamanhoPagina: 20, total: 0, totalPaginas: 0 };

/** Lista de tickets (@kauhan/ui) com filtros refletidos na URL, paginação no servidor e exportação CSV/PDF. */
@Component({
  selector: 'app-tickets-lista',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    RouterLink,
    KuiBadge,
    KuiButton,
    KuiIcon,
    KuiCard,
    KuiCheckbox,
    KuiEmptyState,
    KuiFormField,
    KuiInput,
    KuiMultiSelect,
    KuiPaginator,
    KuiProgressBar,
    DialogoTicket,
  ],
  templateUrl: './tickets-lista.html',
  styleUrl: './tickets-lista.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TicketsLista implements OnInit {
  private readonly tickets = inject(TicketsService);
  private readonly auth = inject(AuthService);
  private readonly avisos = inject(KuiToastService);
  private readonly rota = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly tempoReal = inject(TempoRealService);

  readonly ehGestora = this.auth.ehGestora;
  readonly tomStatus = statusParaTomKui;
  readonly tomPrioridade = prioridadeParaTomKui;

  readonly opcoesStatus: readonly KuiSelectOption[] = STATUS.map((s) => ({ value: s, label: ROTULO_STATUS[s] }));
  readonly opcoesPrioridade: readonly KuiSelectOption[] = PRIORIDADES.map((p) => ({
    value: p,
    label: ROTULO_PRIORIDADE[p],
  }));
  readonly opcoesPeriodicidade: readonly KuiSelectOption[] = PERIODICIDADES.map((p) => ({
    value: p,
    label: ROTULO_PERIODICIDADE[p],
  }));

  readonly buscaCtrl = new FormControl('', { nonNullable: true });

  readonly filtro = signal<FiltroLista>(FILTRO_VAZIO);
  readonly pagina = signal<Pagina<TicketResumo>>(PAGINA_VAZIA);
  readonly filiais = signal<FilialResumo[]>([]);
  readonly funcionarios = signal<Usuario[]>([]);
  readonly carregando = signal(false);
  readonly exportando = signal(false);

  readonly modalNovoAberto = signal(false);
  readonly responsaveisNovo = signal<ResponsavelOpcao[]>([]);

  readonly temFiltrosAtivos = computed(() => {
    const f = this.filtro();
    return Boolean(
      f.busca ||
        f.status.length ||
        f.prioridade.length ||
        f.periodicidade.length ||
        f.filialId ||
        f.responsavelId ||
        f.de ||
        f.ate ||
        f.atrasados,
    );
  });

  private chamada = 0;

  ngOnInit(): void {
    if (this.ehGestora()) {
      void this.carregarOpcoes();
    }

    this.rota.queryParams.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      const lido = filtroDaUrl(params);
      this.filtro.set(lido);
      if (this.buscaCtrl.value !== lido.busca) {
        this.buscaCtrl.setValue(lido.busca, { emitEvent: false });
      }
      void this.carregar(lido);
    });

    this.buscaCtrl.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe((busca) => {
        if (busca.trim() !== this.filtro().busca.trim()) {
          this.atualizarFiltro({ busca: busca.trim() });
        }
      });

    this.tempoReal.ticketsAlterados$
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        void this.carregar(this.filtro());
      });
  }

  aplicarBuscaAgora(): void {
    this.atualizarFiltro({ busca: this.buscaCtrl.value.trim() });
  }

  atualizarStatus(valores: readonly string[]): void {
    this.atualizarFiltro({ status: [...valores] as StatusTicket[] });
  }

  atualizarPrioridade(valores: readonly string[]): void {
    this.atualizarFiltro({ prioridade: [...valores] as Prioridade[] });
  }

  atualizarPeriodicidade(valores: readonly string[]): void {
    this.atualizarFiltro({ periodicidade: [...valores] as Periodicidade[] });
  }

  atualizarFilial(evento: Event): void {
    const filialId = (evento.target as HTMLSelectElement).value;
    this.atualizarFiltro({ filialId: filialId || null });
  }

  atualizarResponsavel(evento: Event): void {
    const responsavelId = (evento.target as HTMLSelectElement).value;
    this.atualizarFiltro({ responsavelId: responsavelId || null });
  }

  atualizarDe(evento: Event): void {
    const de = (evento.target as HTMLInputElement).value;
    this.atualizarFiltro({ de: de || null });
  }

  atualizarAte(evento: Event): void {
    const ate = (evento.target as HTMLInputElement).value;
    this.atualizarFiltro({ ate: ate || null });
  }

  atualizarAtrasados(atrasados: boolean): void {
    this.atualizarFiltro({ atrasados });
  }

  limparFiltros(): void {
    this.buscaCtrl.setValue('', { emitEvent: false });
    void this.router.navigate([], { relativeTo: this.rota, queryParams: {} });
  }

  mudarPagina(novaPagina: number): void {
    const novo: FiltroLista = {
      ...this.filtro(),
      pagina: novaPagina,
    };
    void this.router.navigate([], { relativeTo: this.rota, queryParams: filtroParaUrl(novo) });
  }

  abrir(ticket: TicketResumo): void {
    void this.router.navigate(['/tickets', ticket.id]);
  }

  async novoTicket(): Promise<void> {
    if (this.filiais().length === 0 || this.funcionarios().length === 0) {
      await this.carregarOpcoes();
    }
    const cargas = await this.tickets.listarCargaUsuarios().catch(() => []);
    const mapaCarga = new Map(cargas.map((c) => [c.usuarioId, c]));
    const filiaisAtivas = new Map(this.filiais().filter((f) => f.ativa).map((f) => [f.id, f.nome]));
    const responsaveis: ResponsavelOpcao[] = this.funcionarios()
      .filter((u) => u.ativo && u.filialId && filiaisAtivas.has(u.filialId))
      .map((u) => ({
        id: u.id,
        nome: u.nome,
        filialNome: filiaisAtivas.get(u.filialId!)!,
        resumoCarga: formatarCargaResponsavel(mapaCarga.get(u.id)),
      }));

    if (responsaveis.length === 0) {
      this.avisos.warning('Cadastre ao menos uma filial ativa e um funcionário ativo antes de criar tickets.');
      return;
    }

    this.responsaveisNovo.set(responsaveis);
    this.modalNovoAberto.set(true);
  }

  async salvarNovoTicket(resultado: ResultadoDialogoTicket): Promise<void> {
    try {
      const criado = await this.tickets.criar(resultado as NovoTicket);
      this.avisos.success(`${criado.codigo} criado.`);
      await this.carregar(this.filtro());
    } catch {
      // Erro tratado pelo interceptor.
    }
  }

  rotuloDeStatus(status: StatusTicket): string {
    return ROTULO_STATUS[status];
  }

  rotuloDePrioridade(prioridade: Prioridade): string {
    return ROTULO_PRIORIDADE[prioridade];
  }

  rotuloDePeriodicidade(periodicidade: Periodicidade): string {
    return ROTULO_PERIODICIDADE[periodicidade];
  }

  imprimir(): void {
    window.print();
  }

  async exportarCsv(): Promise<void> {
    if (this.exportando()) return;
    this.exportando.set(true);
    try {
      const base = this.filtro();
      const itens: TicketResumo[] = [];
      let paginaAtual = 1;
      const maxPaginas = 5;

      while (paginaAtual <= maxPaginas) {
        const resp = await this.tickets.listar({ ...base, pagina: paginaAtual, tamanhoPagina: 100 });
        itens.push(...resp.itens);
        if (paginaAtual >= resp.totalPaginas || resp.itens.length === 0) {
          break;
        }
        paginaAtual++;
      }

      const fmtData = (iso: string | null | undefined) => (iso ? formatDate(iso, 'dd/MM/yyyy HH:mm', 'pt-BR') : '');
      const cabecalhos = [
        'Código',
        'Título',
        'Status',
        'Atrasado',
        'Prioridade',
        'Periodicidade',
        'Filial',
        'Responsável',
        'Prazo',
        'Tempo estimado (min)',
        'Checklist',
        'Criado em',
        'Iniciado em',
        'Finalizado em',
      ];
      const linhas = itens.map((t) => [
        t.codigo,
        t.titulo,
        `${this.rotuloDeStatus(t.status)}${t.emPausa ? ' (Pausado)' : ''}`,
        t.atrasado ? 'Sim' : 'Não',
        this.rotuloDePrioridade(t.prioridade),
        this.rotuloDePeriodicidade(t.periodicidade),
        t.filialNome,
        t.responsavelNome,
        fmtData(t.prazo),
        t.tempoEstimadoMinutos ?? '',
        (t.checklistTotal ?? 0) > 0 ? `${t.checklistConcluidos ?? 0}/${t.checklistTotal}` : '',
        fmtData(t.criadoEm),
        fmtData(t.iniciadoEm),
        fmtData(t.finalizadoEm),
      ]);

      downloadKuiCsv(`tickets-${hojeIsoLocal()}.csv`, buildKuiCsv(cabecalhos, linhas));
      this.avisos.success(`Relatório CSV exportado (${itens.length} ${itens.length === 1 ? 'ticket' : 'tickets'}).`);
    } finally {
      this.exportando.set(false);
    }
  }

  private atualizarFiltro(parcial: Partial<FiltroLista>): void {
    const novo: FiltroLista = { ...this.filtro(), ...parcial, pagina: 1 };
    void this.router.navigate([], { relativeTo: this.rota, queryParams: filtroParaUrl(novo) });
  }

  private async carregar(filtro: FiltroLista): Promise<void> {
    const id = ++this.chamada;
    this.carregando.set(true);
    try {
      const resultado = await this.tickets.listar(filtro);
      if (id === this.chamada) {
        this.pagina.set(resultado);
      }
    } finally {
      if (id === this.chamada) {
        this.carregando.set(false);
      }
    }
  }

  private async carregarOpcoes(): Promise<void> {
    try {
      const [filiais, usuarios] = await Promise.all([this.tickets.listarFiliais(), this.tickets.listarUsuarios()]);
      this.filiais.set(filiais);
      this.funcionarios.set(usuarios.filter((u) => u.papel === 'Funcionario'));
    } catch {
      // Filtros continuam utilizáveis mesmo se as opções auxiliares falharem.
    }
  }
}
