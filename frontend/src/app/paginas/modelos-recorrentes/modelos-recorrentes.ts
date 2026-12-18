import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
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
import { formatarDuracaoMinutos } from '../../dashboard/dashboard.regras';
import { DadosDialogoReatribuir, DialogoReatribuir } from '../../tickets/dialogo-reatribuir';
import { ResponsavelOpcao } from '../../tickets/dialogo-ticket';
import { ROTULO_PRIORIDADE } from '../../tickets/tickets.modelos';
import { formatarCargaResponsavel } from '../../tickets/tickets.regras';
import { DadosDialogoModelo, DialogoModelo, ResultadoDialogoModelo } from './dialogo-modelo';

/** Gestão de modelos recorrentes (gestora): cadastro com prévia ao vivo, pausar/ativar, reatribuir e "Gerar agora". */
@Component({
  selector: 'app-modelos-recorrentes',
  imports: [
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatIconModule,
    MatProgressBarModule,
    MatSelectModule,
  ],
  templateUrl: './modelos-recorrentes.html',
  styleUrl: './modelos-recorrentes.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModelosRecorrentes implements OnInit {
  private readonly modelosApi = inject(ModelosService);
  private readonly filiaisApi = inject(FiliaisService);
  private readonly usuariosApi = inject(UsuariosService);
  private readonly dialogo = inject(MatDialog);
  private readonly avisos = inject(MatSnackBar);

  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly descreverRegra = descreverRegra;
  readonly descreverPrazo = descreverPrazo;
  readonly formatarDuracao = formatarDuracaoMinutos;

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

  mudarFiltroFilial(filialId: string | null): void {
    this.filtroFilial.set(filialId);
    void this.recarregarModelos();
  }

  mudarFiltroResponsavel(responsavelId: string | null): void {
    this.filtroResponsavel.set(responsavelId);
    void this.recarregarModelos();
  }

  mudarFiltroAtivo(valor: 'todos' | 'ativos' | 'pausados'): void {
    this.filtroAtivo.set(valor);
    void this.recarregarModelos();
  }

  formatarDataIso(dataIso: string): string {
    const [ano, mes, dia] = dataIso.split('-');
    return ano && mes && dia ? `${dia}/${mes}/${ano}` : dataIso;
  }

  async novoModelo(): Promise<void> {
    const responsaveis = await this.opcoesResponsaveisAtivos();
    if (responsaveis.length === 0) {
      this.avisos.open('Cadastre ao menos uma filial ativa e um funcionário ativo antes de criar modelos.', 'OK', {
        duration: 6000,
      });
      return;
    }

    const resultado = await firstValueFrom(
      this.dialogo
        .open<DialogoModelo, DadosDialogoModelo, ResultadoDialogoModelo | null>(DialogoModelo, {
          data: { responsaveis },
          maxWidth: '94vw',
        })
        .afterClosed(),
    );
    if (!resultado) return;
    try {
      const criado = await this.modelosApi.criar(resultado as CriarModelo);
      this.avisos.open(`Modelo "${criado.titulo}" criado.`, 'OK', { duration: 4000 });
      await this.recarregarModelos();
    } catch {
      // Erro exibido pelo interceptor.
    }
  }

  async editar(modelo: ModeloRecorrente): Promise<void> {
    const resultado = await firstValueFrom(
      this.dialogo
        .open<DialogoModelo, DadosDialogoModelo, ResultadoDialogoModelo | null>(DialogoModelo, {
          data: { modelo },
          maxWidth: '94vw',
        })
        .afterClosed(),
    );
    if (!resultado) return;
    this.ocupadoId.set(modelo.id);
    try {
      await this.modelosApi.atualizar(modelo.id, resultado as ConfiguracaoModelo);
      this.avisos.open('Modelo atualizado.', 'OK', { duration: 4000 });
      await this.recarregarModelos();
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.ocupadoId.set(null);
    }
  }

  async reatribuir(modelo: ModeloRecorrente): Promise<void> {
    const opcoes = (await this.opcoesResponsaveisAtivos()).filter((r) => r.id !== modelo.responsavelId);
    const novoId = await firstValueFrom(
      this.dialogo
        .open<DialogoReatribuir, DadosDialogoReatribuir, string | null>(DialogoReatribuir, {
          data: { codigo: modelo.titulo, responsavelAtualNome: modelo.responsavelNome, opcoes },
        })
        .afterClosed(),
    );
    if (!novoId) return;
    this.ocupadoId.set(modelo.id);
    try {
      await this.modelosApi.reatribuir(modelo.id, novoId);
      this.avisos.open('Modelo reatribuído.', 'OK', { duration: 4000 });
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
        this.avisos.open(`Modelo "${modelo.titulo}" pausado.`, 'OK', { duration: 4000 });
      } else {
        await this.modelosApi.ativar(modelo.id);
        this.avisos.open(`Modelo "${modelo.titulo}" ativado.`, 'OK', { duration: 4000 });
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
      this.avisos.open(texto, 'OK', { duration: 5000 });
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
