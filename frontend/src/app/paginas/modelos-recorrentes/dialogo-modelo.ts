import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  model,
  OnInit,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  KuiBadge,
  KuiButton,
  KuiCallout,
  KuiCheckbox,
  KuiChecklistEditor,
  KuiChecklistItem,
  KuiDurationPresets,
  KuiFormField,
  KuiIconButton,
  KuiInput,
  KuiModal,
  KuiProgressBar,
} from '@kauhan/ui';
import { debounceTime } from 'rxjs';
import { DIAS_SEMANA, DiaSemana, ROTULO_DIA } from '../../admin/admin.modelos';
import { normalizarHora } from '../../admin/admin.regras';
import { mensagemDeErro } from '../../core/erros';
import {
  ConfiguracaoModelo,
  CriarModelo,
  FREQUENCIAS,
  Frequencia,
  ModeloRecorrente,
  PreviaGeracao,
  ROTULO_FREQUENCIA,
  ROTULO_TIPO_PRAZO,
  TIPOS_PRAZO,
  TipoPrazo,
} from '../../modelos/modelos.modelos';
import { hojeIsoLocal, montarConfiguracao } from '../../modelos/modelos.regras';
import { ModelosService } from '../../modelos/modelos.service';
import { ResponsavelOpcao } from '../../tickets/dialogo-ticket';
import { PRIORIDADES, Prioridade, ROTULO_PRIORIDADE } from '../../tickets/tickets.modelos';

export type ResultadoDialogoModelo = CriarModelo | ConfiguracaoModelo;

