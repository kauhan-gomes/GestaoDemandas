import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Assinatura visual oficial do sistema (Conceito C — Ticket & Check Geométrico).
 * Reutiliza o vetor canônico `favicon.svg` (DRY) em modo símbolo ou assinatura horizontal.
 */
@Component({
  selector: 'app-marca',
  template: `
    <span class="marca-raiz" [class]="'marca-raiz tamanho-' + tamanho()">
      <img
        class="simbolo"
        src="/favicon.svg?v=2"
        alt=""
        aria-hidden="true"
        [attr.width]="px()"
        [attr.height]="px()"
        decoding="async"
      />
      @if (mostrarTexto()) {
        <span class="textos">
          <span class="nome">Gestão de Demandas</span>
          @if (subtitulo(); as sub) {
            <span class="subtitulo">{{ sub }}</span>
          }
        </span>
      }
    </span>
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
    }

    .marca-raiz {
      display: inline-flex;
      align-items: center;
      gap: 10px;
      user-select: none;
    }

    .simbolo {
      display: block;
      flex-shrink: 0;
      border-radius: 22.6%;
      box-shadow: 0 2px 8px rgba(0, 113, 227, 0.28);
    }

    .textos {
      display: flex;
      flex-direction: column;
      min-width: 0;
    }

    .nome {
      font-weight: 650;
      letter-spacing: -0.022em;
      line-height: 1.15;
      color: var(--texto-primario);
      white-space: nowrap;
    }

    .subtitulo {
      margin-top: 2px;
      font-size: 0.78rem;
      font-weight: 450;
      color: var(--texto-secundario);
      line-height: 1.25;
    }

    .tamanho-sm {
      gap: 8px;

      .nome {
        font-size: 0.92rem;
      }
    }

    .tamanho-md {
      gap: 10px;

      .nome {
        font-size: 0.98rem;
      }
    }

    .tamanho-lg {
      gap: 14px;

      .simbolo {
        box-shadow: 0 6px 16px rgba(0, 113, 227, 0.3);
      }

      .nome {
        font-size: 1.24rem;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Marca {
  readonly tamanho = input<'sm' | 'md' | 'lg'>('md');
  readonly mostrarTexto = input(true);
  readonly subtitulo = input<string | null>(null);

  readonly px = computed(() => {
    switch (this.tamanho()) {
      case 'sm':
        return 28;
      case 'lg':
        return 46;
      default:
        return 34;
    }
  });
}
