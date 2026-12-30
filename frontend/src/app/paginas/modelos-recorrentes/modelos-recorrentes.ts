import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import {
  formatKuiDurationMinutes,
  KuiBadge,
  KuiButton,
  KuiCallout,
  KuiCard,
  KuiEmptyState,
  KuiFormField,
  KuiIcon,
  KuiInput,
  KuiProgressBar,
  KuiToastService,
} from '@kauhan/ui';
import { FilialResumo } from '../../admin/admin.modelos';
import { FiliaisService } from '../../admin/filiais.service';
import { UsuariosService } from '../../admin/usuarios.service';
import { Usuario } from '../../core/modelos';
import {
  ConfiguracaoModelo,
  CriarModelo,
  ModeloRecorrente,
  ResultadoGeracao,
} from '../../modelos/modelos.modelos';
import { descreverPrazo, descreverRegra } from '../../modelos/modelos.regras';
import { ModelosService } from '../../modelos/modelos.service';
import { ModalReatribuir } from '../../tickets/dialogo-reatribuir';
import { ResponsavelOpcao } from '../../tickets/dialogo-ticket';
import { ROTULO_PRIORIDADE } from '../../tickets/tickets.modelos';
import { formatarCargaResponsavel } from '../../tickets/tickets.regras';
import { prioridadeParaTomKui } from '../../tickets/tons-kui';
import { DialogoModelo, ResultadoDialogoModelo } from './dialogo-modelo';

