using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Tickets;

public interface IRepositorioTickets
{
    /// <summary>Carrega o agregado completo (eventos e impedimentos) para alteração.</summary>
    Task<Ticket?> ObterAsync(Guid id, CancellationToken ct);

    void Adicionar(Ticket ticket);

    /// <summary>Versão atual (concorrência otimista) do ticket carregado.</summary>
    uint Versao(Ticket ticket);

    /// <summary>Exige que o ticket ainda esteja na versão informada pelo cliente; senão o salvamento gera conflito.</summary>
    void ExigirVersao(Ticket ticket, uint versao);

    /// <summary>Quais das chaves de período informadas já têm ticket gerado para o modelo.</summary>
    Task<IReadOnlySet<string>> ChavesGeradasAsync(Guid modeloId, IReadOnlyCollection<string> chaves, CancellationToken ct);
}

public sealed record ResponsavelInfo(Guid Id, string Nome, Papel Papel, bool Ativo, Guid? FilialId, bool FilialAtiva);

/// <summary>Consultas de leitura sobre usuários e filiais usadas pelos casos de uso de tickets.</summary>
public interface IConsultaPessoas
{
    Task<ResponsavelInfo?> ResponsavelAsync(Guid usuarioId, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, string>> NomesUsuariosAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    Task<string?> NomeFilialAsync(Guid filialId, CancellationToken ct);

    Task<IReadOnlyList<Guid>> IdsGestorasAtivasAsync(CancellationToken ct);
}

public sealed record ImpedimentoDto(string Motivo, DateTimeOffset InicioEm, DateTimeOffset? FimEm);

public sealed record ComentarioTicketDto(Guid Id, Guid AutorId, string AutorNome, string Texto, DateTimeOffset Em);

public sealed record ItemChecklistDto(Guid Id, int Ordem, string Titulo, bool Concluido, DateTimeOffset? ConcluidoEm);

public sealed record TicketDto(
    Guid Id,
    long Numero,
    string Codigo,
    string Titulo,
    string? Descricao,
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
    string? Resolucao,
    Guid? ModeloRecorrenteId,
    DateTimeOffset CriadoEm,
    uint Versao,
    IReadOnlyList<ImpedimentoDto> Impedimentos,
    IReadOnlyList<ComentarioTicketDto> Comentarios,
    IReadOnlyList<ItemChecklistDto> Checklist);

public sealed record EventoTicketDto(
    TipoEventoTicket Tipo,
    DateTimeOffset Em,
    Guid? AutorId,
    string AutorNome,
    string? Motivo,
    IReadOnlyDictionary<string, string?> Antes,
    IReadOnlyDictionary<string, string?> Depois);

public sealed record NovoTicket(
    string Titulo,
    string? Descricao,
    Prioridade Prioridade,
    Periodicidade Periodicidade,
    DateTimeOffset? Prazo,
    Guid ResponsavelId,
    IReadOnlyList<string>? Checklist = null);

public sealed record EdicaoTicket(
    string Titulo,
    string? Descricao,
    Prioridade Prioridade,
    Periodicidade Periodicidade,
    DateTimeOffset? Prazo);

public static class CodigoTicket
{
    public static string De(long numero) => $"TK-{numero:D6}";
}
