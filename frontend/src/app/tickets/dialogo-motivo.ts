import { ChangeDetectionStrategy, Component, computed, effect, input, model, output } from '@angular/core';
import { AbstractControl, FormControl, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { KuiButton, KuiFormField, KuiInput, KuiModal } from '@kauhan/ui';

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

/** Modal reutilizável (@kauhan/ui) para ações que exigem justificativa ou relato obrigatório. */
@Component({
  selector: 'app-dialogo-motivo',
  imports: [ReactiveFormsModule, KuiModal, KuiFormField, KuiInput, KuiButton],
  template: `
    @if (dados(); as d) {
      <kui-modal [(open)]="aberto" [title]="d.titulo" size="md">
        <p class="descricao">{{ d.descricao }}</p>

        <kui-form-field
          [label]="d.rotuloCampo ?? 'Motivo'"
          forId="dialogo-motivo-campo"
          required
          [counter]="motivo.value.trim().length + '/' + maxLength()"
          [error]="mensagemErro()"
        >
          <textarea
            kui-textarea
            id="dialogo-motivo-campo"
            [rows]="d.linhas ?? 3"
            [maxLength]="maxLength()"
            [placeholder]="d.placeholder ?? ''"
            [formControl]="motivo"
            [invalid]="!!mensagemErro()"
            data-testid="dialogo-motivo-campo"
          ></textarea>
        </kui-form-field>

        <ng-container kuiModalFooter>
          <button kui-button variant="ghost" type="button" (click)="aberto.set(false)">Cancelar</button>
          <button
            kui-button
            variant="primary"
            type="button"
            (click)="confirmar()"
            [disabled]="motivo.invalid"
            data-testid="dialogo-motivo-confirmar"
          >
            {{ d.rotuloConfirmar }}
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoMotivo {
  readonly aberto = model<boolean>(false);
  readonly dados = input<DadosDialogoMotivo | null>(null);
  readonly confirmado = output<string>();

  readonly maxLength = computed(() => this.dados()?.maxLength ?? 500);
  readonly motivo = new FormControl('', {
    nonNullable: true,
    validators: [textoObrigatorioMinimo, Validators.maxLength(4000)],
  });

  constructor() {
    effect(() => {
      if (this.aberto()) {
        const d = this.dados();
        const max = d?.maxLength ?? 500;
        this.motivo.setValidators([textoObrigatorioMinimo, Validators.maxLength(max)]);
        this.motivo.reset(d?.valorInicial ?? '');
      }
    });
  }

  mensagemErro(): string {
    if (!this.motivo.touched) return '';
    if (this.motivo.hasError('required')) {
      return this.dados()?.erroObrigatorio ?? 'Informe o motivo.';
    }
    if (this.motivo.hasError('minlength')) {
      return 'Escreva pelo menos 3 caracteres.';
    }
    return '';
  }

  confirmar(): void {
    this.motivo.markAsTouched();
    if (this.motivo.invalid) {
      return;
    }
    this.confirmado.emit(this.motivo.value.trim());
    this.aberto.set(false);
  }
}
