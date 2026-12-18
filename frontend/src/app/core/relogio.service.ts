import { DestroyRef, inject, Injectable, signal } from '@angular/core';

/** Relógio reativo compartilhado (atualizado a cada 30s) para cronômetros ao vivo na interface. */
@Injectable({ providedIn: 'root' })
export class RelogioService {
  private readonly destroyRef = inject(DestroyRef);
  readonly agoraMs = signal(Date.now());

  constructor() {
    const timer = setInterval(() => {
      this.agoraMs.set(Date.now());
    }, 30_000);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }
}
