import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  KuiButton,
  KuiCallout,
  KuiCard,
  KuiFormField,
  KuiIcon,
  KuiIconButton,
  KuiInput,
  KuiToastService,
} from '@kauhan/ui';
import { AuthService } from '../../core/auth.service';
import { errosPorCampo, mensagemDeErro } from '../../core/erros';
import { camposIguais, problemasDaSenha, senhaForte } from '../../core/senha';
import { TemaService } from '../../core/tema.service';

@Component({
  selector: 'app-trocar-senha',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    KuiCard,
    KuiFormField,
    KuiInput,
    KuiButton,
    KuiIcon,
    KuiIconButton,
    KuiCallout,
  ],
  templateUrl: './trocar-senha.html',
  styleUrl: '../entrar/entrar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TrocarSenha {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly avisos = inject(KuiToastService);
  private readonly tema = inject(TemaService);

  readonly usuario = this.auth.usuario;
  readonly escuro = this.tema.escuro;
  readonly enviando = signal(false);
  readonly erro = signal<string | null>(null);

  readonly form = inject(NonNullableFormBuilder).group(
    {
      senhaAtual: ['', [Validators.required, Validators.maxLength(128)]],
      novaSenha: ['', [Validators.required, Validators.maxLength(128), senhaForte]],
      confirmacao: ['', [Validators.required]],
    },
    { validators: camposIguais('novaSenha', 'confirmacao') },
  );

  private readonly novaSenha = toSignal(this.form.controls.novaSenha.valueChanges, { initialValue: '' });

  /** Checklist ao vivo da política de senha. */
  readonly requisitos = computed(() => {
    const pendentes = new Set(problemasDaSenha(this.novaSenha()).map((p) => p.chave));
    return problemasDaSenha('').map((r) => ({ ...r, ok: !pendentes.has(r.chave) }));
  });

  erroSenhaAtual(): string {
    const c = this.form.controls.senhaAtual;
    return c.touched && c.hasError('required') ? 'Informe a senha atual.' : '';
  }

  erroConfirmacao(): string {
    return this.form.hasError('naoConferem') && this.form.controls.confirmacao.touched
      ? 'As senhas não conferem.'
      : '';
  }

  async salvar(): Promise<void> {
    if (this.form.invalid || this.enviando()) {
      this.form.markAllAsTouched();
      return;
    }

    this.enviando.set(true);
    this.erro.set(null);
    try {
      const { senhaAtual, novaSenha } = this.form.getRawValue();
      await this.auth.trocarSenha(senhaAtual, novaSenha);
      this.avisos.success('Senha atualizada com sucesso.');
      await this.router.navigateByUrl('/');
    } catch (e) {
      if (e instanceof HttpErrorResponse) {
        const campos = errosPorCampo(e.error);
        this.erro.set(campos['senhaAtual']?.[0] ?? campos['novaSenha']?.[0] ?? mensagemDeErro(e.status, e.error));
      } else {
        this.erro.set('Não foi possível trocar a senha.');
      }
    } finally {
      this.enviando.set(false);
    }
  }

  alternarTema(): void {
    this.tema.alternar();
  }

  sair(): Promise<void> {
    return this.auth.sair();
  }
}
