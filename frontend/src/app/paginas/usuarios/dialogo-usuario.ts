import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { AlteracaoUsuario, FilialResumo, NovoUsuario } from '../../admin/admin.modelos';
import { Papel, Usuario } from '../../core/modelos';
import { problemasDaSenha, REQUISITOS_SENHA, senhaForte } from '../../core/senha';

export interface DadosDialogoUsuario {
  usuario?: Usuario;
  filiaisAtivas: FilialResumo[];
}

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

/** Diálogo para criar ou editar usuário (gestora). */
@Component({
  selector: 'app-dialogo-usuario',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule,
    MatIconModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ ehEdicao ? 'Editar usuário' : 'Novo usuário' }}</h2>
    <mat-dialog-content>
      <form [formGroup]="form" class="formulario">
        <mat-form-field appearance="outline">
          <mat-label>Nome completo</mat-label>
          <input matInput maxlength="120" formControlName="nome" data-testid="usuario-nome" />
          @if (form.controls.nome.hasError('required')) {
            <mat-error>Informe o nome.</mat-error>
          }
        </mat-form-field>

        @if (!ehEdicao) {
          <mat-form-field appearance="outline">
            <mat-label>E-mail (login)</mat-label>
            <input matInput type="email" maxlength="254" formControlName="email" data-testid="usuario-email" />
            @if (form.controls.email.hasError('required')) {
              <mat-error>Informe o e-mail.</mat-error>
            } @else if (form.controls.email.hasError('email')) {
              <mat-error>E-mail inválido.</mat-error>
            }
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Perfil</mat-label>
            <mat-select formControlName="papel" (selectionChange)="aoMudarPapel($event.value)" data-testid="usuario-papel">
              <mat-option value="Funcionario">Funcionário</mat-option>
              <mat-option value="Gestora">Gestora</mat-option>
            </mat-select>
          </mat-form-field>
        }

        @if (precisaFilial()) {
          <mat-form-field appearance="outline">
            <mat-label>Filial</mat-label>
            <mat-select formControlName="filialId" data-testid="usuario-filial">
              @for (f of dados.filiaisAtivas; track f.id) {
                <mat-option [value]="f.id">{{ f.nome }}</mat-option>
              }
            </mat-select>
            @if (form.controls.filialId.hasError('required')) {
              <mat-error>Selecione uma filial ativa.</mat-error>
            }
          </mat-form-field>
        }

        @if (!ehEdicao) {
          <mat-form-field appearance="outline">
            <mat-label>Senha provisória</mat-label>
            <input
              matInput
              [type]="mostrarSenha() ? 'text' : 'password'"
              maxlength="128"
              formControlName="senhaInicial"
              (input)="senhaDigitada.set(form.controls.senhaInicial.value)"
              data-testid="usuario-senha"
            />
            <button
              mat-icon-button
              matSuffix
              type="button"
              (click)="mostrarSenha.set(!mostrarSenha())"
              [attr.aria-label]="mostrarSenha() ? 'Ocultar senha' : 'Mostrar senha'"
            >
              <mat-icon>{{ mostrarSenha() ? 'visibility_off' : 'visibility' }}</mat-icon>
            </button>
            <mat-hint>O usuário será obrigado a trocar esta senha no primeiro acesso.</mat-hint>
          </mat-form-field>

          <div class="gerador">
            <button mat-stroked-button type="button" (click)="preencherSenhaForte()" data-testid="usuario-gerar-senha">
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
        }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="null">Cancelar</button>
      <button
        mat-flat-button
        type="button"
        (click)="confirmar()"
        [disabled]="form.invalid"
        data-testid="usuario-salvar"
      >
        {{ ehEdicao ? 'Salvar alterações' : 'Criar usuário' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 6px;
      min-width: min(460px, 80vw);
      padding-top: 4px;
    }
    .gerador {
      margin: 4px 0 6px;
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
export class DialogoUsuario {
  readonly dados = inject<DadosDialogoUsuario>(MAT_DIALOG_DATA);
  private readonly referencia = inject(MatDialogRef<DialogoUsuario, ResultadoDialogoUsuario | null>);

  readonly ehEdicao = Boolean(this.dados.usuario);
  readonly requisitos = REQUISITOS_SENHA;
  readonly mostrarSenha = signal(false);
  readonly papelAtual = signal<Papel>(this.dados.usuario?.papel ?? 'Funcionario');
  readonly senhaDigitada = signal('');

  readonly precisaFilial = computed(() => this.papelAtual() === 'Funcionario');
  readonly faltando = computed(() => new Set(problemasDaSenha(this.senhaDigitada()).map((p) => p.chave)));

  readonly form = new FormGroup({
    nome: new FormControl(this.dados.usuario?.nome ?? '', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(120)],
    }),
    email: new FormControl(this.dados.usuario?.email ?? '', {
      nonNullable: true,
      validators: this.ehEdicao ? [] : [Validators.required, Validators.email, Validators.maxLength(254)],
    }),
    papel: new FormControl<Papel>(this.dados.usuario?.papel ?? 'Funcionario', { nonNullable: true }),
    filialId: new FormControl<string | null>(this.dados.usuario?.filialId ?? null, {
      validators: (this.dados.usuario?.papel ?? 'Funcionario') === 'Funcionario' ? [Validators.required] : [],
    }),
    senhaInicial: new FormControl('', {
      nonNullable: true,
      validators: this.ehEdicao ? [] : [Validators.required, senhaForte, Validators.maxLength(128)],
    }),
  });

  aoMudarPapel(papel: Papel): void {
    this.papelAtual.set(papel);
    const ctrl = this.form.controls.filialId;
    if (papel === 'Funcionario') {
      ctrl.setValidators([Validators.required]);
    } else {
      ctrl.clearValidators();
      ctrl.setValue(null);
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

    if (this.ehEdicao) {
      const alteracao: AlteracaoUsuario = {
        nome,
        filialId: this.precisaFilial() ? bruto.filialId : null,
      };
      this.referencia.close(alteracao);
    } else {
      const novo: NovoUsuario = {
        nome,
        email: bruto.email.trim(),
        papel: bruto.papel,
        filialId: bruto.papel === 'Funcionario' ? bruto.filialId : null,
        senhaInicial: bruto.senhaInicial,
      };
      this.referencia.close(novo);
    }
  }
}
