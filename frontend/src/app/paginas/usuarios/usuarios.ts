import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import {
  KuiBadge,
  KuiButton,
  KuiCard,
  KuiEmptyState,
  KuiFormField,
  KuiIcon,
  KuiIconButton,
  KuiInput,
  KuiProgressBar,
  KuiToastService,
} from '@kauhan/ui';
import { AlteracaoUsuario, FilialResumo, NovoUsuario } from '../../admin/admin.modelos';
import { FiliaisService } from '../../admin/filiais.service';
import { UsuariosService } from '../../admin/usuarios.service';
import { AuthService } from '../../core/auth.service';
import { Usuario } from '../../core/modelos';
import { rotuloDoPapel } from '../../core/navegacao';
import { DialogoRedefinirSenha } from './dialogo-redefinir-senha';
import { DialogoUsuario, ResultadoDialogoUsuario } from './dialogo-usuario';

/** Gestão de usuários (gestora) usando @kauhan/ui. */
@Component({
  selector: 'app-usuarios',
  imports: [
    KuiBadge,
    KuiButton,
    KuiCard,
    KuiEmptyState,
    KuiFormField,
    KuiIcon,
    KuiIconButton,
    KuiInput,
    KuiProgressBar,
    DialogoUsuario,
    DialogoRedefinirSenha,
  ],
  templateUrl: './usuarios.html',
  styleUrl: './usuarios.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Usuarios implements OnInit {
  private readonly usuariosApi = inject(UsuariosService);
  private readonly filiaisApi = inject(FiliaisService);
  private readonly auth = inject(AuthService);
  private readonly avisos = inject(KuiToastService);

  readonly usuarioLogadoId = computed(() => this.auth.usuario()?.id ?? null);

  readonly usuarios = signal<Usuario[]>([]);
  readonly filiais = signal<FilialResumo[]>([]);
  readonly filtroFilial = signal<string | null>(null);
  readonly filtroAtivo = signal<'todos' | 'ativos' | 'inativos'>('todos');
  readonly carregando = signal(false);
  readonly ocupadoId = signal<string | null>(null);

  readonly modalUsuarioAberto = signal(false);
  readonly usuarioEmEdicao = signal<Usuario | null>(null);

  readonly modalRedefinirAberto = signal(false);
  readonly usuarioRedefinindo = signal<Usuario | null>(null);

  readonly filiaisAtivas = computed(() => this.filiais().filter((f) => f.ativa));

  readonly nomesFiliais = computed(() => {
    const mapa = new Map<string, string>();
    for (const f of this.filiais()) mapa.set(f.id, f.nome);
    return mapa;
  });

  ngOnInit(): void {
    void this.carregarTudo();
  }

  async carregarTudo(): Promise<void> {
    this.carregando.set(true);
    try {
      const [filiais, usuarios] = await Promise.all([this.filiaisApi.listar(), this.listarFiltrado()]);
      this.filiais.set(filiais);
      this.usuarios.set(usuarios);
    } finally {
      this.carregando.set(false);
    }
  }

  async recarregarUsuarios(): Promise<void> {
    this.carregando.set(true);
    try {
      this.usuarios.set(await this.listarFiltrado());
    } finally {
      this.carregando.set(false);
    }
  }

  mudarFiltroFilial(evento: Event): void {
    const filialId = (evento.target as HTMLSelectElement).value;
    this.filtroFilial.set(filialId || null);
    void this.recarregarUsuarios();
  }

  mudarFiltroAtivo(evento: Event): void {
    const valor = (evento.target as HTMLSelectElement).value;
    if (valor === 'todos' || valor === 'ativos' || valor === 'inativos') {
      this.filtroAtivo.set(valor);
      void this.recarregarUsuarios();
    }
  }

  rotuloPapel(u: Usuario): string {
    return rotuloDoPapel(u.papel);
  }

  nomeFilial(u: Usuario): string {
    if (!u.filialId) return '—';
    return this.nomesFiliais().get(u.filialId) ?? '—';
  }

  async novoUsuario(): Promise<void> {
    if (this.filiais().length === 0) {
      this.filiais.set(await this.filiaisApi.listar());
    }
    this.usuarioEmEdicao.set(null);
    this.modalUsuarioAberto.set(true);
  }

  editar(usuario: Usuario): void {
    this.usuarioEmEdicao.set(usuario);
    this.modalUsuarioAberto.set(true);
  }

  async salvarUsuario(resultado: ResultadoDialogoUsuario): Promise<void> {
    const editando = this.usuarioEmEdicao();
    if (editando) {
      this.ocupadoId.set(editando.id);
      try {
        await this.usuariosApi.alterar(editando.id, resultado as AlteracaoUsuario);
        this.avisos.success('Usuário atualizado.');
        await this.recarregarUsuarios();
      } catch {
        // Erro exibido pelo interceptor.
      } finally {
        this.ocupadoId.set(null);
      }
      return;
    }

    try {
      const criado = await this.usuariosApi.criar(resultado as NovoUsuario);
      this.avisos.success(`Usuário "${criado.nome}" criado.`);
      await this.recarregarUsuarios();
    } catch {
      // Erro exibido pelo interceptor.
    }
  }

  redefinirSenha(usuario: Usuario): void {
    this.usuarioRedefinindo.set(usuario);
    this.modalRedefinirAberto.set(true);
  }

  async confirmarRedefinirSenha(novaSenha: string): Promise<void> {
    const usuario = this.usuarioRedefinindo();
    if (!usuario) return;
    this.ocupadoId.set(usuario.id);
    try {
      await this.usuariosApi.redefinirSenha(usuario.id, novaSenha);
      this.avisos.success(`Senha provisória redefinida para "${usuario.nome}".`);
      await this.recarregarUsuarios();
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.ocupadoId.set(null);
    }
  }

  async alternarAtivo(usuario: Usuario): Promise<void> {
    this.ocupadoId.set(usuario.id);
    try {
      if (usuario.ativo) {
        await this.usuariosApi.desativar(usuario.id);
        this.avisos.info(`Usuário "${usuario.nome}" desativado.`);
      } else {
        await this.usuariosApi.ativar(usuario.id);
        this.avisos.success(`Usuário "${usuario.nome}" ativado.`);
      }
      await this.recarregarUsuarios();
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.ocupadoId.set(null);
    }
  }

  private listarFiltrado(): Promise<Usuario[]> {
    const ativo = this.filtroAtivo() === 'todos' ? undefined : this.filtroAtivo() === 'ativos';
    return this.usuariosApi.listar({ filialId: this.filtroFilial(), ativo });
  }
}
