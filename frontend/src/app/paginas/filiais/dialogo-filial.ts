import { ChangeDetectionStrategy, Component, effect, model, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  KuiButton,
  KuiCallout,
  KuiCheckbox,
  KuiFormField,
  KuiInput,
  KuiModal,
} from '@kauhan/ui';
import { DiaSemana, FUSOS_COMUNS, NovaFilial, ROTULO_DIA } from '../../admin/admin.modelos';
import {
  gradeExpedientePadrao,
  gradeParaExpedientes,
  LinhaExpediente,
  validarGradeExpediente,
} from '../../admin/admin.regras';

/** Modal (@kauhan/ui) para cadastrar uma nova filial com expediente semanal (inclusive sábado). */
@Component({
  selector: 'app-dialogo-filial',
  imports: [
    ReactiveFormsModule,
    KuiModal,
    KuiFormField,
    KuiInput,
    KuiCheckbox,
    KuiButton,
    KuiCallout,
  ],
  template: `
    <kui-modal [(open)]="aberto" title="Nova filial" size="md">
      <div class="formulario">
        <kui-form-field label="Nome da filial" forId="nova-filial-nome" required [error]="erroNome()">
          <input
            kui-input
            id="nova-filial-nome"
            maxlength="80"
            [formControl]="nome"
            [invalid]="!!erroNome()"
            data-testid="filial-nome"
          />
        </kui-form-field>

        <kui-form-field label="Fuso horário" forId="nova-filial-fuso">
          <select kui-select id="nova-filial-fuso" [formControl]="fusoHorario" data-testid="filial-fuso">
            @for (f of fusos; track f.id) {
              <option [value]="f.id">{{ f.rotulo }}</option>
            }
          </select>
        </kui-form-field>

        <div class="cabecalho-grade">
          <span class="rotulo-secao">Expediente semanal</span>
          <div class="atalhos-grade">
            <button kui-button variant="ghost" size="sm" type="button" (click)="aplicarPadrao(false)">
              Seg–Sex
            </button>
            <button
              kui-button
              variant="ghost"
              size="sm"
              type="button"
              (click)="aplicarPadrao(true)"
              data-testid="atalho-com-sabado"
            >
              Seg–Sex + Sáb
            </button>
          </div>
        </div>

        <div class="grade-expediente">
          @for (linha of grade(); track linha.dia) {
            <div class="linha-dia" [class.inativo]="!linha.ativo">
              <kui-checkbox
                [checked]="linha.ativo"
                (checkedChange)="alterarAtivo(linha.dia, $event)"
                [attr.data-testid]="'filial-dia-' + linha.dia"
              >
                {{ rotuloDia[linha.dia] }}
              </kui-checkbox>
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
          <kui-callout tone="danger">
            <span role="alert">{{ erro }}</span>
          </kui-callout>
        }
      </div>

      <ng-container kuiModalFooter>
        <button kui-button variant="ghost" type="button" (click)="aberto.set(false)">Cancelar</button>
        <button
          kui-button
          variant="primary"
          type="button"
          (click)="confirmar()"
          [disabled]="nome.invalid || Boolean(erroGrade())"
          data-testid="filial-salvar"
        >
          Criar filial
        </button>
      </ng-container>
    </kui-modal>
  `,
  styles: `
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 12px;
      padding-top: 4px;
    }
    .cabecalho-grade {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      margin-top: 2px;
    }
    .rotulo-secao {
      font-size: 0.78rem;
      font-weight: 700;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      color: var(--kui-text-secondary);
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
      background: var(--kui-bg-subtle);
      border: 1px solid var(--kui-border-subtle);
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
      color: var(--kui-text-secondary);

      input[type='time'] {
        font-family: var(--kui-font-sans);
        font-variant-numeric: tabular-nums;
        padding: 4px 8px;
        border-radius: 8px;
        border: 1px solid var(--kui-border-strong);
        background: var(--kui-bg-surface);
        color: var(--kui-text-primary);
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoFilial {
  readonly aberto = model<boolean>(false);
  readonly salvo = output<NovaFilial>();

  readonly fusos = FUSOS_COMUNS;
  readonly rotuloDia = ROTULO_DIA;
  readonly Boolean = Boolean;

  readonly nome = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(80)],
  });
  readonly fusoHorario = new FormControl('America/Sao_Paulo', { nonNullable: true });
  readonly grade = signal<LinhaExpediente[]>(gradeExpedientePadrao(false));

  constructor() {
    effect(() => {
      if (this.aberto()) {
        this.nome.reset('');
        this.fusoHorario.setValue('America/Sao_Paulo');
        this.grade.set(gradeExpedientePadrao(false));
      }
    });
  }

  erroNome(): string {
    return this.nome.touched && this.nome.hasError('required') ? 'Informe o nome da filial.' : '';
  }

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
    this.salvo.emit({
      nome: texto,
      fusoHorario: this.fusoHorario.value,
      expedientes: gradeParaExpedientes(this.grade()),
    });
    this.aberto.set(false);
  }
}
