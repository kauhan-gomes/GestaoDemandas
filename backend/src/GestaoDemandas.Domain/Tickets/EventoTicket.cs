namespace GestaoDemandas.Domain.Tickets;

/// <summary>
/// Registro imutável de auditoria de um ticket (somente inserção).
/// Guarda quem fez, quando, o motivo (quando exigido) e os valores antes/depois.
/// </summary>
public sealed class EventoTicket
{
    internal EventoTicket(
        TipoEventoTicket tipo,
        Guid? autorId,
        DateTimeOffset em,
        string? motivo,
        IReadOnlyDictionary<string, string?> antes,
        IReadOnlyDictionary<string, string?> depois)
    {
        Id = Guid.CreateVersion7(em);
        Tipo = tipo;
        AutorId = autorId;
        Em = em;
        Motivo = motivo;
        Antes = antes;
        Depois = depois;
    }

    public Guid Id { get; }

    public TipoEventoTicket Tipo { get; }

    /// <summary>Usuário que executou a ação; null quando gerado pelo sistema.</summary>
    public Guid? AutorId { get; }

    public DateTimeOffset Em { get; }

    public string? Motivo { get; }

    public IReadOnlyDictionary<string, string?> Antes { get; }

    public IReadOnlyDictionary<string, string?> Depois { get; }
}
