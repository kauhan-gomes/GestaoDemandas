import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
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
import { EditorChecklist } from '../../tickets/editor-checklist';
import { PRIORIDADES, Prioridade, ROTULO_PRIORIDADE } from '../../tickets/tickets.modelos';

export interface DadosDialogoModelo {
  modelo?: ModeloRecorrente;
  responsaveis?: ResponsavelOpcao[];
}

export type ResultadoDialogoModelo = CriarModelo | ConfiguracaoModelo;

/** Diálogo de criação/edição de modelo recorrente com prévia ao vivo das próximas 5 gerações. */
@Component({
  selector: 'app-dialogo-modelo',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatCheckboxModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    EditorChecklist,
  ],
  template: `
    <h2 mat-dialog-title>{{ ehEdicao ? 'Editar modelo recorrente' : 'Novo modelo recorrente' }}</h2>
    <mat-dialog-content>
      <div class="grade-dialogo">
        <form [formGroup]="form" class="formulario">
          <mat-form-field appearance="outline">
            <mat-label>Título do ticket gerado</mat-label>
            <input matInput maxlength="150" formControlName="titulo" data-testid="modelo-titulo" />
            @if (form.controls.titulo.hasError('required')) {
              <mat-error>Informe o título.</mat-error>
            }
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Descrição (opcional)</mat-label>
            <textarea matInput rows="2" maxlength="4000" formControlName="descricao" data-testid="modelo-descricao"></textarea>
          </mat-form-field>

          <div class="linha-dupla">
            <mat-form-field appearance="outline">
              <mat-label>Prioridade</mat-label>
              <mat-select formControlName="prioridade" data-testid="modelo-prioridade">
                @for (p of prioridades; track p) {
                  <mat-option [value]="p">{{ rotuloPrioridade[p] }}</mat-option>
                }
              </mat-select>
            </mat-form-field>

            @if (!ehEdicao) {
              <mat-form-field appearance="outline">
                <mat-label>Responsável</mat-label>
                <mat-select formControlName="responsavelId" data-testid="modelo-responsavel">
                  @for (r of responsaveis; track r.id) {
                    <mat-option [value]="r.id">
                      {{ r.nome }} — {{ r.filialNome }}
                      @if (r.resumoCarga) {
                        · ({{ r.resumoCarga }})
                      }
                    </mat-option>
                  }
                </mat-select>
                @if (form.controls.responsavelId.hasError('required')) {
                  <mat-error>Selecione o responsável.</mat-error>
                }
              </mat-form-field>
            } @else {
              <div class="responsavel-fixo">
                <span class="rotulo-mini">Responsável</span>
                <strong>{{ dados.modelo!.responsavelNome }}</strong>
                <span class="sub-mini">{{ dados.modelo!.filialNome }}</span>
              </div>
            }
          </div>

          <div class="linha-dupla">
            <mat-form-field appearance="outline">
              <mat-label>Frequência</mat-label>
              <mat-select formControlName="frequencia" (selectionChange)="aoMudarFrequencia()" data-testid="modelo-frequencia">
                @for (f of frequencias; track f) {
                  <mat-option [value]="f">{{ rotuloFrequencia[f] }}</mat-option>
                }
              </mat-select>
            </mat-form-field>

            @if (form.controls.frequencia.value === 'Semanal') {
              <mat-form-field appearance="outline">
                <mat-label>Dia da semana</mat-label>
                <mat-select formControlName="diaSemana" data-testid="modelo-dia-semana">
                  @for (d of diasSemana; track d) {
                    <mat-option [value]="d">{{ rotuloDia[d] }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
            } @else if (form.controls.frequencia.value === 'Mensal') {
              <mat-form-field appearance="outline">
                <mat-label>Dia do mês (1 a 31)</mat-label>
                <input matInput type="number" min="1" max="31" formControlName="diaMes" data-testid="modelo-dia-mes" />
                @if (form.controls.diaMes.invalid) {
                  <mat-error>Informe um dia entre 1 e 31.</mat-error>
                }
              </mat-form-field>
            }
          </div>

          <mat-checkbox formControlName="somenteDiasUteis" class="check" data-testid="modelo-somente-dias-uteis">
            Somente dias úteis (respeita expediente e feriados da filial)
          </mat-checkbox>

          <mat-form-field appearance="outline">
            <mat-label>Regra de prazo</mat-label>
            <mat-select formControlName="tipoPrazo" (selectionChange)="aoMudarTipoPrazo()" data-testid="modelo-tipo-prazo">
              @for (t of tiposPrazo; track t) {
                <mat-option [value]="t">{{ rotuloTipoPrazo[t] }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          @if (form.controls.tipoPrazo.value === 'Relativo') {
            <div class="linha-dupla">
              <mat-form-field appearance="outline">
                <mat-label>Dias após geração</mat-label>
                <input matInput type="number" min="0" max="365" formControlName="prazoDias" data-testid="modelo-prazo-dias" />
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>Horário do prazo</mat-label>
                <input matInput type="time" formControlName="prazoHora" data-testid="modelo-prazo-hora" />
              </mat-form-field>
            </div>
            <mat-checkbox formControlName="prazoEmDiasUteis" class="check" data-testid="modelo-prazo-dias-uteis">
              Contar prazo somente em dias úteis
            </mat-checkbox>
          }

          <div class="linha-dupla">
            <mat-form-field appearance="outline">
              <mat-label>Início da vigência</mat-label>
              <input matInput type="date" formControlName="dataInicio" data-testid="modelo-data-inicio" />
            </mat-form-field>
            <mat-form-field appearance="outline">
              <mat-label>Fim da vigência (opcional)</mat-label>
              <input matInput type="date" formControlName="dataFim" data-testid="modelo-data-fim" />
            </mat-form-field>
          </div>

          <mat-form-field appearance="outline">
            <mat-label>Tempo estimado por ocorrência em minutos (opcional)</mat-label>
            <input
              matInput
              type="number"
              min="5"
              max="2400"
              placeholder="Ex.: 30"
              formControlName="tempoEstimadoMinutos"
              data-testid="modelo-tempo-estimado"
            />
            <mat-hint>Herdado por cada ticket gerado (5 a 2400 min).</mat-hint>
            @if (form.controls.tempoEstimadoMinutos.invalid) {
              <mat-error>Informe entre 5 e 2400 minutos.</mat-error>
            }
          </mat-form-field>

          <div class="atalhos-tempo" aria-label="Atalhos de tempo estimado">
            <span class="rotulo-atalho">Atalhos:</span>
            @for (op of atalhosEstimativa; track op.minutos) {
              <button
                type="button"
                class="pilula-tempo"
                [class.ativa]="form.controls.tempoEstimadoMinutos.value === op.minutos"
                (click)="definirEstimativa(op.minutos)"
              >
                {{ op.rotulo }}
              </button>
            }
            @if (form.controls.tempoEstimadoMinutos.value !== null) {
              <button type="button" class="pilula-tempo pilula-limpar" (click)="definirEstimativa(null)">
                Limpar
              </button>
            }
          </div>

          <app-editor-checklist [(itens)]="checklist" />
        </form>

        <aside class="painel-previa" data-testid="painel-previa">
          <div class="previa-topo">
            <div>
              <h3>Próximas 5 gerações</h3>
              <p>Calculado no calendário real da filial do responsável.</p>
            </div>
            <button
              mat-icon-button
              type="button"
              (click)="atualizarPrevia()"
              [disabled]="carregandoPrevia()"
              aria-label="Atualizar prévia"
            >
              <mat-icon>refresh</mat-icon>
            </button>
          </div>

          @if (carregandoPrevia()) {
            <mat-progress-bar mode="indeterminate" class="progresso" />
          }

          @if (erroPrevia(); as erro) {
            <p class="erro-previa" role="alert" data-testid="previa-erro">{{ erro }}</p>
          } @else if (previa().length === 0) {
            <p class="vazio-previa">
              Selecione o responsável e a regra para visualizar as próximas datas de geração.
            </p>
          } @else {
            <ol class="lista-previa" data-testid="lista-previa">
              @for (item of previa(); track item.chavePeriodo) {
                <li data-testid="item-previa">
                  <div class="previa-linha-topo">
                    <span class="chave">{{ item.chavePeriodo }}</span>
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
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="null">Cancelar</button>
      <button
        mat-flat-button
        type="button"
        (click)="confirmar()"
        [disabled]="form.invalid"
        data-testid="modelo-salvar"
      >
        {{ ehEdicao ? 'Salvar alterações' : 'Criar modelo' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .grade-dialogo {
      display: grid;
      grid-template-columns: minmax(0, 1.3fr) minmax(260px, 0.9fr);
      gap: 20px;
      padding-top: 6px;
      min-width: min(820px, 86vw);

      @media (max-width: 780px) {
        grid-template-columns: 1fr;
        min-width: min(460px, 86vw);
      }
    }
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 4px;
    }
    .linha-dupla {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 12px;

      @media (max-width: 520px) {
        grid-template-columns: 1fr;
      }
    }
    .check {
      margin: -4px 0 12px;
    }
    .atalhos-tempo {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 6px;
      margin: -2px 0 8px;
    }
    .rotulo-atalho {
      font-size: 0.78rem;
      color: var(--texto-secundario);
      margin-right: 2px;
    }
    .pilula-tempo {
      border: 1px solid var(--borda-sutil);
      background: var(--superficie-suave);
      color: var(--texto-primario);
      border-radius: 999px;
      padding: 3px 10px;
      font-size: 0.76rem;
      font-weight: 500;
      cursor: pointer;

      &.ativa {
        background: var(--acento-suave);
        border-color: var(--acento);
        color: var(--acento);
        font-weight: 600;
      }
    }
    .pilula-limpar {
      color: var(--texto-secundario);
    }
    .responsavel-fixo {
      display: flex;
      flex-direction: column;
      justify-content: center;
      padding: 8px 12px;
      border-radius: 12px;
      background: var(--superficie-suave);
      border: 1px solid var(--borda-sutil);
      margin-bottom: 20px;
    }
    .rotulo-mini {
      font-size: 0.72rem;
      text-transform: uppercase;
      letter-spacing: 0.03em;
      color: var(--texto-secundario);
    }
    .sub-mini {
      font-size: 0.8rem;
      color: var(--texto-secundario);
    }
    .painel-previa {
      padding: 16px;
      border-radius: 16px;
      background: var(--superficie-suave);
      border: 1px solid var(--borda-sutil);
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
        font-weight: 650;
        letter-spacing: -0.015em;
      }

      p {
        margin: 3px 0 0;
        font-size: 0.78rem;
        color: var(--texto-secundario);
      }
    }
    .progresso {
      margin-bottom: 10px;
      border-radius: 999px;
      overflow: hidden;
    }
    .erro-previa {
      margin: 0;
      padding: 10px 12px;
      border-radius: 10px;
      background: rgba(215, 0, 21, 0.08);
      color: var(--mat-sys-error);
      font-size: 0.83rem;
    }
    .vazio-previa {
      margin: 0;
      font-size: 0.84rem;
      color: var(--texto-secundario);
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
        background: var(--superficie-cartao);
        border: 1px solid var(--borda-sutil);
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
    .chave {
      font-family: ui-monospace, 'SF Mono', Consolas, monospace;
      font-size: 0.76rem;
      font-weight: 600;
      padding: 1px 8px;
      border-radius: 999px;
      background: var(--acento-suave);
      color: var(--acento);
    }
    .geracao {
      font-size: 0.82rem;
      font-weight: 500;
      color: var(--texto-primario);
    }
    .previa-prazo {
      font-size: 0.79rem;
      color: var(--texto-secundario);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DialogoModelo implements OnInit {
  readonly dados = inject<DadosDialogoModelo>(MAT_DIALOG_DATA);
  private readonly referencia = inject(MatDialogRef<DialogoModelo, ResultadoDialogoModelo | null>);
  private readonly modelosApi = inject(ModelosService);
  private readonly destroyRef = inject(DestroyRef);

  readonly ehEdicao = Boolean(this.dados.modelo);
  readonly responsaveis = this.dados.responsaveis ?? [];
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
  readonly checklist = signal<string[]>([...(this.dados.modelo?.checklist ?? [])]);
  readonly atalhosEstimativa = [
    { minutos: 15, rotulo: '15 min' },
    { minutos: 30, rotulo: '30 min' },
    { minutos: 60, rotulo: '1 h' },
    { minutos: 120, rotulo: '2 h' },
    { minutos: 240, rotulo: '4 h' },
  ];

  private chamadaPrevia = 0;

  readonly form = new FormGroup({
    titulo: new FormControl(this.dados.modelo?.titulo ?? '', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(150)],
    }),
    descricao: new FormControl(this.dados.modelo?.descricao ?? '', {
      nonNullable: true,
      validators: [Validators.maxLength(4000)],
    }),
    prioridade: new FormControl<Prioridade>(this.dados.modelo?.prioridade ?? 'Media', { nonNullable: true }),
    responsavelId: new FormControl(this.dados.modelo?.responsavelId ?? '', {
      nonNullable: true,
      validators: this.ehEdicao ? [] : [Validators.required],
    }),
    frequencia: new FormControl<Frequencia>(this.dados.modelo?.frequencia ?? 'Diaria', { nonNullable: true }),
    diaSemana: new FormControl<DiaSemana | null>(this.dados.modelo?.diaSemana ?? 'Monday'),
    diaMes: new FormControl<number | null>(this.dados.modelo?.diaMes ?? 1),
    somenteDiasUteis: new FormControl(this.dados.modelo?.somenteDiasUteis ?? true, { nonNullable: true }),
    tipoPrazo: new FormControl<TipoPrazo>(this.dados.modelo?.tipoPrazo ?? 'FimDoExpediente', { nonNullable: true }),
    prazoDias: new FormControl<number | null>(this.dados.modelo?.prazoDias ?? 1),
    prazoHora: new FormControl(this.dados.modelo?.prazoHora ? normalizarHora(this.dados.modelo.prazoHora) : '18:00', {
      nonNullable: true,
    }),
    prazoEmDiasUteis: new FormControl(this.dados.modelo?.prazoEmDiasUteis ?? true, { nonNullable: true }),
    dataInicio: new FormControl(this.dados.modelo?.dataInicio ?? hojeIsoLocal(), {
      nonNullable: true,
      validators: [Validators.required],
    }),
    dataFim: new FormControl(this.dados.modelo?.dataFim ?? '', { nonNullable: true }),
    tempoEstimadoMinutos: new FormControl<number | null>(this.dados.modelo?.tempoEstimadoMinutos ?? null, {
      validators: [Validators.min(5), Validators.max(2400)],
    }),
  });

  definirEstimativa(minutos: number | null): void {
    this.form.controls.tempoEstimadoMinutos.setValue(minutos);
  }

  ngOnInit(): void {
    this.aoMudarFrequencia();
    this.aoMudarTipoPrazo();

    this.form.valueChanges.pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      void this.atualizarPrevia();
    });

    if (this.ehEdicao) {
      void this.atualizarPrevia();
    }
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
    const responsavelId = this.ehEdicao ? this.dados.modelo!.responsavelId : bruto.responsavelId;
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
    const cfg = montarConfiguracao({ ...bruto, checklist: this.checklist() });
    if (!cfg.titulo) {
      this.form.controls.titulo.setErrors({ required: true });
      return;
    }

    if (this.ehEdicao) {
      this.referencia.close(cfg);
    } else {
      const criar: CriarModelo = { ...cfg, responsavelId: bruto.responsavelId };
      this.referencia.close(criar);
    }
  }
}
