import { ChangeDetectionStrategy, Component, computed, effect, input, model, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  KuiButton,
  KuiFormField,
  KuiInput,
  KuiModal,
} from '@kauhan/ui';
import { AlteracaoUsuario, FilialResumo, NovoUsuario } from '../../admin/admin.modelos';
import { Papel, Usuario } from '../../core/modelos';
import { problemasDaSenha, REQUISITOS_SENHA, senhaForte } from '../../core/senha';

export type ResultadoDialogoUsuario = NovoUsuario | AlteracaoUsuario;

function gerarSenhaProvisoria(): string {
  const bytes = new Uint8Array(12);
  window.crypto.getRandomValues(bytes);
  const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789';
  let corpo = '';
  for (const b of bytes) {
    corpo += chars[b % chars.length];
  }
  return `Gd1-${corpo}`;
}

/** Modal (@kauhan/ui) para criar ou editar usuário (gestora). */
@Component({
  selector: 'app-dialogo-usuario',
  imports: [ReactiveFormsModule, KuiModal, KuiFormField, KuiInput, KuiButton],
  template: `
    <kui-modal [(open)]="aberto" [title]="ehEdicao() ? 'Editar usuário' : 'Novo usuário'" size="md">
      <form [formGroup]="form" class="formulario">
        <kui-form-field label="Nome completo" forId="usuario-nome" required [error]="erroNome()">
          <input
            kui-input
            id="usuario-nome"
            maxlength="120"
            formControlName="nome"
            [invalid]="!!erroNome()"
            data-testid="usuario-nome"
          />
        </kui-form-field>

        @if (!ehEdicao()) {
          <kui-form-field label="E-mail (login)" forId="usuario-email" required [error]="erroEmail()">
            <input
              kui-input
              id="usuario-email"
              type="email"
              maxlength="254"
              formControlName="email"
              [invalid]="!!erroEmail()"
              data-testid="usuario-email"
            />
          </kui-form-field>

          <kui-form-field label="Perfil" forId="usuario-papel">
            <select
              kui-select
              id="usuario-papel"
              formControlName="papel"
              (change)="aoMudarPapel()"
              data-testid="usuario-papel"
            >
              <option value="Funcionario">Funcionário</option>
              <option value="Gestora">Gestora</option>
            </select>
          </kui-form-field>
        }

        @if (precisaFilial()) {
          <kui-form-field label="Filial" forId="usuario-filial" required [error]="erroFilial()">
            <select
              kui-select
              id="usuario-filial"
              formControlName="filialId"
              [invalid]="!!erroFilial()"
              data-testid="usuario-filial"
            >
              <option value="" disabled>Selecione uma filial...</option>
              @for (f of filiaisAtivas(); track f.id) {
                <option [value]="f.id">{{ f.nome }}</option>
              }
            </select>
          </kui-form-field>
        }

        @if (!ehEdicao()) {
          <kui-form-field
            label="Senha provisória"
            forId="usuario-senha"
            required
            hint="O usuário será obrigado a trocar esta senha no primeiro acesso."
          >
            <div class="campo-senha-inline">
              <input
                kui-input
                id="usuario-senha"
                [type]="mostrarSenha() ? 'text' : 'password'"
                maxlength="128"
                formControlName="senhaInicial"
                (input)="senhaDigitada.set(form.controls.senhaInicial.value)"
                data-testid="usuario-senha"
              />
              <button
                type="button"
                class="alternar-senha"
                (click)="mostrarSenha.set(!mostrarSenha())"
                [attr.aria-label]="mostrarSenha() ? 'Ocultar senha' : 'Mostrar senha'"
              >
                {{ mostrarSenha() ? 'Ocultar' : 'Mostrar' }}
              </button>
            </div>
          </kui-form-field>

          <div class="gerador">
            <button
              kui-button
              variant="secondary"
              size="sm"
              type="button"
              (click)="preencherSenhaForte()"
              data-testid="usuario-gerar-senha"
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
        }
      </form>

      <ng-container kuiModalFooter>
        <button kui-button variant="ghost" type="button" (click)="aberto.set(false)">Cancelar</button>
        <button
          kui-button
          variant="primary"
          type="button"
          (click)="confirmar()"
          [disabled]="form.invalid"
          data-testid="usuario-salvar"
        >
          {{ ehEdicao() ? 'Salvar alterações' : 'Criar usuário' }}
        </button>
      </ng-container>
    </kui-modal>
  `,
  styles: `
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 10px;
      padding-top: 4px;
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
      margin: 2px 0 4px;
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
export class DialogoUsuario {
  readonly aberto = model<boolean>(false);
  readonly usuario = input<Usuario | null>(null);
  readonly filiaisAtivas = input<readonly FilialResumo[]>([]);
  readonly salvo = output<ResultadoDialogoUsuario>();

  readonly ehEdicao = computed(() => Boolean(this.usuario()));
  readonly requisitos = REQUISITOS_SENHA;
  readonly mostrarSenha = signal(false);
  readonly papelAtual = signal<Papel>('Funcionario');
  readonly senhaDigitada = signal('');

  readonly precisaFilial = computed(() => this.papelAtual() === 'Funcionario');
  readonly faltando = computed(() => new Set(problemasDaSenha(this.senhaDigitada()).map((p) => p.chave)));

  readonly form = new FormGroup({
    nome: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(120)],
    }),
    email: new FormControl('', { nonNullable: true }),
    papel: new FormControl<Papel>('Funcionario', { nonNullable: true }),
    filialId: new FormControl<string>('', { nonNullable: true }),
    senhaInicial: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    effect(() => {
      if (!this.aberto()) return;
      const u = this.usuario();
      const papel = u?.papel ?? 'Funcionario';
      this.papelAtual.set(papel);
      this.mostrarSenha.set(false);
      this.senhaDigitada.set('');

      this.form.controls.nome.reset(u?.nome ?? '');
      this.form.controls.email.reset(u?.email ?? '');
      this.form.controls.papel.reset(papel);
      this.form.controls.filialId.reset(u?.filialId ?? '');
      this.form.controls.senhaInicial.reset('');

      if (u) {
        this.form.controls.email.clearValidators();
        this.form.controls.senhaInicial.clearValidators();
      } else {
        this.form.controls.email.setValidators([Validators.required, Validators.email, Validators.maxLength(254)]);
        this.form.controls.senhaInicial.setValidators([Validators.required, senhaForte, Validators.maxLength(128)]);
      }

      if (papel === 'Funcionario') {
        this.form.controls.filialId.setValidators([Validators.required]);
      } else {
        this.form.controls.filialId.clearValidators();
      }

      this.form.controls.email.updateValueAndValidity({ emitEvent: false });
      this.form.controls.senhaInicial.updateValueAndValidity({ emitEvent: false });
      this.form.controls.filialId.updateValueAndValidity({ emitEvent: false });
    });
  }

  erroNome(): string {
    const c = this.form.controls.nome;
    return c.touched && c.hasError('required') ? 'Informe o nome.' : '';
  }

  erroEmail(): string {
    const c = this.form.controls.email;
    if (!c.touched) return '';
    if (c.hasError('required')) return 'Informe o e-mail.';
    if (c.hasError('email')) return 'E-mail inválido.';
    return '';
  }

  erroFilial(): string {
    const c = this.form.controls.filialId;
    return c.touched && c.hasError('required') ? 'Selecione uma filial ativa.' : '';
  }

  aoMudarPapel(): void {
    const papel = this.form.controls.papel.value;
    this.papelAtual.set(papel);
    const ctrl = this.form.controls.filialId;
    if (papel === 'Funcionario') {
      ctrl.setValidators([Validators.required]);
    } else {
      ctrl.clearValidators();
      ctrl.setValue('');
    }
    ctrl.updateValueAndValidity();
  }

  preencherSenhaForte(): void {
    const senha = gerarSenhaProvisoria();
    this.form.controls.senhaInicial.setValue(senha);
    this.senhaDigitada.set(senha);
    this.mostrarSenha.set(true);
  }

  confirmar(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    const bruto = this.form.getRawValue();
    const nome = bruto.nome.trim();
    if (!nome) {
      this.form.controls.nome.setErrors({ required: true });
      return;
    }

    if (this.ehEdicao()) {
      const alteracao: AlteracaoUsuario = {
        nome,
        filialId: this.precisaFilial() ? bruto.filialId || null : null,
      };
      this.salvo.emit(alteracao);
    } else {
      const novo: NovoUsuario = {
        nome,
        email: bruto.email.trim(),
        papel: bruto.papel,
        filialId: bruto.papel === 'Funcionario' ? bruto.filialId || null : null,
        senhaInicial: bruto.senhaInicial,
      };
      this.salvo.emit(novo);
    }
    this.aberto.set(false);
  }
}
