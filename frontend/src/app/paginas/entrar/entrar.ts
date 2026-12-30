import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import {
  KuiButton,
  KuiCallout,
  KuiCard,
  KuiFormField,
  KuiIcon,
  KuiIconButton,
  KuiInput,
} from '@kauhan/ui';
import { AuthService } from '../../core/auth.service';
import { mensagemDeErro } from '../../core/erros';
import { TemaService } from '../../core/tema.service';
import { Marca } from '../../layout/marca';

@Component({
  selector: 'app-entrar',
  imports: [
    ReactiveFormsModule,
    KuiCard,
    KuiFormField,
    KuiInput,
    KuiButton,
    KuiIcon,
    KuiIconButton,
    KuiCallout,
    Marca,
  ],
  templateUrl: './entrar.html',
  styleUrl: './entrar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Entrar {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly tema = inject(TemaService);

  readonly escuro = this.tema.escuro;

  /** Destino após o login (vem da query string ?retorno=). */
  readonly retorno = input<string>();

  readonly enviando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly mostrarSenha = signal(false);

  readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    senha: ['', [Validators.required, Validators.maxLength(128)]],
  });

  erroEmail(): string {
    const c = this.form.controls.email;
    if (!c.touched) return '';
    if (c.hasError('required')) return 'Informe o e-mail.';
    if (c.hasError('email')) return 'E-mail inválido.';
    return '';
  }

  erroSenha(): string {
    const c = this.form.controls.senha;
    if (!c.touched) return '';
    if (c.hasError('required')) return 'Informe a senha.';
    return '';
  }

  async entrar(): Promise<void> {
    if (this.form.invalid || this.enviando()) {
      this.form.markAllAsTouched();
      return;
    }

    this.enviando.set(true);
    this.erro.set(null);
    try {
      const { email, senha } = this.form.getRawValue();
      const usuario = await this.auth.entrar(email.trim(), senha);
      await this.router.navigateByUrl(usuario.deveTrocarSenha ? '/trocar-senha' : this.destinoSeguro());
    } catch (e) {
      this.erro.set(e instanceof HttpErrorResponse ? mensagemDeErro(e.status, e.error) : 'Não foi possível entrar.');
      this.form.controls.senha.reset();
    } finally {
      this.enviando.set(false);
    }
  }

  alternarTema(): void {
    this.tema.alternar();
  }

  /** Só aceita destinos internos (evita redirecionamento aberto para outro site). */
  private destinoSeguro(): string {
    const destino = this.retorno();
    return destino && destino.startsWith('/') && !destino.startsWith('//') ? destino : '/';
  }
}
