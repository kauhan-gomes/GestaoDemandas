import { HttpClient, HttpContext, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SILENCIAR_ERRO } from '../core/auth.service';
import { Usuario } from '../core/modelos';
import { EventoTicket, Pagina, Periodicidade, Prioridade, Ticket, TicketResumo, CargaUsuario } from './tickets.modelos';
import { FiltroLista, filtroParaApi } from './tickets.regras';

export interface FilialResumo {
  id: string;
  nome: string;
  fusoHorario: string;
  ativa: boolean;
}

export interface NovoTicket {
  titulo: string;
  descricao: string | null;
  prioridade: Prioridade;
  periodicidade: Periodicidade;
  prazo: string | null;
  responsavelId: string;
  checklist?: string[];
  tempoEstimadoMinutos?: number | null;
}

export interface EdicaoTicket {
  titulo: string;
  descricao: string | null;
  prioridade: Prioridade;
  periodicidade: Periodicidade;
  prazo: string | null;
  tempoEstimadoMinutos?: number | null;
}

/** Cliente HTTP dos endpoints de tickets e opções de filtro (sempre API real). */
@Injectable({ providedIn: 'root' })
export class TicketsService {
  private readonly http = inject(HttpClient);

  minhaFila(pagina = 1, tamanhoPagina = 20): Promise<Pagina<TicketResumo>> {
    const params = new HttpParams().set('pagina', String(pagina)).set('tamanhoPagina', String(tamanhoPagina));
    return firstValueFrom(this.http.get<Pagina<TicketResumo>>('/api/tickets/minha-fila', { params }));
  }

  listar(filtro: FiltroLista): Promise<Pagina<TicketResumo>> {
    const bruto = filtroParaApi(filtro);
    let params = new HttpParams();
    for (const [chave, valor] of Object.entries(bruto)) {
      if (Array.isArray(valor)) {
        for (const item of valor) {
          params = params.append(chave, item);
        }
      } else {
        params = params.set(chave, valor);
      }
    }
    return firstValueFrom(this.http.get<Pagina<TicketResumo>>('/api/tickets', { params }));
  }

  obter(id: string, silenciarErro = false): Promise<Ticket> {
    const context = silenciarErro ? new HttpContext().set(SILENCIAR_ERRO, true) : undefined;
    return firstValueFrom(this.http.get<Ticket>(`/api/tickets/${encodeURIComponent(id)}`, { context }));
  }

  historico(id: string): Promise<EventoTicket[]> {
    return firstValueFrom(this.http.get<EventoTicket[]>(`/api/tickets/${encodeURIComponent(id)}/historico`));
  }

  criar(dados: NovoTicket): Promise<Ticket> {
    return firstValueFrom(this.http.post<Ticket>('/api/tickets', dados));
  }

  editar(id: string, dados: EdicaoTicket, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.put<Ticket>(`/api/tickets/${encodeURIComponent(id)}`, dados, { headers: this.ifMatch(versao) }),
    );
  }

  reatribuir(id: string, responsavelId: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(
        `/api/tickets/${encodeURIComponent(id)}/reatribuir`,
        { responsavelId },
        { headers: this.ifMatch(versao) },
      ),
    );
  }

  iniciar(id: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(`/api/tickets/${encodeURIComponent(id)}/iniciar`, {}, { headers: this.ifMatch(versao) }),
    );
  }

  finalizar(id: string, resolucao: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(
        `/api/tickets/${encodeURIComponent(id)}/finalizar`,
        { resolucao },
        { headers: this.ifMatch(versao) },
      ),
    );
  }

  comentar(id: string, texto: string): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(`/api/tickets/${encodeURIComponent(id)}/comentarios`, { texto }),
    );
  }

  adicionarItemChecklist(id: string, titulo: string): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(`/api/tickets/${encodeURIComponent(id)}/checklist`, { titulo }),
    );
  }

  alternarItemChecklist(id: string, itemId: string, concluido: boolean): Promise<Ticket> {
    return firstValueFrom(
      this.http.patch<Ticket>(
        `/api/tickets/${encodeURIComponent(id)}/checklist/${encodeURIComponent(itemId)}`,
        { concluido },
      ),
    );
  }

  removerItemChecklist(id: string, itemId: string): Promise<Ticket> {
    return firstValueFrom(
      this.http.delete<Ticket>(`/api/tickets/${encodeURIComponent(id)}/checklist/${encodeURIComponent(itemId)}`),
    );
  }

  sinalizarImpedimento(id: string, motivo: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(
        `/api/tickets/${encodeURIComponent(id)}/impedimento`,
        { motivo },
        { headers: this.ifMatch(versao) },
      ),
    );
  }

  retomar(id: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(`/api/tickets/${encodeURIComponent(id)}/retomar`, {}, { headers: this.ifMatch(versao) }),
    );
  }

  pausar(id: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(`/api/tickets/${encodeURIComponent(id)}/pausar`, {}, { headers: this.ifMatch(versao) }),
    );
  }

  retomarPausa(id: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(`/api/tickets/${encodeURIComponent(id)}/retomar-pausa`, {}, { headers: this.ifMatch(versao) }),
    );
  }

  ajustarHorarios(id: string, inicio: string, fim: string | null, motivo: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(
        `/api/tickets/${encodeURIComponent(id)}/ajustar-horarios`,
        { inicio, fim, motivo },
        { headers: this.ifMatch(versao) },
      ),
    );
  }

  cancelar(id: string, motivo: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(
        `/api/tickets/${encodeURIComponent(id)}/cancelar`,
        { motivo },
        { headers: this.ifMatch(versao) },
      ),
    );
  }

  reabrir(id: string, motivo: string, versao?: number): Promise<Ticket> {
    return firstValueFrom(
      this.http.post<Ticket>(
        `/api/tickets/${encodeURIComponent(id)}/reabrir`,
        { motivo },
        { headers: this.ifMatch(versao) },
      ),
    );
  }

  listarFiliais(): Promise<FilialResumo[]> {
    return firstValueFrom(this.http.get<FilialResumo[]>('/api/filiais'));
  }

  listarUsuarios(): Promise<Usuario[]> {
    return firstValueFrom(this.http.get<Usuario[]>('/api/usuarios'));
  }

  listarCargaUsuarios(): Promise<CargaUsuario[]> {
    const context = new HttpContext().set(SILENCIAR_ERRO, true);
    return firstValueFrom(this.http.get<CargaUsuario[]>('/api/usuarios/carga', { context }));
  }

  private ifMatch(versao?: number): HttpHeaders | undefined {
    return versao === undefined ? undefined : new HttpHeaders({ 'If-Match': `"${versao}"` });
  }
}
