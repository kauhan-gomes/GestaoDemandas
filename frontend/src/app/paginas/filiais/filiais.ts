import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  KuiBadge,
  KuiButton,
  KuiCallout,
  KuiCard,
  KuiCheckbox,
  KuiEmptyState,
  KuiFormField,
  KuiIcon,
  KuiIconButton,
  KuiInput,
  KuiProgressBar,
  KuiToastService,
} from '@kauhan/ui';
import { DiaSemana, FilialDetalhe, FilialResumo, NovaFilial, ROTULO_DIA } from '../../admin/admin.modelos';
import {
  expedientesParaGrade,
  gradeExpedientePadrao,
  gradeParaExpedientes,
  LinhaExpediente,
  validarGradeExpediente,
} from '../../admin/admin.regras';
import { FiliaisService } from '../../admin/filiais.service';
import { DialogoFilial } from './dialogo-filial';

/** Gestão de filiais (gestora) usando componentes @kauhan/ui. */
@Component({
  selector: 'app-filiais',
  imports: [
    ReactiveFormsModule,
    KuiBadge,
    KuiButton,
    KuiCallout,
    KuiCard,
    KuiCheckbox,
    KuiEmptyState,
    KuiFormField,
    KuiIcon,
    KuiIconButton,
    KuiInput,
    KuiProgressBar,
    DialogoFilial,
  ],
  templateUrl: './filiais.html',
  styleUrl: './filiais.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Filiais implements OnInit {
  private readonly filiaisApi = inject(FiliaisService);
  private readonly avisos = inject(KuiToastService);

  readonly rotuloDia = ROTULO_DIA;

  readonly lista = signal<FilialResumo[]>([]);
  readonly selecionada = signal<FilialDetalhe | null>(null);
  readonly grade = signal<LinhaExpediente[]>([]);
  readonly carregando = signal(false);
  readonly salvando = signal(false);
  readonly modalNovaFilial = signal(false);

  readonly nomeCtrl = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(80)],
  });
  readonly feriadoDataCtrl = new FormControl('', { nonNullable: true, validators: [Validators.required] });
  readonly feriadoDescCtrl = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(100)],
  });

  readonly erroGrade = computed(() => validarGradeExpediente(this.grade()));
  private selecaoSeq = 0;

  ngOnInit(): void {
    void this.carregarLista();
  }

  async carregarLista(selecionarId?: string): Promise<void> {
    this.carregando.set(true);
    try {
      const todas = await this.filiaisApi.listar();
      this.lista.set(todas);
      const alvo = selecionarId ?? this.selecionada()?.id ?? todas[0]?.id;
      if (alvo && todas.some((f) => f.id === alvo)) {
        await this.selecionar(alvo);
      } else {
        this.selecionada.set(null);
      }
    } finally {
      this.carregando.set(false);
    }
  }

  async selecionar(id: string): Promise<void> {
    const seq = ++this.selecaoSeq;
    this.carregando.set(true);
    try {
      const detalhe = await this.filiaisApi.obter(id);
      if (seq === this.selecaoSeq) {
        this.aplicarDetalhe(detalhe);
      }
    } finally {
      if (seq === this.selecaoSeq) {
        this.carregando.set(false);
      }
    }
  }

  novaFilial(): void {
    this.modalNovaFilial.set(true);
  }

  async criarFilial(dados: NovaFilial): Promise<void> {
    this.salvando.set(true);
    try {
      const criada = await this.filiaisApi.criar(dados);
      this.avisos.success(`Filial "${criada.nome}" criada.`);
      this.selecaoSeq++;
      this.aplicarDetalhe(criada);
      const todas = await this.filiaisApi.listar();
      this.lista.set(todas);
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.salvando.set(false);
    }
  }

  async salvarNome(): Promise<void> {
    const atual = this.selecionada();
    const novo = this.nomeCtrl.value.trim();
    if (!atual || !novo || this.nomeCtrl.invalid) return;
    this.salvando.set(true);
    try {
      const atualizada = await this.filiaisApi.renomear(atual.id, novo);
      this.aplicarDetalhe(atualizada);
      this.lista.update((l) => l.map((f) => (f.id === atualizada.id ? { ...f, nome: atualizada.nome } : f)));
      this.avisos.success('Nome da filial atualizado.');
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.salvando.set(false);
    }
  }

  async alternarAtiva(): Promise<void> {
    const atual = this.selecionada();
    if (!atual) return;
    this.salvando.set(true);
    try {
      if (atual.ativa) {
        await this.filiaisApi.desativar(atual.id);
        this.avisos.info(`Filial "${atual.nome}" desativada.`);
      } else {
        await this.filiaisApi.ativar(atual.id);
        this.avisos.success(`Filial "${atual.nome}" ativada.`);
      }
      await this.carregarLista(atual.id);
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.salvando.set(false);
    }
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

  async salvarExpediente(): Promise<void> {
    const atual = this.selecionada();
    if (!atual || this.erroGrade()) return;
    this.salvando.set(true);
    try {
      const atualizada = await this.filiaisApi.definirExpediente(atual.id, gradeParaExpedientes(this.grade()));
      this.aplicarDetalhe(atualizada);
      this.avisos.success('Expediente salvo.');
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.salvando.set(false);
    }
  }

  async adicionarFeriado(): Promise<void> {
    const atual = this.selecionada();
    const data = this.feriadoDataCtrl.value;
    const descricao = this.feriadoDescCtrl.value.trim();
    if (!atual || !data || !descricao) return;
    this.salvando.set(true);
    try {
      const atualizada = await this.filiaisApi.adicionarDataSemExpediente(atual.id, data, descricao);
      this.aplicarDetalhe(atualizada);
      this.feriadoDataCtrl.setValue('');
      this.feriadoDescCtrl.setValue('');
      this.avisos.success('Data sem expediente adicionada.');
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.salvando.set(false);
    }
  }

  async removerFeriado(data: string): Promise<void> {
    const atual = this.selecionada();
    if (!atual) return;
    this.salvando.set(true);
    try {
      const atualizada = await this.filiaisApi.removerDataSemExpediente(atual.id, data);
      this.aplicarDetalhe(atualizada);
      this.avisos.info('Data sem expediente removida.');
    } catch {
      // Erro exibido pelo interceptor.
    } finally {
      this.salvando.set(false);
    }
  }

  formatarDataIso(dataIso: string): string {
    const [ano, mes, dia] = dataIso.split('-');
    return ano && mes && dia ? `${dia}/${mes}/${ano}` : dataIso;
  }

  private aplicarDetalhe(detalhe: FilialDetalhe): void {
    this.selecionada.set(detalhe);
    this.nomeCtrl.setValue(detalhe.nome);
    this.grade.set(expedientesParaGrade(detalhe.expedientes));
  }
}
