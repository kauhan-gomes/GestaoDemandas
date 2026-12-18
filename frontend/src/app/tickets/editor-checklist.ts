import { ChangeDetectionStrategy, Component, model, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';

/** Editor compacto e reutilizável de itens de checklist para criação de tickets e modelos recorrentes (DRY). */
@Component({
  selector: 'app-editor-checklist',
  imports: [MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule],
  template: `
    <div class="bloco-checklist" data-testid="editor-checklist">
      <div class="topo-editor">
        <span class="rotulo-secao">Checklist de subtarefas (opcional)</span>
        <span class="contador">{{ itens().length }}/30</span>
      </div>

      <div class="linha-adicionar">
        <mat-form-field appearance="outline" subscriptSizing="dynamic" class="campo-item">
          <mat-label>Nova subtarefa</mat-label>
          <input
            matInput
            maxlength="200"
            placeholder="Ex.: Conferir caixa, Validar Pix..."
            [value]="rascunho()"
            (input)="rascunho.set($any($event.target).value)"
            (keydown.enter)="aoEnter($event)"
            [disabled]="itens().length >= 30"
            data-testid="checklist-novo-campo"
          />
        </mat-form-field>
        <button
          mat-stroked-button
          type="button"
          (click)="adicionar()"
          [disabled]="!rascunho().trim() || itens().length >= 30"
          data-testid="checklist-adicionar-btn"
        >
          <mat-icon aria-hidden="true">add</mat-icon>
          Adicionar
        </button>
      </div>

      @if (itens().length > 0) {
        <ul class="lista-itens" data-testid="checklist-editor-lista">
          @for (item of itens(); track $index) {
            <li class="linha-item">
              <mat-icon aria-hidden="true" class="icone-check">check_box_outline_blank</mat-icon>
              <span class="texto-item">{{ item }}</span>
              <button
                mat-icon-button
                type="button"
                (click)="remover($index)"
                [attr.aria-label]="'Remover ' + item"
                data-testid="checklist-remover-item"
              >
                <mat-icon>close</mat-icon>
              </button>
            </li>
          }
        </ul>
      }
    </div>
  `,
  styles: `
    .bloco-checklist {
      padding: 12px;
      border-radius: 14px;
      background: var(--superficie-suave);
      border: 1px solid var(--borda-sutil);
      margin: 4px 0 8px;
    }
    .topo-editor {
      display: flex;
      align-items: center;
      justify-content: space-between;
      margin-bottom: 8px;
    }
    .rotulo-secao {
      font-size: 0.82rem;
      font-weight: 600;
      color: var(--texto-primario);
    }
    .contador {
      font-size: 0.76rem;
      font-variant-numeric: tabular-nums;
      color: var(--texto-secundario);
    }
    .linha-adicionar {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .campo-item {
      flex: 1;
    }
    .lista-itens {
      list-style: none;
      margin: 10px 0 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 6px;
    }
    .linha-item {
      display: flex;
      align-items: center;
      gap: 8px;
      padding: 4px 6px 4px 10px;
      border-radius: 10px;
      background: var(--superficie-cartao);
      border: 1px solid var(--borda-sutil);
      font-size: 0.86rem;
    }
    .icone-check {
      font-size: 18px;
      width: 18px;
      height: 18px;
      color: var(--texto-secundario);
      flex-shrink: 0;
    }
    .texto-item {
      flex: 1;
      min-width: 0;
      word-break: break-word;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EditorChecklist {
  readonly itens = model<string[]>([]);
  readonly rascunho = signal('');

  aoEnter(evento: Event): void {
    evento.preventDefault();
    this.adicionar();
  }

  adicionar(): void {
    const texto = this.rascunho().trim();
    if (!texto || this.itens().length >= 30) {
      return;
    }
    this.itens.update((atuais) => [...atuais, texto]);
    this.rascunho.set('');
  }

  remover(indice: number): void {
    this.itens.update((atuais) => atuais.filter((_, i) => i !== indice));
  }
}