/** Gestão de modelos recorrentes (gestora) usando @kauhan/ui. */
@Component({
  selector: 'app-modelos-recorrentes',
  imports: [
    KuiBadge,
    KuiButton,
    KuiCallout,
    KuiCard,
    KuiEmptyState,
    KuiFormField,
    KuiIcon,
    KuiInput,
    KuiProgressBar,
    DialogoModelo,
    ModalReatribuir,
  ],
  templateUrl: './modelos-recorrentes.html',
  styleUrl: './modelos-recorrentes.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModelosRecorrentes implements OnInit {
  private readonly modelosApi = inject(ModelosService);
  private readonly filiaisApi = inject(FiliaisService);
  private readonly usuariosApi = inject(UsuariosService);
  private readonly avisos = inject(KuiToastService);

  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly tomPrioridade = prioridadeParaTomKui;
  readonly descreverRegra = descreverRegra;
  readonly descreverPrazo = descreverPrazo;
  readonly formatarDuracao = formatKuiDurationMinutes;

  readonly modelos = signal<ModeloRecorrente[]>([]);
  readonly filiais = signal<FilialResumo[]>([]);
  readonly funcionarios = signal<Usuario[]>([]);
  readonly filtroFilial = signal<string | null>(null);
  readonly filtroResponsavel = signal<string | null>(null);
  readonly filtroAtivo = signal<'todos' | 'ativos' | 'pausados'>('todos');
  readonly carregando = signal(false);
  readonly gerando = signal(false);
  readonly ocupadoId = signal<string | null>(null);
  readonly ultimoResultado = signal<ResultadoGeracao | null>(null);

  readonly modalModeloAberto = signal(false);
  readonly modeloEmEdicao = signal<ModeloRecorrente | null>(null);
  readonly responsaveisModal = signal<ResponsavelOpcao[]>([]);

  readonly modalReatribuirAberto = signal(false);
  readonly modeloReatribuindo = signal<ModeloRecorrente | null>(null);
  readonly opcoesReatribuir = signal<ResponsavelOpcao[]>([]);

  ngOnInit(): void {
    void this.carregarTudo();
  }

  async carregarTudo(): Promise<void> {
    this.carregando.set(true);
    try {
      const [filiais, usuarios, modelos] = await Promise.all([
        this.filiaisApi.listar(),
        this.usuariosApi.listar(),
        this.listarFiltrado(),
      ]);
      this.filiais.set(filiais);
      this.funcionarios.set(usuarios.filter((u) => u.papel === 'Funcionario'));
      this.modelos.set(modelos);
    } finally {
      this.carregando.set(false);
    }
  }

  async recarregarModelos(): Promise<void> {
    this.carregando.set(true);
    try {
      this.modelos.set(await this.listarFiltrado());
    } finally {
      this.carregando.set(false);
    }
  }

  mudarFiltroFilial(evento: Event): void {
    const filialId = (evento.target as HTMLSelectElement).value;
    this.filtroFilial.set(filialId || null);
    void this.recarregarModelos();
  }

  mudarFiltroResponsavel(evento: Event): void {
    const responsavelId = (evento.target as HTMLSelectElement).value;
    this.filtroResponsavel.set(responsavelId || null);
    void this.recarregarModelos();
  }

  mudarFiltroAtivo(evento: Event): void {
    const valor = (evento.target as HTMLSelectElement).value;
    if (valor === 'todos' || valor === 'ativos' || valor === 'pausados') {
      this.filtroAtivo.set(valor);
      void this.recarregarModelos();
    }
  }

  formatarDataIso(dataIso: string): string {
    const [ano, mes, dia] = dataIso.split('-');
    return ano && mes && dia ? `${dia}/${mes}/${ano}` : dataIso;
  }

  async novoModelo(): Promise<void> {
    const responsaveis = await this.opcoesResponsaveisAtivos();
    if (responsaveis.length === 0) {
      this.avisos.warning('Cadastre ao menos uma filial ativa e um funcionário ativo antes de criar modelos.');
      return;
    }
    this.modeloEmEdicao.set(null);
    this.responsaveisModal.set(responsaveis);
    this.modalModeloAberto.set(true);
  }

  editar(modelo: ModeloRecorrente): void {
    this.modeloEmEdicao.set(modelo);
    this.modalModeloAberto.set(true);
  }

  async salvarModelo(resultado: ResultadoDialogoModelo): Promise<void> {
    const editando = this.modeloEmEdicao();
    if (editando) {
      this.ocupadoId.set(editando.id);
      try {
        await this.modelosApi.atualizar(editando.id, resultado as ConfiguracaoModelo);
        this.avisos.success('Modelo atualizado.');
        await this.recarregarModelos();
      } catch {
        // Erro exibido pelo interceptor.
      } finally {
        this.ocupadoId.set(null);
      }
      return;
    }

    try {
      const criado = await this.modelosApi.criar(resultado as CriarModelo);
      this.avisos.success(`Modelo "${criado.titulo}" criado.`);
      await this.recarregarModelos();
    } catch {
      // Erro exibido pelo interceptor.
    }
  }

  async reatribuir(modelo: ModeloRecorrente): Promise<void> {
    const opcoes = (await this.opcoesResponsaveisAtivos()).filter((r) => r.id !== modelo.responsavelId);
    this.modeloReatribuindo.set(modelo);
    this.opcoesReatribuir.set(opcoes);
    this.modalReatribuirAberto.set(true);
  }

  async confirmarReatribuir(novoId: string): Promise<void> {
    const modelo = this.modeloReatribuindo();
    if (!modelo) return;
    this.ocupadoId.set(modelo.id);
    try {
      await this.modelosApi.reatribuir(modelo.id, novoId);
      this.avisos.success('Modelo reatribuído.');
      await this.recarregarModelos();
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.ocupadoId.set(null);
    }
  }

  async alternarAtivo(modelo: ModeloRecorrente): Promise<void> {
    this.ocupadoId.set(modelo.id);
    try {
      if (modelo.ativo) {
        await this.modelosApi.pausar(modelo.id);
        this.avisos.info(`Modelo "${modelo.titulo}" pausado.`);
      } else {
        await this.modelosApi.ativar(modelo.id);
        this.avisos.success(`Modelo "${modelo.titulo}" ativado.`);
      }
      await this.recarregarModelos();
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.ocupadoId.set(null);
    }
  }

  async gerarAgora(): Promise<void> {
    if (this.gerando()) return;
    this.gerando.set(true);
    try {
      const resultado = await this.modelosApi.gerarAgora();
      this.ultimoResultado.set(resultado);
      const avaliados = `${resultado.modelosAvaliados} ${resultado.modelosAvaliados === 1 ? 'modelo avaliado' : 'modelos avaliados'}`;
      const texto =
        resultado.ticketsGerados === 0
          ? `Nenhum ticket pendente para gerar (${avaliados}).`
          : `${resultado.ticketsGerados} ${resultado.ticketsGerados === 1 ? 'ticket gerado' : 'tickets gerados'} (${avaliados}).`;
      this.avisos.info(texto);
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.gerando.set(false);
    }
  }

  private async opcoesResponsaveisAtivos(): Promise<ResponsavelOpcao[]> {
    if (this.filiais().length === 0 || this.funcionarios().length === 0) {
      const [filiais, usuarios] = await Promise.all([this.filiaisApi.listar(), this.usuariosApi.listar()]);
      this.filiais.set(filiais);
      this.funcionarios.set(usuarios.filter((u) => u.papel === 'Funcionario'));
    }
    const cargas = await this.usuariosApi.listarCarga().catch(() => []);
    const mapaCarga = new Map(cargas.map((c) => [c.usuarioId, c]));
    const filiaisAtivas = new Map(this.filiais().filter((f) => f.ativa).map((f) => [f.id, f.nome]));
    return this.funcionarios()
      .filter((u) => u.ativo && u.filialId && filiaisAtivas.has(u.filialId))
      .map((u) => ({
        id: u.id,
        nome: u.nome,
        filialNome: filiaisAtivas.get(u.filialId!)!,
        resumoCarga: formatarCargaResponsavel(mapaCarga.get(u.id)),
      }));
  }

  private listarFiltrado(): Promise<ModeloRecorrente[]> {
    const ativo = this.filtroAtivo() === 'todos' ? undefined : this.filtroAtivo() === 'ativos';
    return this.modelosApi.listar({
      filialId: this.filtroFilial(),
      responsavelId: this.filtroResponsavel(),
      ativo,
    });
  }
}
