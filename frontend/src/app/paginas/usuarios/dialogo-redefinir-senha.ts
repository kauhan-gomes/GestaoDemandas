import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { problemasDaSenha, REQUISITOS_SENHA, senhaForte } from '../../core/senha';

export interface DadosRedefinirSenha {
  nome: string;
}

function gerarSenha(): string {
  const bytes = new Uint8Array(12);
  window.crypto.getRandomValues(bytes);
  const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789';
  let corpo = '';
  for (const b of bytes) {
    corpo += chars[b % chars.length];
  }
  return `Gd1-${corpo}`;
}

/** Diálogo para a gestora definir uma nova senha provisória para um usuário. */
@Component({
  selector: 'app-dialogo-redefinir-senha',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule],
  template: `
    <h2 mat-dialog-title>Redefinir senha · {{ dados.nome }}</h2>
    <mat-dialog-content>
      <p class="descricao">
        As sessões ativas serão encerradas e o usuário precisará trocar a senha no próximo login.
      </p>

      <mat-form-field appearance="outline" class="campo">
        <mat-label>Nova senha provisória</mat-label>
        <input
          matInput
          [type]="mostrar() ? 'text' : 'password'"
          maxlength="128"
          [formControl]="senha"
          (input)="digitada.set(senha.value)"
          data-testid="redefinir-senha-campo"
        />
        <button
          mat-icon-button
          matSuffix
          type="button"
          (click)="mostrar.set(!mostrar())"
          [attr.aria-label]="mostrar() ? 'Ocultar senha' : 'Mostrar senha'"
        >
          <mat-icon>{{ mostrar() ? 'visibility_off' : 'visibility' }}</mat-icon>
        </button>
      </mat-form-field>

      <div class="gerador">
        <button mat-stroked-button type="button" (click)="gerar()" data-testid="redefinir-gerar-senha">
          <mat-icon aria-hidden="true">password</mat-icon>
          Gerar senha forte
        </button>
      </div>

      <ul class="requisitos">
        @for (req of requisitos; track req.chave) {
          <li [class.ok]="!faltando().has(req.chave)">
            <mat-icon aria-hidden="true">{{ faltando().has(req.chave) ? 'radio_button_unchecked' : 'check_circle' }}</mat-icon>
            <span>{{ req.mensagem }}</span>
          </li>
        }
      </ul>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="null">Cancelar</button>
      <button
        mat-flat-button
        type="button"
        (click)="confirmar()"
        [disabled]="senha.invalid"
        data-testid="redefinir-senha-confirmar"
      >
        Redefinir senha
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .descricao {
      margin: 0 0 14px;
      color: var(--texto-secundario);
    }
    .campo {
      width: 100%;
      min-width: min(420px, 78vw);
    }
    .gerador {
      margin: -4px 0 10px;
    }
    .requisitos {
      list-style: none;
      margin: 0;
      padding: 10px 12px;
      border-radius: 12px;
      background: var(--superficie-suave);
      border: 1px solid var(--borda-sutil);
      display: grid;
      gap: 4px;

      li {
        display: flex;
        align-items: center;
        gap: 8px;
        font-size: 0.82rem;
        color: var(--texto-secundario);

        mat-icon {
          font-size: 17px;
          width: 17px;
          height: 17px;
        }

        &.ok {
          color: #1f7a38;
          font-weight: 500;
        }
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoRedefinirSenha {
  readonly dados = inject<DadosRedefinirSenha>(MAT_DIALOG_DATA);
  private readonly referencia = inject(MatDialogRef<DialogoRedefinirSenha, string | null>);

  readonly requisitos = REQUISITOS_SENHA;
  readonly mostrar = signal(false);
  readonly digitada = signal('');
  readonly faltando = computed(() => new Set(problemasDaSenha(this.digitada()).map((p) => p.chave)));

  readonly senha = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, senhaForte, Validators.maxLength(128)],
  });

  gerar(): void {
    const nova = gerarSenha();
    this.senha.setValue(nova);
    this.digitada.set(nova);
    this.mostrar.set(true);
  }

  confirmar(): void {
    this.senha.markAsTouched();
    if (this.senha.invalid) return;
    this.referencia.close(this.senha.value);
  }
}
