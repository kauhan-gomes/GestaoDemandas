import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { DashboardResumo, FiltroDashboard } from './dashboard.modelos';

/** Cliente HTTP do dashboard (sempre API real). */
@Injectable({ providedIn: 'root' })
export class DashboardService {
  private readonly http = inject(HttpClient);

  obter(filtro: FiltroDashboard): Promise<DashboardResumo> {
    let params = new HttpParams();
    if (filtro.de) params = params.set('de', new Date(`${filtro.de}T00:00:00`).toISOString());
    if (filtro.ate) params = params.set('ate', new Date(`${filtro.ate}T23:59:59.999`).toISOString());
    if (filtro.filialId) params = params.set('filialId', filtro.filialId);
    if (filtro.responsavelId) params = params.set('responsavelId', filtro.responsavelId);
    return firstValueFrom(this.http.get<DashboardResumo>('/api/dashboard', { params }));
  }
}
