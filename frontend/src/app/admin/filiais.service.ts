import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Expediente, FilialDetalhe, FilialResumo, NovaFilial } from './admin.modelos';

/** Cliente HTTP de filiais (endpoints exclusivos da gestora). */
@Injectable({ providedIn: 'root' })
export class FiliaisService {
  private readonly http = inject(HttpClient);

  listar(ativa?: boolean): Promise<FilialResumo[]> {
    const params = ativa === undefined ? undefined : new HttpParams().set('ativa', String(ativa));
    return firstValueFrom(this.http.get<FilialResumo[]>('/api/filiais', { params }));
  }

  obter(id: string): Promise<FilialDetalhe> {
    return firstValueFrom(this.http.get<FilialDetalhe>(`/api/filiais/${encodeURIComponent(id)}`));
  }

  criar(dados: NovaFilial): Promise<FilialDetalhe> {
    return firstValueFrom(this.http.post<FilialDetalhe>('/api/filiais', dados));
  }

  renomear(id: string, nome: string): Promise<FilialDetalhe> {
    return firstValueFrom(this.http.put<FilialDetalhe>(`/api/filiais/${encodeURIComponent(id)}`, { nome }));
  }

  definirExpediente(id: string, expedientes: Expediente[]): Promise<FilialDetalhe> {
    return firstValueFrom(
      this.http.put<FilialDetalhe>(`/api/filiais/${encodeURIComponent(id)}/expediente`, { expedientes }),
    );
  }

  adicionarDataSemExpediente(id: string, data: string, descricao: string): Promise<FilialDetalhe> {
    return firstValueFrom(
      this.http.post<FilialDetalhe>(`/api/filiais/${encodeURIComponent(id)}/datas-sem-expediente`, {
        data,
        descricao,
      }),
    );
  }

  removerDataSemExpediente(id: string, data: string): Promise<FilialDetalhe> {
    return firstValueFrom(
      this.http.delete<FilialDetalhe>(
        `/api/filiais/${encodeURIComponent(id)}/datas-sem-expediente/${encodeURIComponent(data)}`,
      ),
    );
  }

  desativar(id: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(`/api/filiais/${encodeURIComponent(id)}/desativar`, {}));
  }

  ativar(id: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(`/api/filiais/${encodeURIComponent(id)}/ativar`, {}));
  }
}
