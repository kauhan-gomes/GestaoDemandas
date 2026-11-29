import { HttpClient, HttpContext, HttpContextToken } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Sessao, Usuario } from './modelos';

/** Marca requisições cujo erro não deve gerar aviso automático (o chamador trata). */
export const SILENCIAR_ERRO = new HttpContextToken<boolean>(() => false);

/** Marca requisições de autenticação (não recebem Bearer nem disparam renovação em 401). */
export const REQUISICAO_DE_AUTENTICACAO = new HttpContextToken<boolean>(() => false);

/**
 * Sessão no navegador.
 * - O token de acesso fica SOMENTE em memória (nada em localStorage/sessionStorage, que são legíveis por XSS).
 * - O refresh token fica no cookie HttpOnly gerenciado pelo navegador (inacessível ao JavaScript).
 * - Renovações simultâneas são unificadas numa só: o backend derruba todas as sessões se o mesmo
 *   refresh token for usado duas vezes (detecção de roubo).
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly tokenAcesso = signal<string | null>(null);
  private readonly usuarioAtual = signal<Usuario | null>(null);
  private renovacaoEmAndamento: Promise<boolean> | null = null;

  readonly usuario = this.usuarioAtual.asReadonly();
  readonly autenticado = computed(() => this.usuarioAtual() !== null);
  readonly ehGestora = computed(() => this.usuarioAtual()?.papel === 'Gestora');

  token(): string | null {
    return this.tokenAcesso();
  }

  async entrar(email: string, senha: string): Promise<Usuario> {
    const sessao = await firstValueFrom(
      this.http.post<Sessao>('/api/auth/entrar', { email, senha }, { withCredentials: true, context: this.contextoAuth(true) }),
    );
    return this.aplicar(sessao);
  }

  async trocarSenha(senhaAtual: string, novaSenha: string): Promise<Usuario> {
    const sessao = await firstValueFrom(
      this.http.post<Sessao>(
        '/api/auth/trocar-senha',
        { senhaAtual, novaSenha },
        { withCredentials: true, context: new HttpContext().set(SILENCIAR_ERRO, true) },
      ),
    );
    return this.aplicar(sessao);
  }

  /** Tenta obter uma nova sessão pelo cookie de refresh. Chamadas simultâneas compartilham a mesma tentativa. */
  renovar(): Promise<boolean> {
    this.renovacaoEmAndamento ??= this.executarRenovacao().finally(() => (this.renovacaoEmAndamento = null));
    return this.renovacaoEmAndamento;
  }

  /** Na abertura do app: restaura a sessão se o cookie de refresh ainda for válido. */
  async restaurarSessao(): Promise<void> {
    await this.renovar();
  }

  async sair(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/auth/sair', null, { withCredentials: true, context: this.contextoAuth(true) }));
    } finally {
      this.limpar();
      await this.router.navigateByUrl('/entrar');
    }
  }

  /** Encerra a sessão local (ex.: renovação falhou) e leva ao login, guardando para onde o usuário ia. */
  async encerrarPorExpiracao(): Promise<void> {
    const retorno = this.router.url;
    this.limpar();
    await this.router.navigate(['/entrar'], { queryParams: retorno && retorno !== '/entrar' ? { retorno } : {} });
  }

  private async executarRenovacao(): Promise<boolean> {
    try {
      const sessao = await firstValueFrom(
        this.http.post<Sessao>('/api/auth/renovar', null, { withCredentials: true, context: this.contextoAuth(true) }),
      );
      this.aplicar(sessao);
      return true;
    } catch {
      this.limpar();
      return false;
    }
  }

  private aplicar(sessao: Sessao): Usuario {
    this.tokenAcesso.set(sessao.tokenAcesso);
    this.usuarioAtual.set(sessao.usuario);
    return sessao.usuario;
  }

  private limpar(): void {
    this.tokenAcesso.set(null);
    this.usuarioAtual.set(null);
  }

  private contextoAuth(silenciar: boolean): HttpContext {
    return new HttpContext().set(REQUISICAO_DE_AUTENTICACAO, true).set(SILENCIAR_ERRO, silenciar);
  }
}
