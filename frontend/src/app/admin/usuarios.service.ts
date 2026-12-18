import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SILENCIAR_ERRO } from '../core/auth.service';
import { Usuario } from '../core/modelos';
import { CargaUsuario } from '../tickets/tickets.modelos';
import { AlteracaoUsuario, NovoUsuario } from './admin.modelos';

/** Cliente HTTP de gestão de usuários (endpoints exclusivos da gestora). */
@Injectable({ providedIn: 'root' })
export class UsuariosService {
  private readonly http = inject(HttpClient);

  listar(filtro?: { filialId?: string | null; ativo?: boolean }): Promise<Usuario[]> {
    let params = new HttpParams();
    if (filtro?.filialId) params = params.set('filialId', filtro.filialId);
    if (filtro?.ativo !== undefined) params = params.set('ativo', String(filtro.ativo));
    return firstValueFrom(this.http.get<Usuario[]>('/api/usuarios', { params }));
  }

  listarCarga(): Promise<CargaUsuario[]> {
    const context = new HttpContext().set(SILENCIAR_ERRO, true);
    return firstValueFrom(this.http.get<CargaUsuario[]>('/api/usuarios/carga', { context }));
  }

  criar(dados: NovoUsuario): Promise<Usuario> {
    return firstValueFrom(this.http.post<Usuario>('/api/usuarios', dados));
  }

  alterar(id: string, dados: AlteracaoUsuario): Promise<Usuario> {
    return firstValueFrom(this.http.put<Usuario>(`/api/usuarios/${encodeURIComponent(id)}`, dados));
  }

  desativar(id: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(`/api/usuarios/${encodeURIComponent(id)}/desativar`, {}));
  }

  ativar(id: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(`/api/usuarios/${encodeURIComponent(id)}/ativar`, {}));
  }

  redefinirSenha(id: string, novaSenha: string): Promise<void> {
    return firstValueFrom(
      this.http.post<void>(`/api/usuarios/${encodeURIComponent(id)}/redefinir-senha`, { novaSenha }),
    );
  }
}
