import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { DiaSemana, FUSOS_COMUNS, NovaFilial, ROTULO_DIA } from '../../admin/admin.modelos';
import {
  gradeExpedientePadrao,
  gradeParaExpedientes,
  LinhaExpediente,
  validarGradeExpediente,
} from '../../admin/admin.regras';

/** Diálogo para cadastrar uma nova filial com expediente semanal (inclusive sábado). */
@Component({
  selector: 'app-dialogo-filial',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatCheckboxModule,
    MatButtonModule,
  ],
  template: `
    <h2 mat-dialog-title>Nova filial</h2>
    <mat-dialog-content>
      <div class="formulario">
        <mat-form-field appearance="outline">
          <mat-label>Nome da filial</mat-label>
          <input matInput maxlength="80" [formControl]="nome" data-testid="filial-nome" />
          @if (nome.hasError('required')) {
            <mat-error>Informe o nome da filial.</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Fuso horário</mat-label>
          <mat-select [formControl]="fusoHorario" data-testid="filial-fuso">
            @for (f of fusos; track f.id) {
              <mat-option [value]="f.id">{{ f.rotulo }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <div class="cabecalho-grade">
          <span class="rotulo-secao">Expediente semanal</span>
          <div class="atalhos-grade">
            <button mat-button type="button" (click)="aplicarPadrao(false)">Seg–Sex</button>
            <button mat-button type="button" (click)="aplicarPadrao(true)" data-testid="atalho-com-sabado">
              Seg–Sex + Sáb
            </button>
          </div>
        </div>

        <div class="grade-expediente">
          @for (linha of grade(); track linha.dia) {
            <div class="linha-dia" [class.inativo]="!linha.ativo">
              <mat-checkbox
                [checked]="linha.ativo"
                (change)="alterarAtivo(linha.dia, $event.checked)"
                [attr.data-testid]="'filial-dia-' + linha.dia"
              >
                {{ rotuloDia[linha.dia] }}
              </mat-checkbox>
              <div class="horarios">
                <input
                  #campoInicio
                  type="time"
                  [value]="linha.inicio"
                  [disabled]="!linha.ativo"
                  (change)="alterarHora(linha.dia, 'inicio', campoInicio.value)"
                  [attr.aria-label]="'Início ' + rotuloDia[linha.dia]"
                  [attr.data-testid]="'filial-inicio-' + linha.dia"
                />
                <span>às</span>
                <input
                  #campoFim
                  type="time"
                  [value]="linha.fim"
                  [disabled]="!linha.ativo"
                  (change)="alterarHora(linha.dia, 'fim', campoFim.value)"
                  [attr.aria-label]="'Fim ' + rotuloDia[linha.dia]"
                  [attr.data-testid]="'filial-fim-' + linha.dia"
                />
              </div>
            </div>
          }
        </div>

        @if (erroGrade(); as erro) {
          <p class="erro-grade" role="alert">{{ erro }}</p>
        }
      </div>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="null">Cancelar</button>
      <button
        mat-flat-button
        type="button"
        (click)="confirmar()"
        [disabled]="nome.invalid || Boolean(erroGrade())"
        data-testid="filial-salvar"
      >
        Criar filial
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 6px;
      min-width: min(500px, 82vw);
      padding-top: 4px;
    }
    .cabecalho-grade {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      margin-top: 4px;
    }
    .rotulo-secao {
      font-size: 0.82rem;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.03em;
      color: var(--texto-secundario);
    }
    .atalhos-grade {
      display: flex;
      gap: 4px;
    }
    .grade-expediente {
      display: flex;
      flex-direction: column;
      gap: 6px;
      padding: 10px 12px;
      border-radius: 12px;
      background: var(--superficie-suave);
      border: 1px solid var(--borda-sutil);
    }
    .linha-dia {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 12px;

      &.inativo .horarios {
        opacity: 0.45;
      }
    }
    .horarios {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      font-size: 0.85rem;
      color: var(--texto-secundario);

      input[type='time'] {
        font-family: var(--font-sistema);
        font-variant-numeric: tabular-nums;
        padding: 4px 8px;
        border-radius: 8px;
        border: 1px solid var(--borda-forte);
        background: var(--superficie-cartao);
        color: var(--texto-primario);
      }
    }
    .erro-grade {
      margin: 6px 0 0;
      color: var(--mat-sys-error);
      font-size: 0.84rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoFilial {
  private readonly referencia = inject(MatDialogRef<DialogoFilial, NovaFilial | null>);

  readonly fusos = FUSOS_COMUNS;
  readonly rotuloDia = ROTULO_DIA;
  readonly Boolean = Boolean;

  readonly nome = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(80)] });
  readonly fusoHorario = new FormControl('America/Sao_Paulo', { nonNullable: true });
  readonly grade = signal<LinhaExpediente[]>(gradeExpedientePadrao(false));

  erroGrade(): string | null {
    return validarGradeExpediente(this.grade());
  }

  aplicarPadrao(comSabado: boolean): void {
    this.grade.set(gradeExpedientePadrao(comSabado));
  }

  alterarAtivo(dia: DiaSemana, ativo: boolean): void {
    this.grade.update((linhas) => linhas.map((l) => (l.dia === dia ? { ...l, ativo } : l)));
  }

  alterarHora(dia: DiaSemana, campo: 'inicio' | 'fim', valor: string): void {
    this.grade.update((linhas) => linhas.map((l) => (l.dia === dia ? { ...l, [campo]: valor } : l)));
  }

  confirmar(): void {
    this.nome.markAsTouched();
    const texto = this.nome.value.trim();
    if (!texto) {
      this.nome.setErrors({ required: true });
      return;
    }
    if (this.nome.invalid || this.erroGrade()) {
      return;
    }
    this.referencia.close({
      nome: texto,
      fusoHorario: this.fusoHorario.value,
      expedientes: gradeParaExpedientes(this.grade()),
    });
  }
}
