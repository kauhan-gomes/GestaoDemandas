import { ChangeDetectionStrategy, Component, effect, input, model, output } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { KuiButton, KuiCallout, KuiFormField, KuiInput, KuiModal } from '@kauhan/ui';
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

/** Modal (@kauhan/ui) para ajuste manual de início e fim de execução (sempre exige motivo). */
@Component({
  selector: 'app-dialogo-horarios',
  imports: [ReactiveFormsModule, KuiModal, KuiFormField, KuiInput, KuiButton, KuiCallout],
  template: `
    @if (dados(); as d) {
      <kui-modal [(open)]="aberto" title="Ajustar horários" size="md">
        <p class="descricao">
          Informe os horários reais de execução. Todo ajuste fica registrado no histórico do ticket.
        </p>

        <form [formGroup]="form" class="formulario">
          <kui-form-field
            label="Início"
            forId="horario-inicio"
            required
            [error]="form.controls.inicio.touched && form.controls.inicio.hasError('required') ? 'Informe o horário de início.' : ''"
          >
            <input
              kui-input
              id="horario-inicio"
              type="datetime-local"
              formControlName="inicio"
              [invalid]="form.controls.inicio.touched && form.controls.inicio.invalid"
              data-testid="horario-inicio"
            />
          </kui-form-field>

          @if (d.concluido) {
            <kui-form-field
              label="Fim"
              forId="horario-fim"
              required
              [error]="form.controls.fim.touched && form.controls.fim.hasError('required') ? 'Informe o horário de conclusão.' : ''"
            >
              <input
                kui-input
                id="horario-fim"
                type="datetime-local"
                formControlName="fim"
                [invalid]="form.controls.fim.touched && form.controls.fim.invalid"
                data-testid="horario-fim"
              />
            </kui-form-field>
          }

          @if (form.hasError('fimAntesDoInicio')) {
            <kui-callout tone="danger">
              <span role="alert">O horário de fim não pode ser anterior ao início.</span>
            </kui-callout>
          }

          <kui-form-field
            label="Motivo do ajuste"
            forId="horario-motivo"
            required
            [counter]="form.controls.motivo.value.trim().length + '/500'"
            [error]="erroMotivo()"
          >
            <textarea
              kui-textarea
              id="horario-motivo"
              rows="3"
              maxlength="500"
              formControlName="motivo"
              [invalid]="!!erroMotivo()"
              data-testid="horario-motivo"
            ></textarea>
          </kui-form-field>
        </form>

        <ng-container kuiModalFooter>
          <button kui-button variant="ghost" type="button" (click)="aberto.set(false)">Cancelar</button>
          <button
            kui-button
            variant="primary"
            type="button"
            (click)="confirmar()"
            [disabled]="form.invalid"
            data-testid="horario-confirmar"
          >
            Salvar horários
          </button>
        </ng-container>
      </kui-modal>
    }
  `,
  styles: `
    .descricao {
      margin: 0 0 12px;
      color: var(--kui-text-secondary);
      font-size: 0.9rem;
    }
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoHorarios {
  readonly aberto = model<boolean>(false);
  readonly dados = input<DadosDialogoHorarios | null>(null);
  readonly confirmado = output<ResultadoDialogoHorarios>();

  private inicioInicial = '';
  private fimInicial = '';

  readonly form = new FormGroup(
    {
      inicio: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      fim: new FormControl('', { nonNullable: true }),
      motivo: new FormControl('', { nonNullable: true, validators: [motivoValido, Validators.maxLength(500)] }),
    },
    { validators: [ordemHorarios] },
  );

  constructor() {
    effect(() => {
      if (!this.aberto()) return;
      const d = this.dados();
      if (!d) return;
      this.inicioInicial = isoParaLocal(d.iniciadoEm);
      this.fimInicial = d.finalizadoEm ? isoParaLocal(d.finalizadoEm) : '';
      this.form.controls.fim.setValidators(d.concluido ? [Validators.required] : []);
      this.form.reset({
        inicio: this.inicioInicial,
        fim: this.fimInicial,
        motivo: '',
      });
      this.form.controls.fim.updateValueAndValidity({ emitEvent: false });
    });
  }

  erroMotivo(): string {
    const c = this.form.controls.motivo;
    if (!c.touched) return '';
    if (c.hasError('required')) return 'Informe o motivo do ajuste.';
    if (c.hasError('minlength')) return 'Escreva pelo menos 3 caracteres.';
    return '';
  }

  confirmar(): void {
    const d = this.dados();
    this.form.markAllAsTouched();
    if (!d || this.form.invalid) {
      return;
    }
    const { inicio, fim, motivo } = this.form.getRawValue();
    const inicioIso = inicio === this.inicioInicial ? d.iniciadoEm : localParaIso(inicio);
    const fimIso = !d.concluido
      ? null
      : fim === this.fimInicial
        ? d.finalizadoEm
        : fim
          ? localParaIso(fim)
          : null;
    this.confirmado.emit({
      inicio: inicioIso,
      fim: fimIso,
      motivo: motivo.trim(),
    });
    this.aberto.set(false);
  }
}
