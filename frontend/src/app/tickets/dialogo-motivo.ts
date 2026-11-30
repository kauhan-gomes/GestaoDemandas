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
  placeholder?: string;
  valorInicial?: string;
  maxLength?: number;
  linhas?: number;
  erroObrigatorio?: string;
}

function textoObrigatorioMinimo(control: AbstractControl<string>): ValidationErrors | null {
  const limpo = (control.value ?? '').trim();
  if (limpo.length === 0) return { required: true };
  if (limpo.length < 3) return { minlength: true };
  return null;
}

/** Diálogo reutilizável para ações que exigem justificativa ou relato obrigatório (impedimento, conclusão, cancelamento, reabertura). */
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
          [rows]="linhas"
          [maxLength]="maxLength"
          [placeholder]="dados.placeholder ?? ''"
          [formControl]="motivo"
          data-testid="dialogo-motivo-campo"
        ></textarea>
        <mat-hint align="end">{{ motivo.value.trim().length }}/{{ maxLength }}</mat-hint>
        @if (motivo.hasError('required')) {
          <mat-error>{{ dados.erroObrigatorio ?? 'Informe o motivo.' }}</mat-error>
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
      min-width: min(460px, 78vw);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoMotivo {
  readonly dados = inject<DadosDialogoMotivo>(MAT_DIALOG_DATA);
  private readonly referencia = inject(MatDialogRef<DialogoMotivo, string | null>);

  readonly maxLength = this.dados.maxLength ?? 500;
  readonly linhas = this.dados.linhas ?? 3;
  readonly motivo = new FormControl(this.dados.valorInicial ?? '', {
    nonNullable: true,
    validators: [textoObrigatorioMinimo, Validators.maxLength(this.maxLength)],
  });

  confirmar(): void {
    this.motivo.markAsTouched();
    if (this.motivo.invalid) {
      return;
    }
    this.referencia.close(this.motivo.value.trim());
  }
}
