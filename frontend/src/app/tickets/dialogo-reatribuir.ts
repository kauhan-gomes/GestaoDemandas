import { ChangeDetectionStrategy, Component, effect, inject, input, model, output } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { KuiButton, KuiCallout, KuiFormField, KuiInput, KuiModal } from '@kauhan/ui';
import { ResponsavelOpcao } from './dialogo-ticket';

export interface DadosDialogoReatribuir {
  codigo: string;
  responsavelAtualNome: string;
  opcoes: ResponsavelOpcao[];
}

/** Modal declarativo (@kauhan/ui) para reatribuir ticket ou modelo recorrente. */
@Component({
  selector: 'app-modal-reatribuir',
  imports: [ReactiveFormsModule, KuiModal, KuiFormField, KuiInput, KuiButton, KuiCallout],
  template: `
    <kui-modal [(open)]="aberto" [title]="'Reatribuir · ' + codigo()" size="md">
      <p class="descricao-modal">
        Responsável atual: <strong>{{ responsavelAtualNome() }}</strong>.
        A filial será atualizada automaticamente conforme o novo responsável.
      </p>

      @if (opcoes().length === 0) {
        <kui-callout tone="warning">
          Não há outro funcionário ativo disponível para reatribuição.
        </kui-callout>
      } @else {
        <kui-form-field
          label="Novo responsável"
          forId="reatribuir-responsavel"
          required
          [error]="responsavelId.touched && responsavelId.invalid ? 'Selecione o novo responsável.' : ''"
        >
          <select
            kui-select
            id="reatribuir-responsavel"
            [formControl]="responsavelId"
            [invalid]="responsavelId.touched && responsavelId.invalid"
            data-testid="reatribuir-responsavel"
          >
            <option value="" disabled>Selecione o responsável...</option>
            @for (r of opcoes(); track r.id) {
              <option [value]="r.id">
                {{ r.nome }} — {{ r.filialNome }}{{ r.resumoCarga ? ' · (' + r.resumoCarga + ')' : '' }}
              </option>
            }
          </select>
        </kui-form-field>
      }

      <ng-container kuiModalFooter>
        <button kui-button variant="ghost" type="button" (click)="aberto.set(false)">Cancelar</button>
        <button
          kui-button
          variant="primary"
          type="button"
          (click)="confirmar()"
          [disabled]="responsavelId.invalid || opcoes().length === 0"
          data-testid="reatribuir-confirmar"
        >
          Confirmar reatribuição
        </button>
      </ng-container>
    </kui-modal>
  `,
  styles: `
    .descricao-modal {
      margin: 0 0 14px;
      color: var(--kui-text-secondary);
      font-size: 0.9rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModalReatribuir {
  readonly aberto = model<boolean>(false);
  readonly codigo = input<string>('');
  readonly responsavelAtualNome = input<string>('');
  readonly opcoes = input<readonly ResponsavelOpcao[]>([]);
  readonly confirmado = output<string>();

  readonly responsavelId = new FormControl('', { nonNullable: true, validators: [Validators.required] });

  constructor() {
    effect(() => {
      if (this.aberto()) {
        this.responsavelId.reset('');
      }
    });
  }

  confirmar(): void {
    this.responsavelId.markAsTouched();
    if (this.responsavelId.invalid) {
      return;
    }
    this.confirmado.emit(this.responsavelId.value);
    this.aberto.set(false);
  }
}

/** Diálogo para a gestora reatribuir um ticket para outro funcionário ativo. */
@Component({
  selector: 'app-dialogo-reatribuir',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatSelectModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>Reatribuir · {{ dados.codigo }}</h2>
    <mat-dialog-content>
      <p class="descricao">
        Responsável atual: <strong>{{ dados.responsavelAtualNome }}</strong>.
        A filial do ticket será atualizada automaticamente conforme o novo responsável.
      </p>
      @if (dados.opcoes.length === 0) {
        <p class="aviso">Não há outro funcionário ativo disponível para reatribuição.</p>
      } @else {
        <mat-form-field appearance="outline" class="campo">
          <mat-label>Novo responsável</mat-label>
          <mat-select [formControl]="responsavelId" data-testid="reatribuir-responsavel">
            @for (r of dados.opcoes; track r.id) {
              <mat-option [value]="r.id">
                {{ r.nome }} — {{ r.filialNome }}
                @if (r.resumoCarga) {
                  · ({{ r.resumoCarga }})
                }
              </mat-option>
            }
          </mat-select>
          @if (responsavelId.hasError('required')) {
            <mat-error>Selecione o novo responsável.</mat-error>
          }
        </mat-form-field>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="null">Cancelar</button>
      <button
        mat-flat-button
        type="button"
        (click)="confirmar()"
        [disabled]="responsavelId.invalid || dados.opcoes.length === 0"
        data-testid="reatribuir-confirmar"
      >
        Confirmar reatribuição
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .descricao {
      margin: 0 0 14px;
      color: var(--texto-secundario);
    }
    .aviso {
      margin: 0;
      color: var(--mat-sys-error);
    }
    .campo {
      width: 100%;
      min-width: min(420px, 75vw);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoReatribuir {
  readonly dados = inject<DadosDialogoReatribuir>(MAT_DIALOG_DATA);
  private readonly referencia = inject(MatDialogRef<DialogoReatribuir, string | null>);

  readonly responsavelId = new FormControl('', { nonNullable: true, validators: [Validators.required] });

  confirmar(): void {
    this.responsavelId.markAsTouched();
    if (this.responsavelId.invalid) {
      return;
    }
    this.referencia.close(this.responsavelId.value);
  }
}