/** Modal (@kauhan/ui) de criação/edição de modelo recorrente com prévia ao vivo das próximas 5 gerações. */
@Component({
  selector: 'app-dialogo-modelo',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    KuiModal,
    KuiFormField,
    KuiInput,
    KuiCheckbox,
    KuiButton,
    KuiIconButton,
    KuiProgressBar,
    KuiCallout,
    KuiBadge,
    KuiDurationPresets,
    KuiChecklistEditor,
  ],
  template: `
    <kui-modal
      [(open)]="aberto"
      [title]="ehEdicao() ? 'Editar modelo recorrente' : 'Novo modelo recorrente'"
      size="lg"
    >
      <div class="grade-dialogo">
        <form [formGroup]="form" class="formulario">
          <kui-form-field
            label="Título do ticket gerado"
            forId="modelo-titulo"
            required
            [error]="form.controls.titulo.touched && form.controls.titulo.hasError('required') ? 'Informe o título.' : ''"
          >
            <input
              kui-input
              id="modelo-titulo"
              maxlength="150"
              formControlName="titulo"
              [invalid]="form.controls.titulo.touched && form.controls.titulo.invalid"
              data-testid="modelo-titulo"
            />
          </kui-form-field>

          <kui-form-field label="Descrição (opcional)" forId="modelo-descricao">
            <textarea
              kui-textarea
              id="modelo-descricao"
              rows="2"
              maxlength="4000"
              formControlName="descricao"
              data-testid="modelo-descricao"
            ></textarea>
          </kui-form-field>

          <div class="linha-dupla">
            <kui-form-field label="Prioridade" forId="modelo-prioridade">
              <select kui-select id="modelo-prioridade" formControlName="prioridade" data-testid="modelo-prioridade">
                @for (p of prioridades; track p) {
                  <option [value]="p">{{ rotuloPrioridade[p] }}</option>
                }
              </select>
            </kui-form-field>

            @if (!ehEdicao()) {
              <kui-form-field
                label="Responsável"
                forId="modelo-responsavel"
                required
                [error]="form.controls.responsavelId.touched && form.controls.responsavelId.invalid ? 'Selecione o responsável.' : ''"
              >
                <select
                  kui-select
                  id="modelo-responsavel"
                  formControlName="responsavelId"
                  [invalid]="form.controls.responsavelId.touched && form.controls.responsavelId.invalid"
                  data-testid="modelo-responsavel"
                >
                  <option value="" disabled>Selecione o responsável...</option>
                  @for (r of responsaveis(); track r.id) {
                    <option [value]="r.id">
                      {{ r.nome }} — {{ r.filialNome }}{{ r.resumoCarga ? ' · (' + r.resumoCarga + ')' : '' }}
                    </option>
                  }
                </select>
              </kui-form-field>
            } @else if (modelo(); as m) {
              <div class="responsavel-fixo">
                <span class="rotulo-mini">Responsável</span>
                <strong>{{ m.responsavelNome }}</strong>
                <span class="sub-mini">{{ m.filialNome }}</span>
              </div>
            }
          </div>

          <div class="linha-dupla">
            <kui-form-field label="Frequência" forId="modelo-frequencia">
              <select
                kui-select
                id="modelo-frequencia"
                formControlName="frequencia"
                (change)="aoMudarFrequencia()"
                data-testid="modelo-frequencia"
              >
                @for (f of frequencias; track f) {
                  <option [value]="f">{{ rotuloFrequencia[f] }}</option>
                }
              </select>
            </kui-form-field>

            @if (form.controls.frequencia.value === 'Semanal') {
              <kui-form-field label="Dia da semana" forId="modelo-dia-semana">
                <select kui-select id="modelo-dia-semana" formControlName="diaSemana" data-testid="modelo-dia-semana">
                  @for (d of diasSemana; track d) {
                    <option [value]="d">{{ rotuloDia[d] }}</option>
                  }
                </select>
              </kui-form-field>
            } @else if (form.controls.frequencia.value === 'Mensal') {
              <kui-form-field
                label="Dia do mês (1 a 31)"
                forId="modelo-dia-mes"
                [error]="form.controls.diaMes.invalid ? 'Informe um dia entre 1 e 31.' : ''"
              >
                <input
                  kui-input
                  id="modelo-dia-mes"
                  type="number"
                  min="1"
                  max="31"
                  formControlName="diaMes"
                  [invalid]="form.controls.diaMes.invalid"
                  data-testid="modelo-dia-mes"
                />
              </kui-form-field>
            }
          </div>

          <kui-checkbox formControlName="somenteDiasUteis" data-testid="modelo-somente-dias-uteis">
            Somente dias úteis (respeita expediente e feriados da filial)
          </kui-checkbox>

          <kui-form-field label="Regra de prazo" forId="modelo-tipo-prazo">
            <select
              kui-select
              id="modelo-tipo-prazo"
              formControlName="tipoPrazo"
              (change)="aoMudarTipoPrazo()"
              data-testid="modelo-tipo-prazo"
            >
              @for (t of tiposPrazo; track t) {
                <option [value]="t">{{ rotuloTipoPrazo[t] }}</option>
              }
            </select>
          </kui-form-field>

          @if (form.controls.tipoPrazo.value === 'Relativo') {
            <div class="linha-dupla">
              <kui-form-field label="Dias após geração" forId="modelo-prazo-dias">
                <input
                  kui-input
                  id="modelo-prazo-dias"
                  type="number"
                  min="0"
                  max="365"
                  formControlName="prazoDias"
                  data-testid="modelo-prazo-dias"
                />
              </kui-form-field>
              <kui-form-field label="Horário do prazo" forId="modelo-prazo-hora">
                <input
                  kui-input
                  id="modelo-prazo-hora"
                  type="time"
                  formControlName="prazoHora"
                  data-testid="modelo-prazo-hora"
                />
              </kui-form-field>
            </div>
            <kui-checkbox formControlName="prazoEmDiasUteis" data-testid="modelo-prazo-dias-uteis">
              Contar prazo somente em dias úteis
            </kui-checkbox>
          }

          <div class="linha-dupla">
            <kui-form-field label="Início da vigência" forId="modelo-data-inicio">
              <input
                kui-input
                id="modelo-data-inicio"
                type="date"
                formControlName="dataInicio"
                data-testid="modelo-data-inicio"
              />
            </kui-form-field>
            <kui-form-field label="Fim da vigência (opcional)" forId="modelo-data-fim">
              <input
                kui-input
                id="modelo-data-fim"
                type="date"
                formControlName="dataFim"
                data-testid="modelo-data-fim"
              />
            </kui-form-field>
          </div>

          <kui-form-field
            label="Tempo estimado por ocorrência em minutos (opcional)"
            forId="modelo-tempo-estimado"
            hint="Herdado por cada ticket gerado (5 a 2400 min)."
            [error]="form.controls.tempoEstimadoMinutos.invalid ? 'Informe entre 5 e 2400 minutos.' : ''"
          >
            <input
              kui-input
              id="modelo-tempo-estimado"
              type="number"
              min="5"
              max="2400"
              placeholder="Ex.: 30"
              formControlName="tempoEstimadoMinutos"
              [invalid]="form.controls.tempoEstimadoMinutos.invalid"
              data-testid="modelo-tempo-estimado"
            />
          </kui-form-field>

          <kui-duration-presets
            [value]="form.controls.tempoEstimadoMinutos.value"
            (valueChange)="definirEstimativa($event)"
            ariaLabel="Atalhos de tempo estimado"
          />

          <kui-checklist-editor
            heading="Checklist padrão (opcional)"
            placeholder="Ex.: Conferir documentos..."
            [(items)]="checklistItems"
          />
        </form>

        <aside class="painel-previa" data-testid="painel-previa">
          <div class="previa-topo">
            <div>
              <h3>Próximas 5 gerações</h3>
              <p>Calculado no calendário real da filial do responsável.</p>
            </div>
            <button
              kui-icon-button
              variant="ghost"
              size="sm"
              type="button"
              (click)="atualizarPrevia()"
              [disabled]="carregandoPrevia()"
              aria-label="Atualizar prévia"
            >
              <span aria-hidden="true">↻</span>
            </button>
          </div>

          @if (carregandoPrevia()) {
            <kui-progress-bar indeterminate size="xs" class="progresso" label="Calculando prévia" />
          }

          @if (erroPrevia(); as erro) {
            <kui-callout tone="danger">
              <span role="alert" data-testid="previa-erro">{{ erro }}</span>
            </kui-callout>
          } @else if (previa().length === 0) {
            <p class="vazio-previa">
              Selecione o responsável e a regra para visualizar as próximas datas de geração.
            </p>
          } @else {
            <ol class="lista-previa" data-testid="lista-previa">
              @for (item of previa(); track item.chavePeriodo) {
                <li data-testid="item-previa">
                  <div class="previa-linha-topo">
                    <kui-badge tone="primary" size="sm" mono>{{ item.chavePeriodo }}</kui-badge>
                    <span class="geracao">{{ item.instanteGeracao | date: 'dd/MM/yyyy HH:mm' }}</span>
                  </div>
                  <div class="previa-prazo">
                    Prazo:
                    @if (item.prazo) {
                      <strong>{{ item.prazo | date: 'dd/MM/yyyy HH:mm' }}</strong>
                    } @else {
                      <strong>Indefinido</strong>
                    }
                  </div>
                </li>
              }
            </ol>
          }
        </aside>
      </div>

      <ng-container kuiModalFooter>
        <button kui-button variant="ghost" type="button" (click)="aberto.set(false)">Cancelar</button>
        <button
          kui-button
          variant="primary"
          type="button"
          (click)="confirmar()"
          [disabled]="form.invalid"
          data-testid="modelo-salvar"
        >
          {{ ehEdicao() ? 'Salvar alterações' : 'Criar modelo' }}
        </button>
      </ng-container>
    </kui-modal>
  `,
  styles: `
    .grade-dialogo {
      display: grid;
      grid-template-columns: minmax(0, 1.35fr) minmax(250px, 0.9fr);
      gap: 20px;
      padding-top: 4px;

      @media (max-width: 780px) {
        grid-template-columns: 1fr;
      }
    }
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .linha-dupla {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 12px;

      @media (max-width: 520px) {
        grid-template-columns: 1fr;
      }
    }
    .responsavel-fixo {
      display: flex;
      flex-direction: column;
      justify-content: center;
      padding: 8px 12px;
      border-radius: 12px;
      background: var(--kui-bg-subtle);
      border: 1px solid var(--kui-border-subtle);
    }
    .rotulo-mini {
      font-size: 0.72rem;
      text-transform: uppercase;
      letter-spacing: 0.03em;
      color: var(--kui-text-secondary);
    }
    .sub-mini {
      font-size: 0.8rem;
      color: var(--kui-text-secondary);
    }
    .painel-previa {
      padding: 16px;
      border-radius: 16px;
      background: var(--kui-bg-subtle);
      border: 1px solid var(--kui-border-subtle);
      align-self: start;
    }
    .previa-topo {
      display: flex;
      align-items: flex-start;
      justify-content: space-between;
      gap: 8px;
      margin-bottom: 12px;

      h3 {
        margin: 0;
        font-size: 0.96rem;
        font-weight: 700;
        letter-spacing: -0.015em;
      }

      p {
        margin: 3px 0 0;
        font-size: 0.78rem;
        color: var(--kui-text-secondary);
      }
    }
    .vazio-previa {
      margin: 0;
      font-size: 0.84rem;
      color: var(--kui-text-secondary);
    }
    .lista-previa {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 8px;

      li {
        padding: 10px 12px;
        border-radius: 12px;
        background: var(--kui-bg-surface);
        border: 1px solid var(--kui-border-subtle);
        font-variant-numeric: tabular-nums;
      }
    }
    .previa-linha-topo {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      margin-bottom: 4px;
    }
    .geracao {
      font-size: 0.82rem;
      font-weight: 500;
      color: var(--kui-text-primary);
    }
    .previa-prazo {
      font-size: 0.79rem;
      color: var(--kui-text-secondary);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoModelo implements OnInit {
  readonly aberto = model<boolean>(false);
  readonly modelo = input<ModeloRecorrente | null>(null);
  readonly responsaveis = input<readonly ResponsavelOpcao[]>([]);
  readonly salvo = output<ResultadoDialogoModelo>();

  private readonly modelosApi = inject(ModelosService);
  private readonly destroyRef = inject(DestroyRef);

  readonly ehEdicao = computed(() => Boolean(this.modelo()));
  readonly prioridades = PRIORIDADES;
  readonly frequencias = FREQUENCIAS;
  readonly tiposPrazo = TIPOS_PRAZO;
  readonly diasSemana = DIAS_SEMANA;
  readonly rotuloPrioridade = ROTULO_PRIORIDADE;
  readonly rotuloFrequencia = ROTULO_FREQUENCIA;
  readonly rotuloTipoPrazo = ROTULO_TIPO_PRAZO;
  readonly rotuloDia = ROTULO_DIA;

  readonly previa = signal<PreviaGeracao[]>([]);
  readonly carregandoPrevia = signal(false);
  readonly erroPrevia = signal<string | null>(null);
  readonly checklistItems = signal<readonly KuiChecklistItem[]>([]);

  private chamadaPrevia = 0;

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
    responsavelId: new FormControl('', { nonNullable: true }),
    frequencia: new FormControl<Frequencia>('Diaria', { nonNullable: true }),
    diaSemana: new FormControl<DiaSemana | null>('Monday'),
    diaMes: new FormControl<number | null>(1),
    somenteDiasUteis: new FormControl(true, { nonNullable: true }),
    tipoPrazo: new FormControl<TipoPrazo>('FimDoExpediente', { nonNullable: true }),
    prazoDias: new FormControl<number | null>(1),
    prazoHora: new FormControl('18:00', { nonNullable: true }),
    prazoEmDiasUteis: new FormControl(true, { nonNullable: true }),
    dataInicio: new FormControl(hojeIsoLocal(), {
      nonNullable: true,
      validators: [Validators.required],
    }),
    dataFim: new FormControl('', { nonNullable: true }),
    tempoEstimadoMinutos: new FormControl<number | null>(null, {
      validators: [Validators.min(5), Validators.max(2400)],
    }),
  });

  constructor() {
    effect(() => {
      if (!this.aberto()) return;
      const m = this.modelo();
      this.previa.set([]);
      this.erroPrevia.set(null);
      this.checklistItems.set(
        (m?.checklist ?? []).map((t, idx) => ({ id: `m-cl-${idx}`, title: t, done: false })),
      );

      this.form.reset(
        {
          titulo: m?.titulo ?? '',
          descricao: m?.descricao ?? '',
          prioridade: m?.prioridade ?? 'Media',
          responsavelId: m?.responsavelId ?? '',
          frequencia: m?.frequencia ?? 'Diaria',
          diaSemana: m?.diaSemana ?? 'Monday',
          diaMes: m?.diaMes ?? 1,
          somenteDiasUteis: m?.somenteDiasUteis ?? true,
          tipoPrazo: m?.tipoPrazo ?? 'FimDoExpediente',
          prazoDias: m?.prazoDias ?? 1,
          prazoHora: m?.prazoHora ? normalizarHora(m.prazoHora) : '18:00',
          prazoEmDiasUteis: m?.prazoEmDiasUteis ?? true,
          dataInicio: m?.dataInicio ?? hojeIsoLocal(),
          dataFim: m?.dataFim ?? '',
          tempoEstimadoMinutos: m?.tempoEstimadoMinutos ?? null,
        },
        { emitEvent: false },
      );

      if (m) {
        this.form.controls.responsavelId.clearValidators();
      } else {
        this.form.controls.responsavelId.setValidators([Validators.required]);
      }
      this.form.controls.responsavelId.updateValueAndValidity({ emitEvent: false });
      this.aoMudarFrequencia();
      this.aoMudarTipoPrazo();

      if (m) {
        void this.atualizarPrevia();
      }
    });
  }

  definirEstimativa(minutos: number | null): void {
    this.form.controls.tempoEstimadoMinutos.setValue(minutos);
  }

  ngOnInit(): void {
    this.form.valueChanges.pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      if (this.aberto()) {
        void this.atualizarPrevia();
      }
    });
  }

  aoMudarFrequencia(): void {
    const freq = this.form.controls.frequencia.value;
    const diaSemana = this.form.controls.diaSemana;
    const diaMes = this.form.controls.diaMes;

    if (freq === 'Semanal') {
      if (!diaSemana.value) diaSemana.setValue('Monday', { emitEvent: false });
      diaSemana.setValidators([Validators.required]);
      diaMes.clearValidators();
    } else if (freq === 'Mensal') {
      if (!diaMes.value) diaMes.setValue(1, { emitEvent: false });
      diaMes.setValidators([Validators.required, Validators.min(1), Validators.max(31)]);
      diaSemana.clearValidators();
    } else {
      diaSemana.clearValidators();
      diaMes.clearValidators();
    }
    diaSemana.updateValueAndValidity({ emitEvent: false });
    diaMes.updateValueAndValidity({ emitEvent: false });
  }

  aoMudarTipoPrazo(): void {
    const relativo = this.form.controls.tipoPrazo.value === 'Relativo';
    const dias = this.form.controls.prazoDias;
    const hora = this.form.controls.prazoHora;

    if (relativo) {
      if (dias.value === null) dias.setValue(1, { emitEvent: false });
      if (!hora.value) hora.setValue('18:00', { emitEvent: false });
      dias.setValidators([Validators.required, Validators.min(0), Validators.max(365)]);
      hora.setValidators([Validators.required]);
    } else {
      dias.clearValidators();
      hora.clearValidators();
    }
    dias.updateValueAndValidity({ emitEvent: false });
    hora.updateValueAndValidity({ emitEvent: false });
  }

  async atualizarPrevia(): Promise<void> {
    const bruto = this.form.getRawValue();
    const m = this.modelo();
    const responsavelId = m ? m.responsavelId : bruto.responsavelId;
    if (!responsavelId || !bruto.dataInicio) {
      this.previa.set([]);
      this.erroPrevia.set(null);
      return;
    }

    const numero = ++this.chamadaPrevia;
    this.carregandoPrevia.set(true);
    this.erroPrevia.set(null);
    try {
      const cfg = montarConfiguracao({ ...bruto, titulo: bruto.titulo.trim() || 'Prévia' });
      const resultado = await this.modelosApi.previa({ ...cfg, responsavelId });
      if (numero === this.chamadaPrevia) {
        this.previa.set(resultado);
      }
    } catch (erro: unknown) {
      if (numero !== this.chamadaPrevia) return;
      this.previa.set([]);
      if (erro instanceof HttpErrorResponse) {
        this.erroPrevia.set(mensagemDeErro(erro.status, erro.error));
      } else {
        this.erroPrevia.set('Não foi possível calcular a prévia.');
      }
    } finally {
      if (numero === this.chamadaPrevia) {
        this.carregandoPrevia.set(false);
      }
    }
  }

  confirmar(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    const bruto = this.form.getRawValue();
    const checklist = this.checklistItems().map((i) => i.title);
    const cfg = montarConfiguracao({ ...bruto, checklist });
    if (!cfg.titulo) {
      this.form.controls.titulo.setErrors({ required: true });
      return;
    }

    if (this.ehEdicao()) {
      this.salvo.emit(cfg);
    } else {
      const criar: CriarModelo = { ...cfg, responsavelId: bruto.responsavelId };
      this.salvo.emit(criar);
    }
    this.aberto.set(false);
  }
}
