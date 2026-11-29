import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { isoParaLocal, localParaIso } from './tickets.regras';

export interface DadosDialogoHorarios {
  iniciadoEm: string;
  finalizadoEm: string | null;
  concluido: boolean;
}

export interface ResultadoDialogoHorarios {
  inicio: string;
  fim: string | null;
  motivo: string;
}

function motivoValido(control: AbstractControl<string>): ValidationErrors | null {
  const limpo = (control.value ?? '').trim();
  if (limpo.length === 0) return { required: true };
  if (limpo.length < 3) return { minlength: true };
  return null;
}

function ordemHorarios(grupo: AbstractControl): ValidationErrors | null {
  const inicio = grupo.get('inicio')?.value as string | undefined;
  const fim = grupo.get('fim')?.value as string | undefined;
  if (inicio && fim && new Date(fim).getTime() < new Date(inicio).getTime()) {
    return { fimAntesDoInicio: true };
  }
  return null;
}

/** Diálogo para ajuste manual de início e fim de execução (sempre exige motivo). */
@Component({
  selector: 'app-dialogo-horarios',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>Ajustar horários</h2>
    <mat-dialog-content>
      <p class="descricao">
        Informe os horários reais de execução. Todo ajuste fica registrado no histórico do ticket.
      </p>
      <form [formGroup]="form" class="formulario">
        <mat-form-field appearance="outline">
          <mat-label>Início</mat-label>
          <input matInput type="datetime-local" formControlName="inicio" data-testid="horario-inicio" />
          @if (form.controls.inicio.hasError('required')) {
            <mat-error>Informe o horário de início.</mat-error>
          }
        </mat-form-field>

        @if (dados.concluido) {
          <mat-form-field appearance="outline">
            <mat-label>Fim</mat-label>
            <input matInput type="datetime-local" formControlName="fim" data-testid="horario-fim" />
            @if (form.controls.fim.hasError('required')) {
              <mat-error>Informe o horário de conclusão.</mat-error>
            }
          </mat-form-field>
        }

        @if (form.hasError('fimAntesDoInicio')) {
          <p class="erro-ordem" role="alert">O horário de fim não pode ser anterior ao início.</p>
        }

        <mat-form-field appearance="outline">
          <mat-label>Motivo do ajuste</mat-label>
          <textarea
            matInput
            rows="3"
            maxlength="500"
            formControlName="motivo"
            data-testid="horario-motivo"
          ></textarea>
          <mat-hint align="end">{{ form.controls.motivo.value.trim().length }}/500</mat-hint>
          @if (form.controls.motivo.hasError('required')) {
            <mat-error>Informe o motivo do ajuste.</mat-error>
          } @else if (form.controls.motivo.hasError('minlength')) {
            <mat-error>Escreva pelo menos 3 caracteres.</mat-error>
          }
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="null">Cancelar</button>
      <button
        mat-flat-button
        type="button"
        (click)="confirmar()"
        [disabled]="form.invalid"
        data-testid="horario-confirmar"
      >
        Salvar horários
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .descricao {
      margin: 0 0 12px;
      color: var(--mat-sys-on-surface-variant);
    }
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 8px;
      min-width: min(420px, 75vw);
    }
    .erro-ordem {
      margin: -4px 0 4px;
      color: var(--mat-sys-error);
      font: var(--mat-sys-body-small);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoHorarios {
  readonly dados = inject<DadosDialogoHorarios>(MAT_DIALOG_DATA);
  private readonly referencia = inject(MatDialogRef<DialogoHorarios, ResultadoDialogoHorarios | null>);

  private readonly inicioInicial = isoParaLocal(this.dados.iniciadoEm);
  private readonly fimInicial = this.dados.finalizadoEm ? isoParaLocal(this.dados.finalizadoEm) : '';

  readonly form = new FormGroup(
    {
      inicio: new FormControl(this.inicioInicial, { nonNullable: true, validators: [Validators.required] }),
      fim: new FormControl(this.fimInicial, {
        nonNullable: true,
        validators: this.dados.concluido ? [Validators.required] : [],
      }),
      motivo: new FormControl('', { nonNullable: true, validators: [motivoValido, Validators.maxLength(500)] }),
    },
    { validators: [ordemHorarios] },
  );

  confirmar(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    const { inicio, fim, motivo } = this.form.getRawValue();
    // Preserva o instante original (com segundos) para campos que o usuário não alterou.
    const inicioIso = inicio === this.inicioInicial ? this.dados.iniciadoEm : localParaIso(inicio);
    const fimIso = !this.dados.concluido
      ? null
      : fim === this.fimInicial
        ? this.dados.finalizadoEm
        : fim
          ? localParaIso(fim)
          : null;
    this.referencia.close({
      inicio: inicioIso,
      fim: fimIso,
      motivo: motivo.trim(),
    });
  }
}
