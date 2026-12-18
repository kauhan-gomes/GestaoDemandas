import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { ResponsavelOpcao } from './dialogo-ticket';

export interface DadosDialogoReatribuir {
  codigo: string;
  responsavelAtualNome: string;
  opcoes: ResponsavelOpcao[];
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
