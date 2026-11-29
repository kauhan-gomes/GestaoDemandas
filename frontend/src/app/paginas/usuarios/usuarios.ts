import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { firstValueFrom } from 'rxjs';
import { AlteracaoUsuario, FilialResumo, NovoUsuario } from '../../admin/admin.modelos';
import { FiliaisService } from '../../admin/filiais.service';
import { UsuariosService } from '../../admin/usuarios.service';
import { AuthService } from '../../core/auth.service';
import { Usuario } from '../../core/modelos';
import { rotuloDoPapel } from '../../core/navegacao';
import { DadosRedefinirSenha, DialogoRedefinirSenha } from './dialogo-redefinir-senha';
import { DadosDialogoUsuario, DialogoUsuario, ResultadoDialogoUsuario } from './dialogo-usuario';

/** Gestão de usuários (gestora): cadastro, edição, ativação/desativação e redefinição de senha. */
@Component({
  selector: 'app-usuarios',
  imports: [
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatIconModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTableModule,
  ],
  templateUrl: './usuarios.html',
  styleUrl: './usuarios.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Usuarios implements OnInit {
  private readonly usuariosApi = inject(UsuariosService);
  private readonly filiaisApi = inject(FiliaisService);
  private readonly auth = inject(AuthService);
  private readonly dialogo = inject(MatDialog);
  private readonly avisos = inject(MatSnackBar);

  readonly usuarioLogadoId = computed(() => this.auth.usuario()?.id ?? null);
  readonly colunas = ['nome', 'email', 'papel', 'filial', 'status', 'acoes'];

  readonly usuarios = signal<Usuario[]>([]);
  readonly filiais = signal<FilialResumo[]>([]);
  readonly filtroFilial = signal<string | null>(null);
  readonly filtroAtivo = signal<'todos' | 'ativos' | 'inativos'>('todos');
  readonly carregando = signal(false);
  readonly ocupadoId = signal<string | null>(null);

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

  mudarFiltroFilial(filialId: string | null): void {
    this.filtroFilial.set(filialId);
    void this.recarregarUsuarios();
  }

  mudarFiltroAtivo(valor: 'todos' | 'ativos' | 'inativos'): void {
    this.filtroAtivo.set(valor);
    void this.recarregarUsuarios();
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
    const filiaisAtivas = this.filiais().filter((f) => f.ativa);
    const resultado = await firstValueFrom(
      this.dialogo
        .open<DialogoUsuario, DadosDialogoUsuario, ResultadoDialogoUsuario | null>(DialogoUsuario, {
          data: { filiaisAtivas },
        })
        .afterClosed(),
    );
    if (!resultado) return;
    try {
      const criado = await this.usuariosApi.criar(resultado as NovoUsuario);
      this.avisos.open(`Usuário "${criado.nome}" criado.`, 'OK', { duration: 4000 });
      await this.recarregarUsuarios();
    } catch {
      // Erro exibido pelo interceptor.
    }
  }

  async editar(usuario: Usuario): Promise<void> {
    const filiaisAtivas = this.filiais().filter((f) => f.ativa);
    const resultado = await firstValueFrom(
      this.dialogo
        .open<DialogoUsuario, DadosDialogoUsuario, ResultadoDialogoUsuario | null>(DialogoUsuario, {
          data: { usuario, filiaisAtivas },
        })
        .afterClosed(),
    );
    if (!resultado) return;
    this.ocupadoId.set(usuario.id);
    try {
      await this.usuariosApi.alterar(usuario.id, resultado as AlteracaoUsuario);
      this.avisos.open('Usuário atualizado.', 'OK', { duration: 4000 });
      await this.recarregarUsuarios();
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.ocupadoId.set(null);
    }
  }

  async redefinirSenha(usuario: Usuario): Promise<void> {
    const novaSenha = await firstValueFrom(
      this.dialogo
        .open<DialogoRedefinirSenha, DadosRedefinirSenha, string | null>(DialogoRedefinirSenha, {
          data: { nome: usuario.nome },
        })
        .afterClosed(),
    );
    if (!novaSenha) return;
    this.ocupadoId.set(usuario.id);
    try {
      await this.usuariosApi.redefinirSenha(usuario.id, novaSenha);
      this.avisos.open(`Senha provisória redefinida para "${usuario.nome}".`, 'OK', { duration: 5000 });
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
        this.avisos.open(`Usuário "${usuario.nome}" desativado.`, 'OK', { duration: 4000 });
      } else {
        await this.usuariosApi.ativar(usuario.id);
        this.avisos.open(`Usuário "${usuario.nome}" ativado.`, 'OK', { duration: 4000 });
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
