import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AbstractControl, FormControl, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

export interface DadosDialogoMotivo {
  titulo: string;
  descricao: string;
  rotuloConfirmar: string;
  rotuloCampo?: string;
}

function motivoValido(control: AbstractControl<string>): ValidationErrors | null {
  const limpo = (control.value ?? '').trim();
  if (limpo.length === 0) return { required: true };
  if (limpo.length < 3) return { minlength: true };
  return null;
}

/** Diálogo reutilizável para ações que exigem justificativa obrigatória (impedimento, cancelamento, reabertura). */
@Component({
  selector: 'app-dialogo-motivo',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>{{ dados.titulo }}</h2>
    <mat-dialog-content>
      <p class="descricao">{{ dados.descricao }}</p>
      <mat-form-field appearance="outline" class="campo">
        <mat-label>{{ dados.rotuloCampo ?? 'Motivo' }}</mat-label>
        <textarea
          matInput
          rows="3"
          maxlength="500"
          [formControl]="motivo"
          data-testid="dialogo-motivo-campo"
        ></textarea>
        <mat-hint align="end">{{ motivo.value.trim().length }}/500</mat-hint>
        @if (motivo.hasError('required')) {
          <mat-error>Informe o motivo.</mat-error>
        } @else if (motivo.hasError('minlength')) {
          <mat-error>Escreva pelo menos 3 caracteres.</mat-error>
        }
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="null">Cancelar</button>
      <button
        mat-flat-button
        type="button"
        (click)="confirmar()"
        [disabled]="motivo.invalid"
        data-testid="dialogo-motivo-confirmar"
      >
        {{ dados.rotuloConfirmar }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .descricao {
      margin: 0 0 12px;
      color: var(--mat-sys-on-surface-variant);
    }
    .campo {
      width: 100%;
      min-width: min(420px, 75vw);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoMotivo {
  readonly dados = inject<DadosDialogoMotivo>(MAT_DIALOG_DATA);
  private readonly referencia = inject(MatDialogRef<DialogoMotivo, string | null>);

  readonly motivo = new FormControl('', { nonNullable: true, validators: [motivoValido, Validators.maxLength(500)] });

  confirmar(): void {
    this.motivo.markAsTouched();
    if (this.motivo.invalid) {
      return;
    }
    this.referencia.close(this.motivo.value.trim());
  }
}
