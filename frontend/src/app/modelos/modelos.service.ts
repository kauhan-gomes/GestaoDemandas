import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SILENCIAR_ERRO } from '../core/auth.service';
import {
  ConfiguracaoModelo,
  CriarModelo,
  ModeloRecorrente,
  PreviaGeracao,
  ResultadoGeracao,
} from './modelos.modelos';

/** Cliente HTTP de modelos recorrentes e geração (exclusivo da gestora). */
@Injectable({ providedIn: 'root' })
export class ModelosService {
  private readonly http = inject(HttpClient);

  listar(filtro?: { filialId?: string | null; responsavelId?: string | null; ativo?: boolean }): Promise<ModeloRecorrente[]> {
    let params = new HttpParams();
    if (filtro?.filialId) params = params.set('filialId', filtro.filialId);
    if (filtro?.responsavelId) params = params.set('responsavelId', filtro.responsavelId);
    if (filtro?.ativo !== undefined) params = params.set('ativo', String(filtro.ativo));
    return firstValueFrom(this.http.get<ModeloRecorrente[]>('/api/modelos-recorrentes', { params }));
  }

  criar(dados: CriarModelo): Promise<ModeloRecorrente> {
    return firstValueFrom(this.http.post<ModeloRecorrente>('/api/modelos-recorrentes', dados));
  }

  atualizar(id: string, dados: ConfiguracaoModelo): Promise<ModeloRecorrente> {
    return firstValueFrom(this.http.put<ModeloRecorrente>(`/api/modelos-recorrentes/${encodeURIComponent(id)}`, dados));
  }

  reatribuir(id: string, responsavelId: string): Promise<ModeloRecorrente> {
    return firstValueFrom(
      this.http.post<ModeloRecorrente>(`/api/modelos-recorrentes/${encodeURIComponent(id)}/reatribuir`, {
        responsavelId,
      }),
    );
  }

  pausar(id: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(`/api/modelos-recorrentes/${encodeURIComponent(id)}/pausar`, {}));
  }

  ativar(id: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(`/api/modelos-recorrentes/${encodeURIComponent(id)}/ativar`, {}));
  }

  /** Silencia snackbar global: erros de prévia aparecem diretamente no painel ao vivo do diálogo. */
  previa(dados: CriarModelo): Promise<PreviaGeracao[]> {
    const context = new HttpContext().set(SILENCIAR_ERRO, true);
    return firstValueFrom(this.http.post<PreviaGeracao[]>('/api/modelos-recorrentes/previa', dados, { context }));
  }

  gerarAgora(): Promise<ResultadoGeracao> {
    return firstValueFrom(this.http.post<ResultadoGeracao>('/api/modelos-recorrentes/gerar-agora', {}));
  }
}
