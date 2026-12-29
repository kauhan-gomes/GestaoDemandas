import { ChangeDetectionStrategy, Component, computed, effect, input, model, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  KuiButton,
  KuiChecklistEditor,
  KuiChecklistItem,
  KuiDurationPresets,
  KuiFormField,
  KuiInput,
  KuiModal,
} from '@kauhan/ui';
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
  resumoCarga?: string;
}

export type ResultadoDialogoTicket = NovoTicket | EdicaoTicket;

/** Modal (@kauhan/ui) para criação ou edição de ticket pela gestora. */
@Component({
  selector: 'app-dialogo-ticket',
  imports: [
    ReactiveFormsModule,
    KuiModal,
    KuiFormField,
    KuiInput,
    KuiButton,
    KuiDurationPresets,
    KuiChecklistEditor,
  ],
  template: `
    <kui-modal
      [(open)]="aberto"
      [title]="ehEdicao() ? 'Editar ticket · ' + ticket()!.codigo : 'Novo ticket'"
      size="md"
    >
      <form [formGroup]="form" class="formulario">
        <kui-form-field
          label="Título"
          forId="ticket-titulo"
          required
          [error]="form.controls.titulo.touched && form.controls.titulo.hasError('required') ? 'Informe o título.' : ''"
        >
          <input
            kui-input
            id="ticket-titulo"
            maxlength="150"
            formControlName="titulo"
            [invalid]="form.controls.titulo.touched && form.controls.titulo.invalid"
            data-testid="ticket-titulo"
          />
        </kui-form-field>

        <kui-form-field label="Descrição (opcional)" forId="ticket-descricao">
          <textarea
            kui-textarea
            id="ticket-descricao"
            rows="3"
            maxlength="4000"
            formControlName="descricao"
            data-testid="ticket-descricao"
          ></textarea>
        </kui-form-field>

        <div class="linha-dupla">
          <kui-form-field label="Prioridade" forId="ticket-prioridade">
            <select kui-select id="ticket-prioridade" formControlName="prioridade" data-testid="ticket-prioridade">
              @for (p of prioridades; track p) {
                <option [value]="p">{{ rotuloPrioridade[p] }}</option>
              }
            </select>
          </kui-form-field>

          <kui-form-field
            label="Periodicidade"
            forId="ticket-periodicidade"
            [hint]="ticket()?.modeloRecorrenteId ? 'Definida pelo modelo recorrente.' : ''"
          >
            <select
              kui-select
              id="ticket-periodicidade"
              formControlName="periodicidade"
              data-testid="ticket-periodicidade"
            >
              @for (p of periodicidades; track p) {
                <option [value]="p">{{ rotuloPeriodicidade[p] }}</option>
              }
            </select>
          </kui-form-field>
        </div>

        <div class="linha-dupla">
          <kui-form-field label="Prazo (opcional)" forId="ticket-prazo" hint="Deixe vazio para prazo indefinido.">
            <input
              kui-input
              id="ticket-prazo"
              type="datetime-local"
              formControlName="prazo"
              data-testid="ticket-prazo"
            />
          </kui-form-field>

          <kui-form-field
            label="Tempo estimado em minutos (opcional)"
            forId="ticket-tempo-estimado"
            hint="De 5 a 2400 min."
            [error]="form.controls.tempoEstimadoMinutos.invalid ? 'Informe entre 5 e 2400 minutos.' : ''"
          >
            <input
              kui-input
              id="ticket-tempo-estimado"
              type="number"
              min="5"
              max="2400"
              placeholder="Ex.: 60"
              formControlName="tempoEstimadoMinutos"
              [invalid]="form.controls.tempoEstimadoMinutos.invalid"
              data-testid="ticket-tempo-estimado"
            />
          </kui-form-field>
        </div>

        <kui-duration-presets
          [value]="form.controls.tempoEstimadoMinutos.value"
          (valueChange)="definirEstimativa($event)"
          ariaLabel="Atalhos de tempo estimado"
        />

        @if (!ehEdicao()) {
          <kui-form-field
            label="Responsável"
            forId="ticket-responsavel"
            required
            hint="A filial do ticket é definida automaticamente pelo responsável."
            [error]="form.controls.responsavelId.touched && form.controls.responsavelId.invalid ? 'Selecione o responsável.' : ''"
          >
            <select
              kui-select
              id="ticket-responsavel"
              formControlName="responsavelId"
              [invalid]="form.controls.responsavelId.touched && form.controls.responsavelId.invalid"
              data-testid="ticket-responsavel"
            >
              <option value="" disabled>Selecione o responsável...</option>
              @for (r of responsaveis(); track r.id) {
                <option [value]="r.id">
                  {{ r.nome }} — {{ r.filialNome }}{{ r.resumoCarga ? ' · (' + r.resumoCarga + ')' : '' }}
                </option>
              }
            </select>
          </kui-form-field>

          <kui-checklist-editor
            heading="Checklist inicial (opcional)"
            placeholder="Nova subtarefa..."
            [(items)]="checklistItems"
          />
        }
      </form>

      <ng-container kuiModalFooter>
        <button kui-button variant="ghost" type="button" (click)="aberto.set(false)">Cancelar</button>
        <button
          kui-button
          variant="primary"
          type="button"
          (click)="confirmar()"
          [disabled]="form.invalid"
          data-testid="ticket-salvar"
        >
          {{ ehEdicao() ? 'Salvar alterações' : 'Criar ticket' }}
        </button>
      </ng-container>
    </kui-modal>
  `,
  styles: `
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 10px;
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
  readonly aberto = model<boolean>(false);
  readonly ticket = input<Ticket | null>(null);
  readonly responsaveis = input<readonly ResponsavelOpcao[]>([]);
  readonly salvo = output<ResultadoDialogoTicket>();

  readonly ehEdicao = computed(() => Boolean(this.ticket()));
  readonly prioridades = PRIORIDADES;
  readonly periodicidades = PERIODICIDADES;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly rotuloPeriodicidade = ROTULO_PERIODICIDADE;
  readonly checklistItems = signal<readonly KuiChecklistItem[]>([]);

  private prazoInicial = '';

  readonly form = new FormGroup({
    titulo: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(150)],
    }),
    descricao: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(4000)],
    }),
    prioridade: new FormControl<Prioridade>('Media', { nonNullable: true }),
    periodicidade: new FormControl<Periodicidade>('Avulso', { nonNullable: true }),
    prazo: new FormControl('', { nonNullable: true }),
    tempoEstimadoMinutos: new FormControl<number | null>(null, {
      validators: [Validators.min(5), Validators.max(2400)],
    }),
    responsavelId: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    effect(() => {
      if (!this.aberto()) return;
      const t = this.ticket();
      this.prazoInicial = t?.prazo ? isoParaLocal(t.prazo) : '';
      this.checklistItems.set([]);

      this.form.reset(
        {
          titulo: t?.titulo ?? '',
          descricao: t?.descricao ?? '',
          prioridade: t?.prioridade ?? 'Media',
          periodicidade: t?.periodicidade ?? 'Avulso',
          prazo: this.prazoInicial,
          tempoEstimadoMinutos: t?.tempoEstimadoMinutos ?? null,
          responsavelId: '',
        },
        { emitEvent: false },
      );

      if (t?.modeloRecorrenteId) {
        this.form.controls.periodicidade.disable({ emitEvent: false });
      } else {
        this.form.controls.periodicidade.enable({ emitEvent: false });
      }

      if (t) {
        this.form.controls.responsavelId.clearValidators();
      } else {
        this.form.controls.responsavelId.setValidators([Validators.required]);
      }
      this.form.controls.responsavelId.updateValueAndValidity({ emitEvent: false });
    });
  }

  definirEstimativa(minutos: number | null): void {
    this.form.controls.tempoEstimadoMinutos.setValue(minutos);
  }

  confirmar(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    const t = this.ticket();
    const bruto = this.form.getRawValue();
    const titulo = bruto.titulo.trim();
    if (!titulo) {
      this.form.controls.titulo.setErrors({ required: true });
      return;
    }
    const descricao = bruto.descricao.trim() || null;
    const prazo = !bruto.prazo
      ? null
      : t && bruto.prazo === this.prazoInicial
        ? t.prazo
        : localParaIso(bruto.prazo);

    const tempoEstimadoMinutos =
      typeof bruto.tempoEstimadoMinutos === 'number' && Number.isFinite(bruto.tempoEstimadoMinutos)
        ? Math.round(bruto.tempoEstimadoMinutos)
        : null;

    if (t) {
      const edicao: EdicaoTicket = {
        titulo,
        descricao,
        prioridade: bruto.prioridade,
        periodicidade: bruto.periodicidade,
        prazo,
        tempoEstimadoMinutos,
      };
      this.salvo.emit(edicao);
    } else {
      const novo: NovoTicket = {
        titulo,
        descricao,
        prioridade: bruto.prioridade,
        periodicidade: bruto.periodicidade,
        prazo,
        responsavelId: bruto.responsavelId,
        checklist: this.checklistItems().map((i) => i.title),
        tempoEstimadoMinutos,
      };
      this.salvo.emit(novo);
    }
    this.aberto.set(false);
  }
}
