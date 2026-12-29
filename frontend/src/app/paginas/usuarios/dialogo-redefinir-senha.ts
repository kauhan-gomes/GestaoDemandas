import { ChangeDetectionStrategy, Component, computed, effect, input, model, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { KuiButton, KuiFormField, KuiInput, KuiModal } from '@kauhan/ui';
import { problemasDaSenha, REQUISITOS_SENHA, senhaForte } from '../../core/senha';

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

/** Modal (@kauhan/ui) para a gestora definir uma nova senha provisória para um usuário. */
@Component({
  selector: 'app-dialogo-redefinir-senha',
  imports: [ReactiveFormsModule, KuiModal, KuiFormField, KuiInput, KuiButton],
  template: `
    <kui-modal [(open)]="aberto" [title]="'Redefinir senha · ' + nome()" size="md">
      <p class="descricao">
        As sessões ativas serão encerradas e o usuário precisará trocar a senha no próximo login.
      </p>

      <kui-form-field label="Nova senha provisória" forId="redefinir-senha-campo" required>
        <div class="campo-senha-inline">
          <input
            kui-input
            id="redefinir-senha-campo"
            [type]="mostrar() ? 'text' : 'password'"
            maxlength="128"
            [formControl]="senha"
            (input)="digitada.set(senha.value)"
            data-testid="redefinir-senha-campo"
          />
          <button
            type="button"
            class="alternar-senha"
            (click)="mostrar.set(!mostrar())"
            [attr.aria-label]="mostrar() ? 'Ocultar senha' : 'Mostrar senha'"
          >
            {{ mostrar() ? 'Ocultar' : 'Mostrar' }}
          </button>
        </div>
      </kui-form-field>

      <div class="gerador">
        <button
          kui-button
          variant="secondary"
          size="sm"
          type="button"
          (click)="gerar()"
          data-testid="redefinir-gerar-senha"
        >
          Gerar senha forte
        </button>
      </div>

      <ul class="requisitos">
        @for (req of requisitos; track req.chave) {
          <li [class.ok]="!faltando().has(req.chave)">
            <span aria-hidden="true">{{ faltando().has(req.chave) ? '○' : '✓' }}</span>
            <span>{{ req.mensagem }}</span>
          </li>
        }
      </ul>

      <ng-container kuiModalFooter>
        <button kui-button variant="ghost" type="button" (click)="aberto.set(false)">Cancelar</button>
        <button
          kui-button
          variant="primary"
          type="button"
          (click)="confirmar()"
          [disabled]="senha.invalid"
          data-testid="redefinir-senha-confirmar"
        >
          Redefinir senha
        </button>
      </ng-container>
    </kui-modal>
  `,
  styles: `
    .descricao {
      margin: 0 0 14px;
      color: var(--kui-text-secondary);
      font-size: 0.9rem;
    }
    .campo-senha-inline {
      position: relative;
      display: flex;
      align-items: center;

      input.kui-control {
        padding-right: 5.2rem;
      }
    }
    .alternar-senha {
      position: absolute;
      right: 6px;
      min-height: 32px;
      padding: 0 10px;
      border: 0;
      border-radius: var(--kui-radius-sm, 8px);
      background: var(--kui-bg-subtle);
      color: var(--kui-text-secondary);
      font-family: var(--kui-font-sans);
      font-size: 0.75rem;
      font-weight: 600;
      cursor: pointer;
    }
    .gerador {
      margin: 8px 0 12px;
    }
    .requisitos {
      list-style: none;
      margin: 0;
      padding: 10px 12px;
      border-radius: 12px;
      background: var(--kui-bg-subtle);
      border: 1px solid var(--kui-border-subtle);
      display: grid;
      gap: 4px;

      li {
        display: flex;
        align-items: center;
        gap: 8px;
        font-size: 0.82rem;
        color: var(--kui-text-secondary);

        &.ok {
          color: var(--kui-success-text);
          font-weight: 600;
        }
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoRedefinirSenha {
  readonly aberto = model<boolean>(false);
  readonly nome = input<string>('');
  readonly confirmado = output<string>();

  readonly requisitos = REQUISITOS_SENHA;
  readonly mostrar = signal(false);
  readonly digitada = signal('');
  readonly faltando = computed(() => new Set(problemasDaSenha(this.digitada()).map((p) => p.chave)));

  readonly senha = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, senhaForte, Validators.maxLength(128)],
  });

  constructor() {
    effect(() => {
      if (this.aberto()) {
        this.senha.reset('');
        this.digitada.set('');
        this.mostrar.set(false);
      }
    });
  }

  gerar(): void {
    const nova = gerarSenha();
    this.senha.setValue(nova);
    this.digitada.set(nova);
    this.mostrar.set(true);
  }

  confirmar(): void {
    this.senha.markAsTouched();
    if (this.senha.invalid) return;
    this.confirmado.emit(this.senha.value);
    this.aberto.set(false);
  }
}
