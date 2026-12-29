import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { KuiToaster } from '@kauhan/ui';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, KuiToaster],
  template: `
    <router-outlet />
    <kui-toaster />
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {}
