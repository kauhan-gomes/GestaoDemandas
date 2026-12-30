import { DOCUMENT } from '@angular/common';
import { computed, inject, Injectable, signal } from '@angular/core';
import { KuiThemeService } from '@kauhan/ui';
import {
  CHAVE_TEMA_STORAGE,
  lerPreferenciaTema,
  PreferenciaTema,
  proximoTema,
  resolverTemaEfetivo,
  TemaEfetivo,
} from './tema.regras';

/**
 * Gerencia o tema visual da aplicação (claro / escuro) integrado ao KuiThemeService (@kauhan/ui preset Cinema — padrão oficial KAprova).
 * Por padrão acompanha o sistema operacional sem escrever no localStorage;
 * somente após escolha explícita do usuário grava a preferência não-sensível em `gd_tema`.
 */
@Injectable({ providedIn: 'root' })
export class TemaService {
  private readonly doc = inject(DOCUMENT);
  private readonly kuiTheme = inject(KuiThemeService);
  private readonly mediaEscura =
    typeof window !== 'undefined' && typeof window.matchMedia === 'function'
      ? window.matchMedia('(prefers-color-scheme: dark)')
      : null;

  private readonly preferencia = signal<PreferenciaTema>('sistema');
  private readonly sistemaEscuro = signal<boolean>(this.mediaEscura?.matches ?? false);
  private inicializado = false;

  readonly efetivo = computed<TemaEfetivo>(() => resolverTemaEfetivo(this.preferencia(), this.sistemaEscuro()));
  readonly escuro = computed<boolean>(() => this.efetivo() === 'escuro');

  inicializar(): void {
    if (this.inicializado) {
      return;
    }
    this.inicializado = true;

    this.kuiTheme.initialize({
      defaultPreset: 'cinema',
      defaultTheme: 'system',
      persist: false,
    });

    this.preferencia.set(lerPreferenciaTema(this.lerStorage()));
    this.aplicarNoDocumento();

    this.mediaEscura?.addEventListener('change', (evento) => {
      this.sistemaEscuro.set(evento.matches);
      if (this.preferencia() === 'sistema') {
        this.aplicarNoDocumento();
      }
    });
  }

  alternar(): void {
    const novo = proximoTema(this.efetivo());
    this.preferencia.set(novo);
    this.gravarStorage(novo);
    this.aplicarNoDocumento();
  }

  private aplicarNoDocumento(): void {
    const tema = this.efetivo();
    const raiz = this.doc.documentElement;
    raiz.dataset['tema'] = tema;
    this.kuiTheme.setPreset('cinema');
    this.kuiTheme.setTheme(tema === 'escuro' ? 'dark' : 'light');
  }

  private lerStorage(): string | null {
    try {
      return typeof localStorage === 'undefined' ? null : localStorage.getItem(CHAVE_TEMA_STORAGE);
    } catch {
      return null;
    }
  }

  private gravarStorage(valor: TemaEfetivo): void {
    try {
      if (typeof localStorage !== 'undefined') {
        localStorage.setItem(CHAVE_TEMA_STORAGE, valor);
      }
    } catch {
      // Ambientes sem storage disponível mantêm a preferência apenas em memória.
    }
  }
}
