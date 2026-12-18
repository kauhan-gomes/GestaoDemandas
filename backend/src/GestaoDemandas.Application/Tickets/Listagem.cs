using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Tickets;

/// <summary>Filtros da listagem. Período: data de referência = prazo (ou criação, quando sem prazo).</summary>
public sealed record FiltroTickets(
    IReadOnlyList<StatusTicket>? Status = null,
    IReadOnlyList<Prioridade>? Prioridades = null,
    IReadOnlyList<Periodicidade>? Periodicidades = null,
    Guid? FilialId = null,
    Guid? ResponsavelId = null,
    DateTimeOffset? De = null,
    DateTimeOffset? Ate = null,
    bool Atrasados = false,
    string? Busca = null,
    int Pagina = 1,
    int TamanhoPagina = FiltroTickets.TamanhoPadrao)
{
    public const int TamanhoPadrao = 20;
    public const int TamanhoMaximo = 100;
    public const int TamanhoMaximoBusca = 100;
}

public sealed record TicketResumoDto(
    Guid Id,
    long Numero,
    string Codigo,
    string Titulo,
    StatusTicket Status,
    Prioridade Prioridade,
    Periodicidade Periodicidade,
    DateTimeOffset? Prazo,
    bool Atrasado,
    Guid FilialId,
    string FilialNome,
    Guid ResponsavelId,
    string ResponsavelNome,
    DateTimeOffset? IniciadoEm,
    DateTimeOffset? FinalizadoEm,
    DateTimeOffset CriadoEm,
    int ChecklistTotal = 0,
    int ChecklistConcluidos = 0,
    bool EmPausa = false,
    int? TempoEstimadoMinutos = null,
    int MinutosPausadosAcumulados = 0,
    DateTimeOffset? PausaAtualInicioEm = null);

public sealed record Pagina<T>(IReadOnlyList<T> Itens, int NumeroPagina, int TamanhoPagina, int Total)
{
    public int TotalPaginas => Total == 0 ? 0 : (int)Math.Ceiling(Total / (double)TamanhoPagina);
}

/// <summary>
/// Leitura paginada de tickets direto no banco (projeção, filtro, ordenação e paginação em SQL).
/// Ordem: atrasados primeiro, depois prioridade (Urgente → Baixa), prazo mais próximo (sem prazo por último), número.
/// </summary>
public interface IConsultaTickets
{
    Task<Pagina<TicketResumoDto>> ListarAsync(FiltroTickets filtro, DateTimeOffset agora, CancellationToken ct);
}
