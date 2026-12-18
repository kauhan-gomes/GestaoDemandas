import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { EditorChecklist } from './editor-checklist';
import {
  PERIODICIDADES,
  Periodicidade,
  PRIORIDADES,
  Prioridade,
  ROTULO_PERIODICIDADE,
  ROTULO_PRIORIDADE,
  Ticket,
} from './tickets.modelos';
import { isoParaLocal, localParaIso } from './tickets.regras';
import { EdicaoTicket, NovoTicket } from './tickets.service';

export interface ResponsavelOpcao {
  id: string;
  nome: string;
  filialNome: string;
}

export interface DadosDialogoTicket {
  ticket?: Ticket;
  responsaveis?: ResponsavelOpcao[];
}

export type ResultadoDialogoTicket = NovoTicket | EdicaoTicket;

/** Diálogo para criação ou edição de ticket pela gestora. */
@Component({
  selector: 'app-dialogo-ticket',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, EditorChecklist],
  template: `
    <h2 mat-dialog-title>{{ ehEdicao ? 'Editar ticket · ' + dados.ticket!.codigo : 'Novo ticket' }}</h2>
    <mat-dialog-content>
      <form [formGroup]="form" class="formulario">
        <mat-form-field appearance="outline">
          <mat-label>Título</mat-label>
          <input matInput maxlength="150" formControlName="titulo" data-testid="ticket-titulo" />
          @if (form.controls.titulo.hasError('required')) {
            <mat-error>Informe o título.</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Descrição (opcional)</mat-label>
          <textarea matInput rows="3" maxlength="4000" formControlName="descricao" data-testid="ticket-descricao"></textarea>
        </mat-form-field>

        <div class="linha-dupla">
          <mat-form-field appearance="outline">
            <mat-label>Prioridade</mat-label>
            <mat-select formControlName="prioridade" data-testid="ticket-prioridade">
              @for (p of prioridades; track p) {
                <mat-option [value]="p">{{ rotuloPrioridade[p] }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Periodicidade</mat-label>
            <mat-select formControlName="periodicidade" data-testid="ticket-periodicidade">
              @for (p of periodicidades; track p) {
                <mat-option [value]="p">{{ rotuloPeriodicidade[p] }}</mat-option>
              }
            </mat-select>
            @if (dados.ticket?.modeloRecorrenteId) {
              <mat-hint>Definida pelo modelo recorrente.</mat-hint>
            }
          </mat-form-field>
        </div>

        <mat-form-field appearance="outline">
          <mat-label>Prazo (opcional)</mat-label>
          <input matInput type="datetime-local" formControlName="prazo" data-testid="ticket-prazo" />
          <mat-hint>Deixe vazio para prazo indefinido.</mat-hint>
        </mat-form-field>

        @if (!ehEdicao) {
          <mat-form-field appearance="outline">
            <mat-label>Responsável</mat-label>
            <mat-select formControlName="responsavelId" data-testid="ticket-responsavel">
              @for (r of responsaveis; track r.id) {
                <mat-option [value]="r.id">{{ r.nome }} — {{ r.filialNome }}</mat-option>
              }
            </mat-select>
            <mat-hint>A filial do ticket é definida automaticamente pelo responsável.</mat-hint>
            @if (form.controls.responsavelId.hasError('required')) {
              <mat-error>Selecione o responsável.</mat-error>
            }
          </mat-form-field>

          <app-editor-checklist [(itens)]="checklist" />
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
        data-testid="ticket-salvar"
      >
        {{ ehEdicao ? 'Salvar alterações' : 'Criar ticket' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 6px;
      min-width: min(480px, 80vw);
      padding-top: 4px;
    }
    .linha-dupla {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 12px;
      @media (max-width: 520px) {
        grid-template-columns: 1fr;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoTicket {
  readonly dados = inject<DadosDialogoTicket>(MAT_DIALOG_DATA);
  private readonly referencia = inject(MatDialogRef<DialogoTicket, ResultadoDialogoTicket | null>);

  readonly ehEdicao = Boolean(this.dados.ticket);
  readonly responsaveis = this.dados.responsaveis ?? [];
  readonly prioridades = PRIORIDADES;
  readonly periodicidades = PERIODICIDADES;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly rotuloPeriodicidade = ROTULO_PERIODICIDADE;
  readonly checklist = signal<string[]>([]);

  private readonly prazoInicial = this.dados.ticket?.prazo ? isoParaLocal(this.dados.ticket.prazo) : '';

  readonly form = new FormGroup({
    titulo: new FormControl(this.dados.ticket?.titulo ?? '', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(150)],
    }),
    descricao: new FormControl(this.dados.ticket?.descricao ?? '', {
      nonNullable: true,
      validators: [Validators.maxLength(4000)],
    }),
    prioridade: new FormControl<Prioridade>(this.dados.ticket?.prioridade ?? 'Media', { nonNullable: true }),
    periodicidade: new FormControl<Periodicidade>(
      { value: this.dados.ticket?.periodicidade ?? 'Avulso', disabled: Boolean(this.dados.ticket?.modeloRecorrenteId) },
      { nonNullable: true },
    ),
    prazo: new FormControl(this.prazoInicial, { nonNullable: true }),
    responsavelId: new FormControl('', {
      nonNullable: true,
      validators: this.ehEdicao ? [] : [Validators.required],
    }),
  });

  confirmar(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    const bruto = this.form.getRawValue();
    const titulo = bruto.titulo.trim();
    if (!titulo) {
      this.form.controls.titulo.setErrors({ required: true });
      return;
    }
    const descricao = bruto.descricao.trim() || null;
    const prazo = !bruto.prazo
      ? null
      : this.ehEdicao && bruto.prazo === this.prazoInicial
        ? this.dados.ticket!.prazo
        : localParaIso(bruto.prazo);

    if (this.ehEdicao) {
      const edicao: EdicaoTicket = {
        titulo,
        descricao,
        prioridade: bruto.prioridade,
        periodicidade: bruto.periodicidade,
        prazo,
      };
      this.referencia.close(edicao);
    } else {
      const novo: NovoTicket = {
        titulo,
        descricao,
        prioridade: bruto.prioridade,
        periodicidade: bruto.periodicidade,
        prazo,
        responsavelId: bruto.responsavelId,
        checklist: this.checklist(),
      };
      this.referencia.close(novo);
    }
  }
}
